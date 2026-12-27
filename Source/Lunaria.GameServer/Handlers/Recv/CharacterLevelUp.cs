using Lunaria.Game.Resources;
using Lunaria.GameServer.Net;
using Msg;

namespace Lunaria.GameServer.Handlers.Recv;

public sealed class HandleCharacterLevelUp
{
    [RequireLogin(Reply = typeof(SCCharacterLevelUp))]
    [GameHandler(EClientServerCmds.CsReqCharacterLevelUp)]
    public async Task OnPacket(NetContext ctx, CSCharacterLevelUp req)
    {
        SCCharacterLevelUp Reject(int code)
        {
            return new SCCharacterLevelUp {
                Result = code,
                CurrentData = ctx.Player.Characters.Get(req.InstId) is {} before ? ctx.Player.Characters.ToCharacterData(before) : null
            };
        }

        var items = req.Items
            .Where(item => item.Count > 0)
            .Select(item => new ItemGrant(item.ItemId, item.Count))
            .ToList();

        var outcome = ctx.Player.LevelUpCharacter(req.InstId, items);

        if (outcome.Code != 0)
        {
            await ctx.SendAsync(Reject(outcome.Code)).ConfigureAwait(false);
            return;
        }

        var after = ctx.Player.Characters.Get(req.InstId);

        // The client reads the old level when this reply arrives. An earlier update makes it skip the level up display.
        await ctx.SendAheadOfAsync<SCCharacterUpdateNtf>(new SCCharacterLevelUp {
            Result = 0,
            CurrentData = after is not null ? ctx.Player.Characters.ToCharacterData(after) : null,
            RecycleItems = { outcome.Recycle.Select(grant => new ItemIdCount { ItemId = grant.ItemId, Count = grant.Count }) }
        }).ConfigureAwait(false);
    }
}
