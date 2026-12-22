namespace CineCatalog_API.Application.Ports;

/// <summary>Playlist da conta, incluindo a ordem e a versão necessária para reordenar.</summary>
public record PersonalList(Guid Id, string Name, List<ProfileMovie> Movies, bool IsPublic, long OrderVersion);
