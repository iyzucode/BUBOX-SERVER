using Dapper;
using Bubox.Domain.Interfaces;
using Bubox.Infrastructure.Data;

namespace Bubox.Infrastructure.Repositories;

public class MenuCostRepository(IDbConnectionFactory connectionFactory) : IMenuCostRepository
{
    public async Task<IReadOnlyList<MenuCostRow>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        // Menu yang sudah dihapus tetap ikut bila masih ada porsi terjual tanpa HPP, karena menghalangi tutup buku
        const string sql = """
            SELECT m.id AS MenuId, m.name AS MenuName, k.name AS CategoryName,
                   m.price AS Price, m.cost_price AS Cost, m.is_active AS IsActive
            FROM menus m
            JOIN rf_menu_categories k ON k.id = m.category_id
            WHERE NOT m.is_deleted
               OR EXISTS (SELECT 1 FROM order_items i WHERE i.menu_id = m.id AND i.unit_cost IS NULL)
            ORDER BY k.name, m.name;
            """;
        return (await connection.QueryAsync<MenuCostRow>(sql)).ToList();
    }

    public async Task UpdateAsync(IReadOnlyDictionary<Guid, decimal?> costs)
    {
        using var connection = connectionFactory.CreateConnection();
        // Satu pernyataan, jadi menu & pesanan berubah bersama. updated_at tidak disentuh: dipakai versi gambar menu.
        const string sql = """
            WITH updated AS (
                UPDATE menus m
                SET cost_price = v.cost
                FROM unnest(@Ids::uuid[], @Costs::numeric[]) AS v(id, cost)
                WHERE m.id = v.id
                RETURNING m.id, m.cost_price
            )
            UPDATE order_items i
            SET unit_cost = u.cost_price
            FROM updated u
            WHERE i.menu_id = u.id AND i.unit_cost IS NULL AND u.cost_price IS NOT NULL;
            """;
        await connection.ExecuteAsync(sql, new { Ids = costs.Keys.ToArray(), Costs = costs.Values.ToArray() });
    }
}
