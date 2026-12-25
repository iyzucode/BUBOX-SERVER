using Bubox.Application.DTOs.Menu;
using Bubox.Application.Exceptions;
using Bubox.Application.Interfaces;
using Bubox.Domain.Interfaces;

namespace Bubox.Application.Services;

/// <summary>HPP per porsi tiap menu, dasar perhitungan laba kotor.</summary>
public class MenuCostService(IMenuCostRepository repository) : IMenuCostService
{
    private const decimal MaxCost = 9_999_999m;

    public async Task<IReadOnlyList<MenuCostDto>> GetAllAsync() =>
        (await repository.GetAllAsync())
            .Select(m => new MenuCostDto(m.MenuId, m.MenuName, m.CategoryName, m.Price, m.Cost, m.IsActive))
            .ToList();

    public async Task UpdateAsync(UpdateMenuCostsRequest request)
    {
        if (request.Items is not { Count: > 0 })
        {
            throw new InvalidMenuDataException("Tidak ada HPP yang diubah.");
        }
        if (request.Items.Any(i => i.Cost is < 0 or > MaxCost))
        {
            throw new InvalidMenuDataException("HPP harus antara Rp 0 dan Rp 9.999.999 per porsi.");
        }
        if (request.Items.DistinctBy(i => i.MenuId).Count() != request.Items.Count)
        {
            throw new InvalidMenuDataException("Satu menu hanya boleh diisi sekali.");
        }

        var known = (await repository.GetAllAsync()).Select(m => m.MenuId).ToHashSet();
        if (request.Items.Any(i => !known.Contains(i.MenuId)))
        {
            throw new InvalidMenuDataException("Ada menu yang tidak ditemukan. Muat ulang halaman lalu coba lagi.");
        }

        await repository.UpdateAsync(request.Items.ToDictionary(
            i => i.MenuId,
            i => i.Cost is { } cost ? Math.Round(cost, 0, MidpointRounding.AwayFromZero) : (decimal?)null));
    }
}
