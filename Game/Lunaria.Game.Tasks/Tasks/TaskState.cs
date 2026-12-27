namespace Lunaria.Game.Tasks;

public sealed record TaskState(uint Type, uint TaskId, TaskStepState CurrentStep)
{
    public bool IsActivated { get; init; }

    /// <summary>Where the role stood when the task reached its current save point.</summary>
    public TaskSavePosition? SavePosition { get; init; }
}

public sealed record TaskSavePosition(ulong MapId, int X, int Y, int Z);
