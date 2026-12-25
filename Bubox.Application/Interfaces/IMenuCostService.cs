using Bubox.Application.DTOs.Menu;

namespace Bubox.Application.Interfaces;

public interface IMenuCostService
{
    Task<IReadOnlyList<MenuCostDto>> GetAllAsync();
    Task UpdateAsync(UpdateMenuCostsRequest request);
}
