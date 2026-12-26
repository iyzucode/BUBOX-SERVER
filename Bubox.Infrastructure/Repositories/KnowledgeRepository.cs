using Dapper;
using Bubox.Domain.Entities;
using Bubox.Domain.Interfaces;
using Bubox.Infrastructure.Data;

namespace Bubox.Infrastructure.Repositories;

public class KnowledgeRepository(IDbConnectionFactory connectionFactory) : IKnowledgeRepository
{
    private const string SelectFrom = """
        SELECT id AS Id, title AS Title, file_name AS FileName, file_size AS FileSize,
               file_updated_at AS FileUpdatedAt, sort_order AS SortOrder, is_active AS IsActive
        FROM knowledges
        """;

    public async Task<IReadOnlyList<Knowledge>> GetListAsync(bool activeOnly)
    {
        using var connection = connectionFactory.CreateConnection();
        var where = activeOnly ? "WHERE is_active" : string.Empty;
        return (await connection.QueryAsync<Knowledge>($"{SelectFrom} {where} ORDER BY sort_order, created_at;")).ToList();
    }

    public async Task<Knowledge?> GetByIdAsync(Guid id)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.QuerySingleOrDefaultAsync<Knowledge>($"{SelectFrom} WHERE id = @Id;", new { Id = id });
    }

    public async Task<KnowledgeDocument?> GetDocumentAsync(Guid id)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = "SELECT title AS Title, is_active AS IsActive, file_data AS Data FROM knowledges WHERE id = @Id;";
        return await connection.QuerySingleOrDefaultAsync<KnowledgeDocument>(sql, new { Id = id });
    }

    public async Task<Guid> CreateAsync(string title, KnowledgeFile file, Guid adminId)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = """
            INSERT INTO knowledges (title, file_name, file_size, file_data, sort_order, created_by, updated_by)
            SELECT @Title, @FileName, @FileSize, @Data, COALESCE(MAX(sort_order) + 1, 0), @AdminId, @AdminId
            FROM knowledges
            RETURNING id;
            """;
        return await connection.ExecuteScalarAsync<Guid>(sql, new
        {
            Title = title, file.FileName, FileSize = file.Data.Length, file.Data, AdminId = adminId
        });
    }

    public async Task<bool> UpdateAsync(Guid id, string title, KnowledgeFile? file, Guid adminId)
    {
        using var connection = connectionFactory.CreateConnection();
        var fileColumns = file is null
            ? string.Empty
            : "file_name = @FileName, file_size = @FileSize, file_data = @Data, file_updated_at = NOW(),";
        var sql = $"UPDATE knowledges SET title = @Title, {fileColumns} updated_by = @AdminId, updated_at = NOW() WHERE id = @Id;";
        return await connection.ExecuteAsync(sql, new
        {
            Id = id, Title = title, file?.FileName, FileSize = file?.Data.Length, file?.Data, AdminId = adminId
        }) > 0;
    }

    public async Task<bool> SetActiveAsync(Guid id, bool isActive, Guid adminId)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = "UPDATE knowledges SET is_active = @IsActive, updated_by = @AdminId, updated_at = NOW() WHERE id = @Id;";
        return await connection.ExecuteAsync(sql, new { Id = id, IsActive = isActive, AdminId = adminId }) > 0;
    }

    public async Task ReorderAsync(IReadOnlyList<Guid> orderedIds, Guid adminId)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = """
            UPDATE knowledges k
            SET sort_order = o.position - 1, updated_by = @AdminId, updated_at = NOW()
            FROM unnest(@Ids::uuid[]) WITH ORDINALITY AS o(id, position)
            WHERE k.id = o.id;
            """;
        await connection.ExecuteAsync(sql, new { Ids = orderedIds.ToArray(), AdminId = adminId });
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteAsync("DELETE FROM knowledges WHERE id = @Id;", new { Id = id }) > 0;
    }
}
