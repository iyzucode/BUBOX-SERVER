using System.Data;
using Dapper;
using Bubox.Domain.Interfaces;
using Bubox.Infrastructure.Data;

namespace Bubox.Infrastructure.Repositories;

public class BookClosingRepository(IDbConnectionFactory connectionFactory) : IBookClosingRepository
{
    private const string Columns = """
        id AS Id, date_from AS DateFrom, date_to AS DateTo, result::text AS ResultJson, note AS Note,
        closed_at AS ClosedAt, closed_by AS ClosedBy, closed_by_name AS ClosedByName,
        reopened_at AS ReopenedAt, reopened_by_name AS ReopenedByName, reopen_reason AS ReopenReason
        """;

    // Tutup & batal tutup buku bergantian, agar "yang terakhir" tidak berubah di tengah jalan
    private const string LockTable = "LOCK TABLE book_closings IN SHARE ROW EXCLUSIVE MODE;";

    public async Task<IReadOnlyList<BookClosingRow>> GetAllAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"SELECT {Columns} FROM book_closings ORDER BY date_to DESC, closed_at DESC;";
        return (await connection.QueryAsync<BookClosingRow>(sql)).ToList();
    }

    public async Task<BookClosingRow?> GetByIdAsync(Guid id)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = $"SELECT {Columns}, detail::text AS DetailJson FROM book_closings WHERE id = @Id;";
        return await connection.QuerySingleOrDefaultAsync<BookClosingRow>(sql, new { Id = id });
    }

    public async Task<DateTime?> GetFirstSaleDateAsync(string timeZoneId)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = "SELECT (MIN(paid_at) AT TIME ZONE @TimeZoneId)::date FROM orders;";
        return await connection.ExecuteScalarAsync<DateTime?>(sql, new { TimeZoneId = timeZoneId });
    }

    public async Task<IReadOnlyList<string>> GetMenusWithoutCostAsync(SalesReportRange range)
    {
        using var connection = connectionFactory.CreateConnection();
        const string sql = """
            SELECT DISTINCT m.name
            FROM orders o
            JOIN order_days d ON d.order_id = o.id
            JOIN order_items i ON i.order_day_id = d.id
            JOIN menus m ON m.id = i.menu_id
            WHERE o.paid_at >= @FromUtc AND o.paid_at < @ToUtc
              AND d.status_code NOT IN ('CANCELLED', 'CANCELLED_BY_ADMIN')
              AND i.unit_cost IS NULL
            ORDER BY m.name;
            """;
        return (await connection.QueryAsync<string>(sql, range)).ToList();
    }

    public async Task<int> CountPaymentsToReviewAsync()
    {
        using var connection = connectionFactory.CreateConnection();
        return await connection.ExecuteScalarAsync<int>("SELECT COUNT(*)::int FROM payments WHERE needs_review;");
    }

    public Task<bool> TryInsertAsync(BookClosingRow row, Guid? previousId)
    {
        const string sql = """
            INSERT INTO book_closings (id, date_from, date_to, result, detail, note, closed_at, closed_by, closed_by_name)
            SELECT @Id, @DateFrom::date, @DateTo::date, @ResultJson::jsonb, @DetailJson::jsonb, @Note, @ClosedAt, @ClosedBy, @ClosedByName
            WHERE (SELECT id FROM book_closings WHERE reopened_at IS NULL ORDER BY date_to DESC LIMIT 1)
                  IS NOT DISTINCT FROM @PreviousId::uuid;
            """;
        return ExecuteLockedAsync(sql, new
        {
            row.Id, row.DateFrom, row.DateTo, row.ResultJson, row.DetailJson, row.Note, row.ClosedAt, row.ClosedBy, row.ClosedByName,
            PreviousId = previousId
        });
    }

    public Task<bool> TryReopenAsync(Guid id, Guid userId, string userName, string reason, DateTime nowUtc)
    {
        const string sql = """
            UPDATE book_closings b
            SET reopened_at = @Now, reopened_by = @UserId, reopened_by_name = @UserName, reopen_reason = @Reason
            WHERE b.id = @Id AND b.reopened_at IS NULL
              AND NOT EXISTS (SELECT 1 FROM book_closings n WHERE n.reopened_at IS NULL AND n.date_from > b.date_to);
            """;
        return ExecuteLockedAsync(sql, new { Id = id, UserId = userId, UserName = userName, Reason = reason, Now = nowUtc });
    }

    private async Task<bool> ExecuteLockedAsync(string sql, object parameters)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        await connection.ExecuteAsync(LockTable, transaction: transaction);
        var affected = await connection.ExecuteAsync(sql, parameters, transaction);
        transaction.Commit();
        return affected == 1;
    }
}
