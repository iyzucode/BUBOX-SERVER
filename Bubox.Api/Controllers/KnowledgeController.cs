using Bubox.Api.Extensions;
using Bubox.Application.DTOs.Knowledge;
using Bubox.Application.Interfaces;
using Bubox.Application.Services;
using Bubox.Domain.Constants;
using Bubox.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Bubox.Api.Controllers;

/// <summary>Materi Pengetahuan (PDF): daftar publik di menu Profil & pengelolaan admin.</summary>
[Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.SuperAdmin}")]
[ApiController]
[Route("api/[controller]")]
public class KnowledgeController(IKnowledgeService knowledgeService) : ControllerBase
{
    // Sedikit di atas batas PDF untuk overhead multipart. Caddyfile (deploy) harus mengizinkan ukuran yang sama.
    private const long RequestLimitBytes = KnowledgeService.MaxFileBytes + 1024 * 1024;

    // ==========================================
    // Publik (tanpa login)
    // ==========================================

    [AllowAnonymous]
    [HttpGet("GetPublished")]
    public async Task<IActionResult> GetPublished() => Ok(await knowledgeService.GetPublishedAsync());

    /// <summary>PDF materi yang tampil. URL dari API berversi (?v=…).</summary>
    [AllowAnonymous]
    [HttpGet("File/{id:guid}")]
    public async Task<IActionResult> GetFile(Guid id)
    {
        var document = await knowledgeService.GetDocumentAsync(id, includeHidden: false);
        // Tidak di-cache lama: materi yang disembunyikan harus segera tidak bisa dibuka
        Response.Headers.CacheControl = "public, max-age=300";
        return Pdf(document);
    }

    // ==========================================
    // Admin
    // ==========================================

    [HttpGet("GetAll")]
    public async Task<IActionResult> GetAll() => Ok(await knowledgeService.GetAllAsync());

    /// <summary>PDF untuk diperiksa admin, termasuk materi yang disembunyikan.</summary>
    [HttpGet("Preview")]
    public async Task<IActionResult> Preview([FromQuery] Guid id)
    {
        Response.Headers.CacheControl = "no-store";
        return Pdf(await knowledgeService.GetDocumentAsync(id, includeHidden: true));
    }

    /// <summary>Multipart: title, file (wajib).</summary>
    [HttpPost("Create")]
    [RequestSizeLimit(RequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimitBytes)]
    public async Task<IActionResult> Create([FromForm] string? title, IFormFile? file) =>
        Ok(await knowledgeService.CreateAsync(title, await ReadAsync(file), User.GetUserId()));

    /// <summary>Multipart: title, file (opsional; kosong = PDF tetap).</summary>
    [HttpPut("Update")]
    [RequestSizeLimit(RequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = RequestLimitBytes)]
    public async Task<IActionResult> Update([FromQuery] Guid id, [FromForm] string? title, IFormFile? file) =>
        Ok(await knowledgeService.UpdateAsync(id, title, await ReadAsync(file), User.GetUserId()));

    [HttpPut("SetActive")]
    public async Task<IActionResult> SetActive([FromQuery] Guid id, [FromBody] SetKnowledgeActiveRequest request)
    {
        await knowledgeService.SetActiveAsync(id, request.IsActive, User.GetUserId());
        return Ok(new { isActive = request.IsActive });
    }

    [HttpPut("Reorder")]
    public async Task<IActionResult> Reorder([FromBody] ReorderKnowledgeRequest request)
    {
        await knowledgeService.ReorderAsync(request, User.GetUserId());
        return Ok(new { reordered = true });
    }

    [HttpDelete("Delete")]
    public async Task<IActionResult> Delete([FromQuery] Guid id)
    {
        await knowledgeService.DeleteAsync(id);
        return Ok(new { deleted = true });
    }

    /// <summary>Dibuka di penampil PDF browser (inline); judul materi menjadi nama file bila disimpan.</summary>
    private FileContentResult Pdf(KnowledgeDocument document)
    {
        var disposition = new ContentDispositionHeaderValue("inline");
        disposition.SetHttpFileName($"{document.Title}.pdf");
        Response.Headers.ContentDisposition = disposition.ToString();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Data, "application/pdf", enableRangeProcessing: true);
    }

    private static async Task<KnowledgeUpload?> ReadAsync(IFormFile? file)
    {
        if (file is null || file.Length == 0) return null;
        await using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream);
        return new KnowledgeUpload(file.FileName, stream.ToArray());
    }
}
