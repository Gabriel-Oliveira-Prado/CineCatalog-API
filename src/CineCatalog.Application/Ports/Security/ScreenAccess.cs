namespace CineCatalog_API.Application.Ports;

// A tela é um recurso de navegação; a propriedade dos dados continua validada pelos serviços.
public record ScreenAccess(string Key, string Path, string Title, bool Allowed, bool Visible);
