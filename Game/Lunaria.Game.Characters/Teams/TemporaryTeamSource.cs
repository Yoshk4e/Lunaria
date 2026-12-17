using Lunaria.Game.Resources;
using Msg;

namespace Lunaria.Game.Characters.Teams;

public readonly record struct TemporaryTeamSource(ulong Source, ulong Extension)
{
    public TeamSrc ToProto(EnmTmpTeamType type)
    {
        var extension = Extension;
        if (type == EnmTmpTeamType.World)
        {
            var taskType = (EGameTaskType)Extension;
            if (!Enum.IsDefined(taskType))
                throw new ArgumentOutOfRangeException(nameof(Extension), Extension, "Unknown world-team task type");
            extension = (ulong)taskType;
        }
        return new TeamSrc { Src = Source, SrcExt = extension };
    }
}
