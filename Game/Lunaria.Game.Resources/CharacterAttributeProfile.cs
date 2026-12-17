using Lunaria.Game.Resources.Tables;

namespace Lunaria.Game.Resources;

public sealed record CharacterAttributeProfile(uint CharacterId, uint DevelopAttributeId,
    uint FixedAttributeId, PLevelUpTemplateTable Level);
