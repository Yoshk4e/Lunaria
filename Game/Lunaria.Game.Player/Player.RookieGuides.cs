using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCRookieGuideStepStartRes StartRookieGuide(uint guide, uint step)
    {
        using var operationTime = BeginOperation();
        var result = Guides.StartRookie(guide, step);
        if (result.Result == 0) RefreshGlobalUnlocks();
        return result;
    }

    public SCRookieGuideStepCompleteRes CompleteRookieGuide(uint guide, uint step)
    {
        using var operationTime = BeginOperation();
        var result = Guides.CompleteRookie(guide, step);
        if (result.Result == 0) RefreshGlobalUnlocks();
        return result;
    }

    public SCRookieGuideEventModifyRes ModifyRookieGuideEvents(uint guide, IReadOnlyList<uint> indices)
    {
        using var operationTime = BeginOperation();
        return Guides.ModifyRookieEvents(guide, indices);
    }
}
