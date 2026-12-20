using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Domain.Entities;

public sealed class User
{
    private readonly List<Review> _reviews = new();
    private readonly List<Favorite> _favorites = new();
    private readonly ReadOnlyCollection<Review> _reviewsView;
    private readonly ReadOnlyCollection<Favorite> _favoritesView;

    private User()
    {
        _reviewsView = _reviews.AsReadOnly();
        _favoritesView = _favorites.AsReadOnly();
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string NameKey { get; private set; } = string.Empty;
    public EmailAddress Email { get; private set; } = null!;
    public string PasswordHash { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public bool IsActive { get; private set; }
    public AccountLevel AccessLevel { get; private set; } = AccountLevel.Standard;
    public bool ShareFavorites { get; private set; }
    public const int MaxBioLength = 160;
    public string? Bio { get; private set; }
    public string? AvatarUrl { get; private set; }
    public string? SessionTokenHash { get; private set; }
    public DateTime? SessionExpiresAt { get; private set; }

    public IReadOnlyCollection<Review> Reviews => _reviewsView;
    public IReadOnlyCollection<Favorite> Favorites => _favoritesView;

    public static User Register(
        Guid id,
        string name,
        EmailAddress email,
        string passwordHash,
        DateTime now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("O identificador do usuário é obrigatório.");
        }

        EnsureUtc(now);
        var normalizedName = NormalizeName(name, minimumLength: 3);
        var normalizedEmail = email ?? throw new DomainValidationException("O e-mail é obrigatório.");
        EnsurePasswordHash(passwordHash);

        return new User
        {
            Id = id,
            Name = normalizedName,
            NameKey = normalizedName.ToUpperInvariant(),
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            CreatedAt = now,
            UpdatedAt = now,
            IsActive = true
        };
    }

    public void UpdateProfile(string name, EmailAddress email, string? avatarUrl, DateTime now, bool? shareFavorites = null)
    {
        EnsureUtc(now);
        var normalizedName = NormalizeName(name, minimumLength: 1);
        var normalizedEmail = email ?? throw new DomainValidationException("O e-mail é obrigatório.");
        var normalizedAvatarUrl = avatarUrl == AvatarUrl ? AvatarUrl : NormalizeOptionalHttpUrl(avatarUrl, 500, "avatar");

        Name = normalizedName;
        NameKey = normalizedName.ToUpperInvariant();
        Email = normalizedEmail;
        AvatarUrl = normalizedAvatarUrl;
        if (shareFavorites.HasValue) ShareFavorites = shareFavorites.Value;
        UpdatedAt = now;
    }

    // A personalização pública não altera nome, e-mail, senha nem a visibilidade das listas.
    public void SetFavoritesVisibility(bool visible, DateTime now)
    {
        EnsureUtc(now); ShareFavorites=visible; UpdatedAt=now;
    }
    public void Personalize(string? bio, Guid? photoVersion, bool removePhoto, DateTime now)
    {
        EnsureUtc(now);
        var text = bio?.Trim();
        if (text?.Length > MaxBioLength)
            throw new DomainValidationException($"A bio deve ter até {MaxBioLength} caracteres.");
        Bio = string.IsNullOrEmpty(text) ? null : text;
        if (removePhoto) AvatarUrl = null;
        else if (photoVersion is Guid version) AvatarUrl = $"/api/profiles/{Id}/avatar/{version}";
        UpdatedAt = now;
    }

    public void StartSession(string tokenHash, DateTime expiresAt, DateTime now)
    {
        EnsureUtc(now);
        EnsureUtc(expiresAt);
        if (!IsActive)
        {
            throw new InactiveUserException();
        }

        if (string.IsNullOrWhiteSpace(tokenHash) || expiresAt <= now)
        {
            throw new DomainValidationException("A sessão deve possuir token e expiração futura.");
        }

        SessionTokenHash = tokenHash;
        SessionExpiresAt = expiresAt;
        UpdatedAt = now;
    }

    public void ChangeTeamRole(AccountLevel level, DateTime now)
    {
        if (AccessLevel == AccountLevel.Administrator ||
            level is not (AccountLevel.Standard or AccountLevel.Support or AccountLevel.Moderator))
            throw new DomainValidationException("Nível protegido.");
        AccessLevel = level;
        RevokeSession(now);
    }

    public void SetActive(bool active, DateTime now)
    {
        IsActive = active;
        if (!active) RevokeSession(now);
        UpdatedAt = now;
    }

    public void RevokeSession(DateTime now)
    {
        EnsureUtc(now);
        SessionTokenHash = null;
        SessionExpiresAt = null;
        UpdatedAt = now;
    }

    public void ChangePassword(string passwordHash, DateTime now)
    {
        EnsureUtc(now);
        EnsurePasswordHash(passwordHash);

        PasswordHash = passwordHash;
        SessionTokenHash = null;
        SessionExpiresAt = null;
        UpdatedAt = now;
    }

    public bool HasActiveSession(string expectedHash, DateTime now)
    {
        EnsureUtc(now);
        if (!IsActive || string.IsNullOrEmpty(SessionTokenHash) || SessionExpiresAt is null || SessionExpiresAt <= now)
        {
            return false;
        }

        var actualBytes = Encoding.UTF8.GetBytes(SessionTokenHash);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedHash);
        return actualBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }

    private static string NormalizeName(string? name, int minimumLength)
    {
        var normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length < minimumLength || normalized.Length > 60)
        {
            throw new DomainValidationException($"O nome deve conter entre {minimumLength} e 60 caracteres.");
        }

        return normalized;
    }

    private static void EnsurePasswordHash(string? passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainValidationException("O hash da senha é obrigatório.");
        }
    }

    private static string? NormalizeOptionalHttpUrl(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength
            || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new DomainValidationException($"A URL de {fieldName} deve ser um link HTTP/HTTPS válido.");
        }

        return normalized;
    }

    private static void EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new DomainValidationException("Datas de domínio devem estar em UTC.");
        }
    }
}
