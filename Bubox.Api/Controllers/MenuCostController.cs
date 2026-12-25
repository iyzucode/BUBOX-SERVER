using Bubox.Application.DTOs.Menu;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bubox.Api.Controllers;

/// <summary>HPP menu: hanya Owner & Super Admin. Dipisah dari MenuController karena data menu di sana terbuka untuk umum.</summary>
[Authorize(Roles = RoleConstants.ProfitViewers)]
[ApiController]
[Route("api/[controller]")]
public class MenuCostController(IMenuCostService menuCostService) : ControllerBase
{
    [HttpGet("GetMenuCosts")]
    public async Task<IActionResult> GetMenuCosts() => Ok(await menuCostService.GetAllAsync());

    [HttpPut("UpdateMenuCosts")]
    public async Task<IActionResult> UpdateMenuCosts([FromBody] UpdateMenuCostsRequest request)
    {
        try
        {
            await menuCostService.UpdateAsync(request);
            return Ok(new { message = "HPP menu berhasil disimpan." });
        }
        catch (InvalidMenuDataException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
