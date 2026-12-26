using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Application.Services;

public sealed class ProfileAppearanceService(IUserRepository users, IProfilePhotoStore photos, IUnitOfWork unit, IClock clock)
{
    public static byte[]? EncodeCover(byte[]? pixels) => pixels is null ? null : AvatarPng.Encode(pixels, 768, 192);

    public async Task SetVisibilityAsync(Guid id, bool visible)
    {
        var user = await users.GetByIdAsync(id) ?? throw new NotFoundException("Conta não encontrada.");
        user.SetFavoritesVisibility(visible, clock.UtcNow);
        await unit.SaveChangesAsync();
    }

    // A versão da foto muda apenas quando recebemos pixels novos. A resposta leva a URL, não os bytes.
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
