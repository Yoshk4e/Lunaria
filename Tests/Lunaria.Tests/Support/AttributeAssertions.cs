using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Tests;

internal static class AttributeAssertions
{
    public static int FinalValue(this PBAttribDataElem row) =>
        new AttributeTotals(row.TotalBase, row.TotalAdd, row.TotalMulti).Value;
}
