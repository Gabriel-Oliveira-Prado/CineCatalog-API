using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, RequiresScreen("following"), Route("api/me")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DiscussionsController(IDiscussions discussions) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public record NewReply([Required, StringLength(2000)] string Comment, bool HasSpoiler, Guid? MentionId);

    [HttpGet("interactions")]
    public Task<ThreadPage<Interaction>> Inbox(CancellationToken ct, string? cursor = null) =>
        discussions.InboxAsync(Actor,cursor,ct);

    [HttpGet("reviews/{review:guid}/replies")]
    public Task<ThreadPage<ReplyCard>> Replies(Guid review, CancellationToken ct, string? cursor = null) =>
        discussions.RepliesAsync(review,cursor,ct);

    [HttpPost("reviews/{review:guid}/replies"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Reply(Guid review, NewReply body, CancellationToken ct) =>
        Ok(new { id = await discussions.ReplyAsync(review, Actor, body.Comment, body.HasSpoiler, body.MentionId, ct) });

    [HttpDelete("replies/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await discussions.DeleteAsync(id,Actor,ct);
        return NoContent();
    }
}
