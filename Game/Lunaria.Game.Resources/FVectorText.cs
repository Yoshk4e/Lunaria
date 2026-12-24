using System.Globalization;

namespace Lunaria.Game.Resources;

/// <summary>Read comma-separated UE vectors and round after applying the wire format's scale.</summary>
internal static class FVectorText
{
    public static (int X, int Y, int Z) Parse(string blob, string file, int scale = 1,
        MidpointRounding rounding = MidpointRounding.AwayFromZero)
    {
        var parts = blob.Split(separator: ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length != 3)
            throw new ResourceException(file, $"malformed FVector blob: {blob}");

        var nums = new int[3];

        for (var i = 0; i < 3; i++)
        {
            var s = parts[i];

            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                && double.IsFinite(d))
            {
                var rounded = Math.Round(d * scale, rounding);

                if (rounded >= int.MinValue && rounded <= int.MaxValue)
                {
                    nums[i] = (int)rounded;
                    continue;
                }
            }

            throw new ResourceException(file, $"malformed FVector blob: {blob}");
        }

        return (nums[0], nums[1], nums[2]);
    }
}
