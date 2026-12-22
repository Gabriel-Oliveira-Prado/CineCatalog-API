namespace CineCatalog_API.Application.Ports;

/// <summary>Calcula o valor persistido para localizar uma sessão sem guardar o token em claro.</summary>
public interface ITokenDigest
{
    string Hash(string token);
}
