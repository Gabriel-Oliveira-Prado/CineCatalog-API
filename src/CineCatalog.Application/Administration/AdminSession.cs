namespace CineCatalog_API.Application.Administration;

// Escopo de uma única requisição. O autor é definido pelo filtro após a autorização, nunca pelo corpo HTTP.
public sealed class AdminSession
{
    public Guid? ActorId { get; private set; }
    public string? Reason { get; private set; }

    public void Authorize(Guid actor) => ActorId = actor;
    public void SetReason(string? reason) => Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
}
