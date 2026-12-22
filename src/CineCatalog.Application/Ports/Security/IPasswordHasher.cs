namespace CineCatalog_API.Application.Ports;

/// <summary>Gera e verifica o hash sem expor o algoritmo de armazenamento aos casos de uso.</summary>
public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hashedPassword);
}
