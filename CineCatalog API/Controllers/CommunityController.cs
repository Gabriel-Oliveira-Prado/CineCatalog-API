using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, Route("api/me"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CommunityController(ICommunity community) : ControllerBase
{
    // RequiresScreen já verifica se o identificador autenticado é um GUID válido.
    private Guid Owner => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public record ListName([Required, StringLength(80)] string Name);
    public record NewList([Required, StringLength(80)] string Name, Guid? MovieId = null);
    public record Selection([Required, MaxLength(4)] Guid[] MovieIds);

    [HttpGet("lists"), RequiresScreen("lists")]
    public Task<List<PersonalList>> Lists(CancellationToken ct) => community.ListsAsync(Owner, ct);

    [HttpPost("lists"), RequiresScreen("lists")]
    public async Task<IActionResult> Create(NewList body, CancellationToken ct) =>
        Ok(new { id = await community.SaveListAsync(Owner, null, body.Name, ct, body.MovieId) });

    [HttpPut("lists/{id:guid}"), RequiresScreen("lists")]
    public async Task<IActionResult> Rename(Guid id, ListName body, CancellationToken ct)
    {
        await community.SaveListAsync(Owner, id, body.Name, ct);
        return NoContent();
    }

    public record ListOrder([Required] Guid[] MovieIds, [property: System.Text.Json.Serialization.JsonRequired] long OrderVersion);

    [HttpPut("lists/{id:guid}/order"), RequiresScreen("lists")]
    public async Task<IActionResult> Reorder(Guid id, ListOrder body, CancellationToken ct)
    {
        await community.ReorderAsync(Owner, id, body.OrderVersion, body.MovieIds, ct);
        return NoContent();
    }

    public record ListVisibility([property: System.Text.Json.Serialization.JsonRequired] bool IsPublic);

    [HttpPut("lists/{id:guid}/visibility"), RequiresScreen("lists")]
    public async Task<IActionResult> SetVisibility(Guid id, ListVisibility body, CancellationToken ct)
    {
        await community.SetVisibilityAsync(Owner, id, body.IsPublic, ct);
        return NoContent();
    }

    [HttpDelete("lists/{id:guid}"), RequiresScreen("lists")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await community.DeleteListAsync(Owner, id, ct);
        return NoContent();
    }

    [HttpPut("lists/{id:guid}/movies/{movieId:guid}"), RequiresScreen("lists")]
    public async Task<IActionResult> AddMovie(Guid id, Guid movieId, CancellationToken ct)
    {
        await community.SetMembershipAsync(Owner, id, movieId, true, ct);
        return NoContent();
    }

    [HttpDelete("lists/{id:guid}/movies/{movieId:guid}"), RequiresScreen("lists")]
    public async Task<IActionResult> RemoveMovie(Guid id, Guid movieId, CancellationToken ct)
    {
        await community.SetMembershipAsync(Owner, id, movieId, false, ct);
        return NoContent();
    }

    [HttpPut("highlights"), RequiresScreen("profile")]
    public async Task<IActionResult> Highlights(Selection body, CancellationToken ct)
    {
        await community.SetHighlightsAsync(Owner, body.MovieIds, ct);
        return NoContent();
    }

    [HttpPost("lists/{id:guid}/copy"), RequiresScreen("lists")]
    public async Task<IActionResult> Copy(Guid id, ListName body, CancellationToken ct) =>
        Ok(new { id = await community.CopyAsync(Owner, id, body.Name, ct) });

    [HttpGet("following/{author:guid}"), RequiresScreen("following")]
    public Task<Relation> Relation(Guid author, CancellationToken ct) => community.RelationAsync(Owner, author, ct);

    [HttpGet("following"), RequiresScreen("following")]
    public Task<PeoplePage> People(CancellationToken ct, string group = "following",
        [StringLength(80)] string? search = null, Guid? after = null) =>
        community.PeopleAsync(Owner, group, search, after, ct);

    [HttpDelete("followers/{follower:guid}"), RequiresScreen("following")]
    public async Task<IActionResult> RemoveFollower(Guid follower, CancellationToken ct)
    {
        await community.RemoveFollowerAsync(Owner, follower, ct);
        return NoContent();
    }

    [HttpPut("following/{author:guid}"), RequiresScreen("following")]
    public async Task<IActionResult> Follow(Guid author, CancellationToken ct)
    {
        await community.SetFollowAsync(Owner, author, true, ct);
        return NoContent();
    }

    [HttpDelete("following/{author:guid}"), RequiresScreen("following")]
    public async Task<IActionResult> Unfollow(Guid author, CancellationToken ct)
    {
        await community.SetFollowAsync(Owner, author, false, ct);
        return NoContent();
    }

    [HttpGet("feed"), RequiresScreen("following")]
    public async Task<IActionResult> Feed([FromQuery, Range(1, 1000000)] int page = 1, CancellationToken ct = default)
        => Ok(await community.FeedAsync(Owner, page, ct));
}
