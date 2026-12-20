using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Administration;

// Escopo de uma única requisição. O autor é definido pelo filtro após a autorização, nunca pelo corpo HTTP.
public sealed class AdminSession
{
    public Guid? ActorId { get; private set; }
    public string? Reason { get; private set; }

    public AccountLevel Level { get; private set; }
    public void Authorize(Guid actor, AccountLevel level = AccountLevel.Administrator)
        => (ActorId, Level) = (actor, level);

    public bool Allows(string area) => Level switch
    {
        AccountLevel.Administrator => true,
        AccountLevel.Moderator => area is "reports" or "comments",
        AccountLevel.Support => area == "users",
        _ => false
    };
    public void SetReason(string? reason) => Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
}
