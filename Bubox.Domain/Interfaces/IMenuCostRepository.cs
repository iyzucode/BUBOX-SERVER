namespace Bubox.Domain.Interfaces;

/// <summary>HPP per porsi satu menu. Cost null = belum diisi.</summary>
public class MenuCostRow
{
    public Guid MenuId { get; set; }
    public string MenuName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal? Cost { get; set; }
    public bool IsActive { get; set; }
}

public interface IMenuCostRepository
{
    Task<IReadOnlyList<MenuCostRow>> GetAllAsync();

    /// <summary>
    /// Simpan HPP per id menu. Pesanan yang dibuat saat HPP menunya belum diisi ikut memakai HPP ini;
    /// pesanan yang sudah punya HPP tidak berubah.
    /// </summary>
    Task UpdateAsync(IReadOnlyDictionary<Guid, decimal?> costs);
}
