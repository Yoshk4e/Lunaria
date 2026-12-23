using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace Lunaria.GameServer.Net;

public sealed class PlayerHandle
{
    private readonly Channel<PlayerNotification> _channel;
    private readonly ILogger _logger;
    private readonly TaskCompletionSource _takenOver =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public PlayerHandle(Channel<PlayerNotification> channel, ILogger logger)
    {
        _channel = channel;
        _logger = logger;
    }

    public bool IsClosed => _channel.Reader.Completion.IsCompleted;
    public long RoleId { get; set; }

    public bool TryNotify(long role, Google.Protobuf.IMessage message)
    {
        if (_channel.Writer.TryWrite(new PlayerNotification.Message(role, message))) return true;

        _logger.LogWarning("Cannot queue {MessageType} for role {RoleId}; client must refresh persisted social data", message.GetType().Name,
            role);
        return false;
    }

    public async Task<bool> RequestTakeoverAsync()
    {
        try
        {
            await _channel.Writer.WriteAsync(PlayerNotification.TakeOver).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            return false;
        }

        await _takenOver.Task.ConfigureAwait(false);
        return true;
    }

    public void AcknowledgeTakeover() => _takenOver.TrySetResult();
}
