namespace Lunaria.Game.Player.Persistence;

public sealed class RoleRepositoryException(RoleRepositoryError error) : Exception(error switch {
    RoleRepositoryError.NameCodeExhausted => "role name discriminator space exhausted",
    RoleRepositoryError.CapReached => "role cap reached (3 per account)",
    _ => "role persistence failed"
})
{
    public RoleRepositoryError Error { get; } = error;
}
