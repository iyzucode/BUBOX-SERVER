using Dapper;
using Bubox.Domain.Entities;
using Bubox.Domain.Interfaces;
using Bubox.Infrastructure.Data;

namespace Bubox.Infrastructure.Repositories;

public class HomeContentRepository(IDbConnectionFactory connectionFactory) : IHomeContentRepository
{
    private const string SelectFrom = """
        SELECT
            id AS Id,
            section AS Section,
            title AS Title,
            body AS Body,
            image_content_type AS ImageContentType,
            sort_order AS SortOrder,
            is_active AS IsActive,
            created_by AS CreatedBy,
            updated_by AS UpdatedBy,
            created_at AS CreatedAt,
            updated_at AS UpdatedAt
        FROM home_contents
        """;

    public async Task<IEnumerable<HomeContent>> GetListAsync(bool activeOnly)
    {
        using var connection = connectionFactory.CreateConnection();
        var where = activeOnly ? "WHERE is_active" : string.Empty;
        return await connection.QueryAsync<HomeContent>($"{SelectFrom} {where} ORDER BY section, sort_order, created_at;");
    }

    public async Task<HomeContent?> GetByIdAsync(Guid id)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<HomeContent>($"{SelectFrom} WHERE id = @Id;", new { Id = id });
    }

    public async Task<HomeContentImage?> GetImageAsync(Guid id)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = "SELECT image_content_type AS ContentType, image_data AS Data FROM home_contents WHERE id = @Id;";
        return await connection.QuerySingleOrDefaultAsync<HomeContentImage>(sql, new { Id = id });
    }

    public async Task<int> GetNextSortOrderAsync(string section)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(sort_order) + 1, 0) FROM home_contents WHERE section = @Section;", new { Section = section });
    }

    public async Task CreateAsync(HomeContent content, HomeContentImage? image)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = """
            INSERT INTO home_contents (
                id, section, title, body, image_content_type, image_data, sort_order, is_active,
                created_by, updated_by, created_at, updated_at)
            VALUES (
                @Id, @Section, @Title, @Body, @ImageContentType, @ImageData, @SortOrder, @IsActive,
                @CreatedBy, @UpdatedBy, @CreatedAt, @UpdatedAt);
            """;
        await connection.ExecuteAsync(sql, new
        {
            content.Id,
            content.Section,
            content.Title,
            content.Body,
            ImageContentType = image?.ContentType,
            ImageData = image?.Data,
            content.SortOrder,
            content.IsActive,
            content.CreatedBy,
            content.UpdatedBy,
            content.CreatedAt,
            content.UpdatedAt
        });
    }

    public async Task UpdateAsync(HomeContent content, HomeContentImage? image)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = """
            UPDATE home_contents SET
                title = @Title,
                body = @Body,
                image_content_type = COALESCE(@ImageContentType, image_content_type),
                image_data = COALESCE(@ImageData, image_data),
                updated_by = @UpdatedBy,
                updated_at = @UpdatedAt
            WHERE id = @Id;
            """;
        await connection.ExecuteAsync(sql, new
        {
            content.Id,
            content.Title,
            content.Body,
            ImageContentType = image?.ContentType,
            ImageData = image?.Data,
            content.UpdatedBy,
            content.UpdatedAt
        });
    }

    public async Task SetActiveAsync(Guid id, bool isActive, Guid updatedBy)
    {
        using var connection = connectionFactory.CreateConnection();
        // updated_at sengaja tidak diubah: dipakai sebagai versi URL gambar, dan gambarnya tidak berubah
        const string sql = "UPDATE home_contents SET is_active = @IsActive, updated_by = @UpdatedBy WHERE id = @Id;";
        await connection.ExecuteAsync(sql, new { Id = id, IsActive = isActive, UpdatedBy = updatedBy });
    }

    public async Task ReorderAsync(string section, IReadOnlyList<Guid> orderedIds, Guid updatedBy)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        const string sql = """
            UPDATE home_contents SET sort_order = @SortOrder, updated_by = @UpdatedBy
            WHERE id = @Id AND section = @Section;
            """;
        for (var i = 0; i < orderedIds.Count; i++)
        {
            await connection.ExecuteAsync(sql, new { Id = orderedIds[i], SortOrder = i, Section = section, UpdatedBy = updatedBy }, transaction);
        }
        transaction.Commit();
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync("DELETE FROM home_contents WHERE id = @Id;", new { Id = id }) > 0;
    }
}
