using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCResAffinityMemoirEventList AffinityMemories()
    {
        using var operation = BeginOperation();
        RefreshAffinityDay();

        return new SCResAffinityMemoirEventList {
            Result = 0,
            MemoirEvents = {
                Affinities.Save.Characters.SelectMany(actor => actor.Visits.Memories.Select(row => ToAffinityMemory(actor.Uid, row)))
                    .OrderByDescending(row => row.CreateTs).ThenBy(row => row.EventType).ThenBy(row => row.Id).ThenBy(row => row.CharUid)
            }
        };
    }

    public SCResAffinityReadMemoirEvent ReadAffinityMemories(ulong uid, IReadOnlyList<uint> ids)
    {
        using var operation = BeginOperation();
        var reply = new SCResAffinityReadMemoirEvent { Result = CheckAffinityCharacter(uid), CharUid = uid };
        if (reply.Result != 0) return reply;

        if (!Affinities.ReadMemories(uid, ids)) reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
        reply.ReadIds.AddRange(Affinities.Get(uid).Visits.Memories.Where(row => row.IsRead).Select(row => row.Id));
        return reply;
    }

    public SCResAffinityMemoirFavorite FavoriteAffinityMemory(ulong uid, uint id, bool favorite)
    {
        using var operation = BeginOperation();
        var reply = new SCResAffinityMemoirFavorite { Result = CheckAffinityCharacter(uid), CharUid = uid, Id = id, IsFavorite = favorite };
        if (reply.Result == 0 && !Affinities.FavoriteMemory(uid, id, favorite)) reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
        return reply;
    }
}
