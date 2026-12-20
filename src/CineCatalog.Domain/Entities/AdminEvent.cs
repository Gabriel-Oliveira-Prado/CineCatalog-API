namespace CineCatalog_API.Domain.Entities;

// Guarda referências, nunca o conteúdo removido, o e-mail ou a credencial.
public sealed class AdminEvent
{
    private AdminEvent() { }
    public Guid Id { get; private set; }
    public Guid ActorId { get; private set; }
    public Guid TargetId { get; private set; }
    public string Operation { get; private set; } = "";
    public string? Reason { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static AdminEvent Record(Guid actor, Guid target, string operation, DateTime now, string? reason = null) =>
        new() { Id = Guid.NewGuid(), ActorId = actor, TargetId = target, Operation = operation,
            CreatedAt = now, Reason = reason };
}
