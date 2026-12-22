namespace CineCatalog_API.Application.Ports;

/// <summary>Emite uma credencial de renovação para uma nova sessão.</summary>
public interface IRefreshTokenGenerator
{
    string Generate();
}
