using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Application.Ports;

/// <summary>Localiza e persiste contas. As regras de alteração permanecem na entidade User.</summary>
public interface IUserRepository
{
    Task<bool> IsNameTakenAsync(string name, Guid? exceptId);
    Task<User?> GetByIdAsync(Guid id);
    Task<User?> GetByEmailAsync(EmailAddress email);
    Task<User?> GetBySessionTokenHashAsync(string tokenHash);
    Task AddAsync(User user);
    void Remove(User user);
}
