using Bubox.Api.Extensions;
using Bubox.Application.DTOs.HomeContent;
using Bubox.Application.Interfaces;
using Bubox.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bubox.Api.Controllers;

/// <summary>Konten beranda (Info terbaru, Kebanggaan kami, Testimoni): tampilan publik & pengelolaan admin.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class HomeContentController(IHomeContentService homeContentService) : ControllerBase
{
    private const string Managers = $"{RoleConstants.Admin},{RoleConstants.SuperAdmin}";

    // Batas body sedikit di atas batas gambar (2 MB) untuk overhead multipart.
    private const long RequestLimitBytes = 3 * 1024 * 1024;

    // ==========================================
    // Publik (beranda, tanpa login)
    // ==========================================

    [AllowAnonymous]
    [HttpGet("GetPublished")]
    public async Task<IActionResult> GetPublished() => Ok(await homeContentService.GetPublishedAsync());

    /// <summary>Gambar konten. URL dari API berversi (?v=…), jadi aman di-cache lama.</summary>
    [AllowAnonymous]
    [HttpGet("Image/{id:guid}")]
    public async Task<IActionResult> GetImage(Guid id)
    {
        var image = await homeContentService.GetImageAsync(id);
        if (image is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(image.Data, image.ContentType);
    }

    // ==========================================
    // Admin
    // ==========================================

    [Authorize(Roles = Managers)]
    [HttpGet("GetAll")]
    public async Task<IActionResult> GetAll() => Ok(await homeContentService.GetAllAsync());

    /// <summary>Multipart: section, title, body, file (wajib).</summary>
    [Authorize(Roles = Managers)]
    [HttpPost("Create")]
    [RequestSizeLimit(RequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimitBytes)]
    public async Task<IActionResult> Create([FromForm] UpsertHomeContentRequest request, IFormFile? file) =>
        Ok(await homeContentService.CreateAsync(request, await ReadAsync(file), User.GetUserId()));

    /// <summary>Multipart: title, body, file (opsional; kosong = gambar tetap).</summary>
    [Authorize(Roles = Managers)]
    [HttpPut("Update")]
    [RequestSizeLimit(RequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimitBytes)]
    public async Task<IActionResult> Update([FromQuery] Guid id, [FromForm] UpsertHomeContentRequest request, IFormFile? file) =>
        Ok(await homeContentService.UpdateAsync(id, request, await ReadAsync(file), User.GetUserId()));

    [Authorize(Roles = Managers)]
    [HttpPut("SetActive")]
    public async Task<IActionResult> SetActive([FromQuery] Guid id, [FromBody] SetHomeContentActiveRequest request) =>
        Ok(await homeContentService.SetActiveAsync(id, request.IsActive, User.GetUserId()));

    [Authorize(Roles = Managers)]
    [HttpPut("Reorder")]
    public async Task<IActionResult> Reorder([FromBody] ReorderHomeContentRequest request) =>
        Ok(await homeContentService.ReorderAsync(request, User.GetUserId()));

    [Authorize(Roles = Managers)]
    [HttpDelete("Delete")]
    public async Task<IActionResult> Delete([FromQuery] Guid id)
    {
        await homeContentService.DeleteAsync(id);
        return Ok(new { deleted = true });
    }

    private static async Task<byte[]?> ReadAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0) return null;
        await using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream);
        return stream.ToArray();
    }
}
