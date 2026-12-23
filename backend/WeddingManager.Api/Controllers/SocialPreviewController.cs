using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Serves localized, privacy-safe Open Graph HTML previews for social media crawlers.
/// </summary>
[AllowAnonymous]
[ApiController]
[Route("api/og")]
public class SocialPreviewController : ControllerBase
{
    private readonly SocialPreviewService _socialPreviewService;

    public SocialPreviewController(SocialPreviewService socialPreviewService)
    {
        _socialPreviewService = socialPreviewService;
    }

    [HttpGet("join")]
    public async Task<IActionResult> Join([FromQuery] string? code, [FromQuery] string? lang)
    {
        var html = await _socialPreviewService.BuildJoinPreviewAsync(
            code,
            lang,
            Request.Headers.AcceptLanguage.ToString());

        Response.Headers.CacheControl = "public, max-age=300";
        return Content(html, "text/html; charset=utf-8");
    }

    [HttpGet("invite")]
    public async Task<IActionResult> Invite([FromQuery] string? token, [FromQuery] string? lang)
    {
        var html = await _socialPreviewService.BuildInvitePreviewAsync(
            token,
            lang,
            Request.Headers.AcceptLanguage.ToString());

        Response.Headers.CacheControl = "no-store";
        return Content(html, "text/html; charset=utf-8");
    }

    [HttpGet("confirm")]
    public async Task<IActionResult> Confirm([FromQuery] string? code, [FromQuery] string? lang)
    {
        var html = await _socialPreviewService.BuildConfirmPreviewAsync(
            code,
            lang,
            Request.Headers.AcceptLanguage.ToString());

        Response.Headers.CacheControl = "no-store";
        return Content(html, "text/html; charset=utf-8");
    }

    [HttpGet("home")]
    public IActionResult Home([FromQuery] string? lang)
    {
        var html = _socialPreviewService.BuildHomePreview(
            lang,
            Request.Headers.AcceptLanguage.ToString());

        Response.Headers.CacheControl = "public, max-age=300";
        return Content(html, "text/html; charset=utf-8");
    }
}
