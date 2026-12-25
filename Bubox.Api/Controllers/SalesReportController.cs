using Bubox.Application.DTOs.Order;
using Bubox.Application.Interfaces;
using Bubox.Application.Services.Export;
using Bubox.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bubox.Api.Controllers;

/// <summary>Laporan Penjualan: hanya Admin, Super Admin, dan Owner. HPP & laba hanya untuk Owner & Super Admin.</summary>
[Authorize(Roles = $"{RoleConstants.Admin},{RoleConstants.SuperAdmin},{RoleConstants.Owner}")]
[ApiController]
[Route("api/[controller]")]
public class SalesReportController(ISalesReportService salesReportService) : ControllerBase
{
    private bool CanSeeProfit => RoleConstants.ProfitViewers.Split(',').Any(User.IsInRole);

    [HttpGet("GetReport")]
    public async Task<IActionResult> GetReport([FromQuery] SalesReportRequest request) =>
        Ok(await salesReportService.GetReportAsync(request, CanSeeProfit));

    /// <summary>Excel: ringkasan, per hari, per menu, transaksi, dan refund.</summary>
    [HttpGet("Export")]
    public async Task<IActionResult> Export([FromQuery] SalesReportRequest request)
    {
        var file = await salesReportService.ExportAsync(request, CanSeeProfit);
        return File(file.Content, XlsxWriter.ContentType, file.FileName);
    }
}
