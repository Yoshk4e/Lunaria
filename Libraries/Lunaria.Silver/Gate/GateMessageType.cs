namespace Lunaria.Silver;

public enum GateMessageType : byte
{
    ClientHello = 1,
    ServerHello = 2,
    ClientFinished = 3,
    ServerFinished = 4,
    Data = 5,
    Heartbeat = 6
}
