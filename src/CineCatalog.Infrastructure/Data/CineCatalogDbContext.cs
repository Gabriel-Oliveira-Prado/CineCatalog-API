using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Administration;
using CineCatalog_API.Infrastructure.Administration;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Data
{
    public class CineCatalogDbContext : DbContext, IUnitOfWork
    {
        private readonly ICatalogCache? _catalog;

        private readonly AdminSession? _admin;
        public CineCatalogDbContext(DbContextOptions<CineCatalogDbContext> options, ICatalogCache? catalog = null,
            AdminSession? admin = null) : base(options)
        {
            _catalog = catalog;
            _admin = admin;
        }

        private bool CatalogChanged() => _catalog != null && ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
            e.Entity is Movie or Genre or Review or Catalog.PopularMovie);

        public DbSet<User> Users => Set<User>();
        public DbSet<Movie> Movies => Set<Movie>();
        public DbSet<Genre> Genres => Set<Genre>();
        public DbSet<Review> Reviews => Set<Review>();
        public DbSet<Favorite> Favorites => Set<Favorite>();
        public DbSet<Messaging.MovieActivityOutbox> ActivityOutbox => Set<Messaging.MovieActivityOutbox>();

        public override int SaveChanges()
        {
            return SaveChanges(acceptAllChangesOnSuccess: true);
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            try
            {
                Repositories.AccountActivity.Capture(this);
                AdminAudit.Capture(this, _admin);
                var invalidate = CatalogChanged();
                var written = base.SaveChanges(acceptAllChangesOnSuccess);
                if (invalidate && written > 0) _catalog!.Invalidate();
                return written;
            }
            catch (DbUpdateConcurrencyException exception)
            {
                throw CreateConcurrencyConflict(exception);
            }
            catch (DbUpdateException exception) when (IsSqlServerUniqueConstraintViolation(exception))
            {
                throw CreateUniqueConstraintConflict(exception);
            }
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);
        }

        public override async Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            try
            {
                Repositories.AccountActivity.Capture(this);
                AdminAudit.Capture(this, _admin);
                var invalidate = CatalogChanged();
                var written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
                if (invalidate && written > 0) _catalog!.Invalidate();
                return written;
            }
            catch (DbUpdateConcurrencyException exception)
            {
                throw CreateConcurrencyConflict(exception);
            }
            catch (DbUpdateException exception) when (IsSqlServerUniqueConstraintViolation(exception))
            {
                throw CreateUniqueConstraintConflict(exception);
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(CineCatalogDbContext).Assembly);
        }

        private static bool IsSqlServerUniqueConstraintViolation(DbUpdateException exception)
        {
            return exception.InnerException is SqlException sqlException
                && sqlException.Errors
                    .Cast<SqlError>()
                    .Any(error => error.Number is 2601 or 2627);
        }

        private static ConflictException CreateConcurrencyConflict(DbUpdateConcurrencyException exception)
        {
            return new ConflictException(
                "O registro foi alterado por outra operação. Recarregue os dados e tente novamente.",
                exception);
        }

        private static ConflictException CreateUniqueConstraintConflict(DbUpdateException exception)
        {
            return new ConflictException(
                "Já existe um registro com os mesmos dados.",
                exception);
        }
    }
}
