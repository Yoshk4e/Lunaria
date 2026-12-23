using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Player;

public sealed partial class Player
{
    public SCResAffinityReadStage ReadAffinityStage(ulong uid, uint stage)
    {
        using var operation = BeginOperation();
        var reply = new SCResAffinityReadStage { Result = CheckAffinityCharacter(uid), CharUid = uid };
        if (reply.Result != 0) return reply;

        var actor = Affinities.Get(uid);

        if (stage > (assets.Affinity.Level(Characters.Get(uid)!.CharacterId, actor.Level)?.Stage ?? 0))
            reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
        else Affinities.SetSocial(uid, actor.Social with { ReadStage = Math.Max(stage, actor.Social.ReadStage) });
        reply.ReadStage = Affinities.Get(uid).Social.ReadStage;
        return reply;
    }

    public SCResAffinitySetCoverPhoto SetAffinityCover(ulong uid, uint photo)
    {
        using var operation = BeginOperation();
        var reply = new SCResAffinitySetCoverPhoto { Result = CheckAffinityCharacter(uid), CharUid = uid };
        if (reply.Result != 0) return reply;

        var actor = Affinities.Get(uid);

        if (photo != 0 && !actor.Visits.Photos.Contains(photo)) reply.Result = (int)EnmTextCode.EnmTextInvalidArgs;
        else Affinities.SetSocial(uid, actor.Social with { CoverPhoto = photo });
        reply.MemoirPhotoId = Affinities.Get(uid).Social.CoverPhoto;
        return reply;
    }

    private int ReadAffinityEntries(ulong uid, IReadOnlyList<uint> ids, AffinityReadKind kind)
    {
        var code = CheckAffinityCharacter(uid);
        if (code != 0) return code;

        var actor = Affinities.Get(uid);

        var allowed = kind == AffinityReadKind.Photo ?
            actor.Visits.Photos :
            assets.Affinity.Readable(Characters.Get(uid)!.CharacterId, actor.Level, kind);
        if (ids.Any(id => !allowed.Contains(id))) return (int)EnmTextCode.EnmTextInvalidArgs;

        var social = actor.Social;

        var next = kind switch {
            AffinityReadKind.Intel => social with { ReadIntel = social.ReadIntel.Concat(ids).Distinct().Order().ToArray() },
            AffinityReadKind.Voice => social with { ReadVoices = social.ReadVoices.Concat(ids).Distinct().Order().ToArray() },
            AffinityReadKind.Photo => social with { ReadPhotos = social.ReadPhotos.Concat(ids).Distinct().Order().ToArray() },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        Affinities.SetSocial(uid, next);
        return 0;
    }

    public SCResAffinityReadIntel ReadAffinityIntel(ulong uid, IReadOnlyList<uint> ids) => new() {
        Result = ReadAffinityEntries(uid, ids, AffinityReadKind.Intel), CharUid = uid, ReadIntelIds = { Affinities.Get(uid).Social.ReadIntel }
    };

    public SCResAffinityReadVoice ReadAffinityVoice(ulong uid, IReadOnlyList<uint> ids) => new() {
        Result = ReadAffinityEntries(uid, ids, AffinityReadKind.Voice), CharUid = uid, ReadVoiceIds = { Affinities.Get(uid).Social.ReadVoices }
    };

    public SCResAffinityReadMemoirPhoto ReadAffinityPhotos(ulong uid, IReadOnlyList<uint> ids) => new() {
        Result = ReadAffinityEntries(uid, ids, AffinityReadKind.Photo), CharUid = uid,
        ReadMemoirPhotos = { Affinities.Get(uid).Social.ReadPhotos }
    };
}
