using System.Globalization;
using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record PointRangeEvent(uint Id, ulong MapId, double X, double Y, double Z, double Radius)
{
    internal static PointRangeEvent Read(PGlobalEventFinishUnlock row)
    {
        if (row.Args is not [var map, var x, var y, var z, var radius]
            || !ulong.TryParse(map, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mapId) || mapId == 0
            || !TryReadNumber(x, out var centerX) || !TryReadNumber(y, out var centerY) || !TryReadNumber(z, out var centerZ)
            || !TryReadNumber(radius, out var range) || range < 0 || row.NeedCount == 0)
            throw new ResourceException("P_GlobalEventFinish_Unlock.json", $"invalid point range event {row.Id}");

        return new(row.Id, mapId, centerX, centerY, centerZ, range);
    }

    private static bool TryReadNumber(string text, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

    public bool Contains((int X, int Y, int Z) position)
    {
        var dx = position.X - X;
        var dy = position.Y - Y;
        var dz = position.Z - Z;
        return dx * dx + dy * dy + dz * dz <= Radius * Radius;
    }
}
