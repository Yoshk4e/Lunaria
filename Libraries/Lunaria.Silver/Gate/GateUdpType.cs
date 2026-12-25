namespace Lunaria.Silver;

// Gate UDP keeps its own message types inside the datagram body.
public enum GateUdpType : byte
{
    Data = 1,
    Ping = 2,
    Pong = 3
}
