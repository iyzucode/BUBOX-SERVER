namespace Bubox.Application.DTOs.Menu;

/// <summary>HPP per porsi; hanya untuk Owner & Super Admin. Cost null = belum diisi.</summary>
public record MenuCostDto(
    Guid MenuId,
    string MenuName,
    string CategoryName,
    decimal Price,
    decimal? Cost,
    bool IsActive
);

public record MenuCostItem(Guid MenuId, decimal? Cost);

public record UpdateMenuCostsRequest(List<MenuCostItem> Items);
