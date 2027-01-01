using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Lunaria.Common.Tracking;

/// <summary>Captures each value before its first change. Used by one session event loop.</summary>
public sealed class ChangeJournal
{
    private readonly Dictionary<object, Entry> _entries = [];
    private readonly Dictionary<ChangeJournal, Action> _subscriptions = [];
    private readonly HashSet<ChangeJournal> _pendingChildren = [];
    private readonly Dictionary<string, ChangeJournal> _namedChildren = [];
    private readonly HashSet<ChangeJournal> _parents = [];
    public Func<bool>? PreserveLoadedChanges { get; set; }
    internal bool LoadsAreMutations => PreserveLoadedChanges?.Invoke() ?? _parents.Any(p => p.LoadsAreMutations);
    public event Action? Changing;

    public bool HasChanges
    {
        get
        {
            foreach (var entry in _entries.Values)
                if (entry.Changed) return true;
            foreach (var child in _pendingChildren)
                if (child.HasChanges) return true;
            return false;
        }
    }

    public IReadOnlyList<object> ChangedKeys => _entries.Where(p => p.Value.Changed)
        .Select(p => p.Key).ToArray();

    public bool IsChanged(string name) => (_entries.TryGetValue(name, out var entry) && entry.Changed)
        || (_namedChildren.TryGetValue(name, out var child) && child.HasChanges);

    public void AcceptKey(object key) => _entries.Remove(key);

    /// <summary>Require a save even when gameplay state has not changed, such as after a format upgrade.</summary>
    public void Invalidate(string reason)
    {
        Changing?.Invoke();
        _entries[reason] = new Entry(StateValue.Capture(false), () => StateValue.Capture(true));
    }

    internal void Record(object key, Func<StateValue> read, Func<ChangeBatch?>? captureRelated = null)
    {
        // Notify parents before the value changes so they can capture the original nested state.
        Changing?.Invoke();
        if (_entries.TryGetValue(key, out var entry))
            entry.InvalidateSnapshot();
        else
            _entries.Add(key, new Entry(read(), read, captureRelated));
    }

    public void Observe(ChangeJournal child, string? name = null)
    {
        if (name is not null) _namedChildren[name] = child;
        if (ReferenceEquals(this, child) || _subscriptions.ContainsKey(child)) return;
        Action changed = () => { Changing?.Invoke(); _pendingChildren.Add(child); };
        _subscriptions.Add(child, changed);
        child._parents.Add(this);
        child.Changing += changed;
        if (child.HasChanges) _pendingChildren.Add(child);
    }

    public void Forget(ChangeJournal child)
    {
        if (_subscriptions.Remove(child, out var changed)) { child.Changing -= changed; child._parents.Remove(this); }
        _pendingChildren.Remove(child);
        foreach (var name in _namedChildren.Where(p => ReferenceEquals(p.Value, child)).Select(p => p.Key).ToArray())
            _namedChildren.Remove(name);
    }

    /// <summary>Capture the state being saved. Accept the batch after commit to preserve later changes.</summary>
    public ChangeBatch Capture()
    {
        var entries = _entries.Select(p => (p.Key, p.Value, p.Value.Current, Related: p.Value.CaptureRelated?.Invoke())).ToArray();
        var children = _pendingChildren.Select(c => c.Capture()).ToArray();
        return new ChangeBatch(() => {
            foreach (var (key, entry, current, related) in entries)
            {
                related?.Accept();
                if (!_entries.TryGetValue(key, out var live) || !ReferenceEquals(live, entry)) continue;
                entry.Original = current;
                if (!entry.Changed) _entries.Remove(key);
            }
            foreach (var child in children) child.Accept();
            _pendingChildren.RemoveWhere(c => !c.HasChanges);
        });
    }

    /// <summary>Mark the current state as saved. Use a captured batch when saving across an await.</summary>
    public void AcceptAll() => Capture().Accept();

    private sealed class Entry(StateValue original, Func<StateValue> read, Func<ChangeBatch?>? captureRelated = null)
    {
        public StateValue Original = original;
        private StateValue? _snapshot;
        public StateValue Current => _snapshot ??= read();
        public bool Changed => !Original.Equals(Current);
        public void InvalidateSnapshot() => _snapshot = null;
        public Func<ChangeBatch?>? CaptureRelated { get; } = captureRelated;
    }
}

public sealed class ChangeBatch(Action accept)
{
    private Action? _accept = accept;
    public void Accept() => Interlocked.Exchange(ref _accept, null)?.Invoke();
}

internal abstract class StateValue
{
    private static readonly JsonSerializerOptions Options = new() {
        IncludeFields = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { IncludePrivateState } }
    };

    public static StateValue Capture<T>(T value)
    {
        if (typeof(T).IsPrimitive || typeof(T).IsEnum || typeof(T) == typeof(string) || typeof(T) == typeof(decimal))
            return new Scalar<T>(value);
        return new Snapshot(JsonSerializer.SerializeToUtf8Bytes(value, Options));
    }

    public abstract bool Equals(StateValue other);

    // Collection entries can hide persistent state behind private generated properties.
    private static void IncludePrivateState(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object || !typeof(TrackedObject).IsAssignableFrom(info.Type))
            return;

        for (var type = info.Type; type != typeof(TrackedObject); type = type.BaseType!)
        {
            foreach (var property in type.GetProperties(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (!property.IsDefined(typeof(TrackedAttribute))) continue;
                var member = info.CreateJsonPropertyInfo(property.PropertyType, $"{type.FullName}.{property.Name}");
                member.Get = property.GetValue;
                info.Properties.Add(member);
            }
        }
    }

    private sealed class Scalar<T>(T value) : StateValue
    {
        private readonly T _value = value;
        public override bool Equals(StateValue other) =>
            other is Scalar<T> scalar && EqualityComparer<T>.Default.Equals(_value, scalar._value);
    }

    private sealed class Snapshot(byte[] bytes) : StateValue
    {
        private readonly byte[] _bytes = bytes;
        public override bool Equals(StateValue other) =>
            other is Snapshot snapshot && _bytes.AsSpan().SequenceEqual(snapshot._bytes);
    }
}

public interface ITrackedState
{
    ChangeJournal Changes { get; }
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class TrackedAttribute : Attribute;

[AttributeUsage(AttributeTargets.Class)]
public sealed class TrackChildrenAttribute : Attribute;

/// <summary>Exclude this member from persistence tracking.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class UntrackedAttribute : Attribute;

public abstract class TrackedObject : ITrackedState
{
    [JsonIgnore] public ChangeJournal Changes { get; } = new();
    [JsonIgnore] public bool IsDirty => Changes.HasChanges;
    public void ClearDirty() => Changes.AcceptAll();

    /// <summary>
    /// Accept loaded state when no role is active. Active players accept all state after database loading,
    /// so later loads and resets during gameplay remain tracked changes.
    /// </summary>
    protected void AcceptLoadedState() { if (!Changes.LoadsAreMutations) Changes.AcceptAll(); }

    protected T Observe<T>(T value, string? name = null)
    {
        if (value is ITrackedState child) Changes.Observe(child.Changes, name);
        return value;
    }

    protected void SetTracked<T>(ref T field, T value, string name, Func<T> read)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        Changes.Record(name, () => StateValue.Capture(read()));
        if (field is ITrackedState old) Changes.Forget(old.Changes);
        field = value;
        Observe(value, name);
    }
}
