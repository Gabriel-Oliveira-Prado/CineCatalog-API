using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

/// <summary>Transforma a identidade autenticada em um token de acesso com validade definida.</summary>
public interface IAccessTokenIssuer
{
    IssuedAccessToken Issue(User user, DateTime now);
}
