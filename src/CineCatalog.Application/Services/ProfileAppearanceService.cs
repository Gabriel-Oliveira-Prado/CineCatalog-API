using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Application.Services;

public record EditAppearance(string? Bio, byte[]? PhotoRgb = null, bool RemovePhoto = false);

public sealed class ProfileAppearanceService(IUserRepository users, IProfilePhotoStore photos, IUnitOfWork unit, IClock clock)
{
    public async Task<ProfileIdentity> SaveAsync(Guid userId, EditAppearance edit, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId) ?? throw new NotFoundException("Perfil não encontrado.");
        if (edit.RemovePhoto && edit.PhotoRgb is not null)
            throw new BadRequestException("Escolha trocar ou remover a foto.");
        var png = edit.PhotoRgb is null ? null : AvatarPng.Encode(edit.PhotoRgb);
        Guid? version = png is null ? null : Guid.NewGuid();
        user.Personalize(edit.Bio, version, edit.RemovePhoto, clock.UtcNow);
        if (png is not null) await photos.SetAsync(userId, version!.Value, png, ct);
        else if (edit.RemovePhoto) await photos.RemoveAsync(userId, ct);
        await unit.SaveChangesAsync();
        return new(user.Id, user.Name, user.AvatarUrl, user.Bio);
    }
}
