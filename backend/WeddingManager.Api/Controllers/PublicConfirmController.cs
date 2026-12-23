using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WeddingManager.Application.DTOs;
using WeddingManager.Application.Services;

namespace WeddingManager.Api.Controllers;

/// <summary>
/// Anonymous, rate-limited endpoints backing the personal guest confirmation link (<c>/confirm/:code</c>).
/// </summary>
[AllowAnonymous]
[EnableRateLimiting("PublicConfirm")]
[ApiController]
[Route("api/confirm")]
public class PublicConfirmController : ControllerBase
{
    private readonly GuestAttendanceService _guestService;

    public PublicConfirmController(GuestAttendanceService guestService)
    {
        _guestService = guestService;
    }

    [HttpGet("{code}")]
    public async Task<IActionResult> GetConfirmation(string code)
    {
        var result = await _guestService.GetPublicConfirmAsync(code);
        return Ok(result);
    }

    [HttpPost("{code}")]
    public async Task<IActionResult> SubmitConfirmation(string code, [FromBody] SubmitPublicConfirmDto dto)
    {
        var result = await _guestService.SubmitPublicConfirmAsync(code, dto);
        return Ok(result);
    }
}
