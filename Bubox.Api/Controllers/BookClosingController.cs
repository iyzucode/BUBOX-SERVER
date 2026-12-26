using System.Security.Claims;
using Bubox.Application.DTOs.Order;
using Bubox.Application.Interfaces;
using Bubox.Application.Services.Export;
using Bubox.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bubox.Api.Controllers;

/// <summary>Tutup buku: hanya Owner & Super Admin, karena memuat HPP dan laba.</summary>
[Authorize(Roles = RoleConstants.ProfitViewers)]
[ApiController]
[Route("api/[controller]")]
public class BookClosingController(IBookClosingService bookClosingService) : ControllerBase
{
    /// <summary>Angka periode berikutnya bila ditutup sekarang; belum menyimpan apa pun.</summary>
    [HttpGet("GetPreview")]
    public async Task<IActionResult> GetPreview([FromQuery] DateOnly? dateTo) =>
        Ok(await bookClosingService.GetPreviewAsync(dateTo));

    [HttpGet("GetClosings")]
    public async Task<IActionResult> GetClosings() => Ok(await bookClosingService.GetAllAsync());

    [HttpGet("GetClosing")]
    public async Task<IActionResult> GetClosing([FromQuery] Guid id) => Ok(await bookClosingService.GetByIdAsync(id));

    [HttpGet("Export")]
    public async Task<IActionResult> Export([FromQuery] Guid id)
    {
        var file = await bookClosingService.ExportAsync(id);
        return File(file.Content, XlsxWriter.ContentType, file.FileName);
    }

    [HttpPost("Close")]
    public async Task<IActionResult> Close([FromBody] CloseBookRequest request) =>
        Ok(new { id = await bookClosingService.CloseAsync(request, GetUserId()), message = "Buku berhasil ditutup." });

    [HttpPost("Reopen")]
    public async Task<IActionResult> Reopen([FromBody] ReopenBookRequest request)
    {
        await bookClosingService.ReopenAsync(request, GetUserId());
        return Ok(new { message = "Tutup buku dibatalkan." });
    }

    private Guid GetUserId() =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value, out var userId)
            ? userId
            : throw new UnauthorizedAccessException("Sesi pengguna tidak valid.");
}
