using CineCatalog_API.Application.Administration;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Administration;

// Incluído no mesmo SaveChanges da ação: se a alteração falhar, o evento também não é gravado.
internal static class AdminAudit
{
    public static void Capture(CineCatalogDbContext db, AdminSession? session)
    {
        if (session?.ActorId is not Guid actor) return;
        var now = DateTime.UtcNow;
        var changed = db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added
            or EntityState.Deleted or EntityState.Modified).ToArray();
        foreach (var entry in changed)
        {
            var verb = entry.State switch
            {
                EntityState.Added => "Cadastro",
                EntityState.Deleted => "Exclusão",
                _ => "Edição"
            };
            var (target, operation) = entry.Entity switch
            {
                User u when entry.Property(nameof(User.AccessLevel)).IsModified =>
                    (u.Id, $"Função alterada para {u.AccessLevel}"),
                User u when entry.Property(nameof(User.IsActive)).IsModified =>
                    (u.Id, u.IsActive ? "Conta reativada" : "Conta suspensa"),
                User u => (u.Id, "Sessão encerrada"),
                Review r when entry.Property(nameof(Review.Comment)).IsModified => (r.Id, "Comentário removido"),
                ReviewReport r when r.Resolved => (r.Id, "Denúncia encerrada"),
                Movie m => (m.Id, verb + " de filme"),
                Genre g => (g.Id, verb + " de gênero"),
                _ => (Guid.Empty, "")
            };
            if (target != Guid.Empty)
                db.Add(AdminEvent.Record(actor, target, operation, now, session.Reason));
        }
    }
}
