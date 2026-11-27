using Duende.Storage.Pagination;
using Duende.Storage.Querying;

namespace Test.Extensions;

/// <summary>
/// Helpers for the Duende storage admin query APIs, which return one page at a time (25 items by
/// default). The admin pages list everything, so these read every page.
/// </summary>
public static class StorageQueryPaging
{
    /// <summary>
    /// Reads every page of a query by following continuation tokens. <paramref name="queryPage"/>
    /// runs the query for the supplied range.
    /// </summary>
    public static async Task<IReadOnlyList<TItem>> ReadAllAsync<TItem>(
        Func<DataRange, Task<QueryResult<TItem>>> queryPage)
    {
        ArgumentNullException.ThrowIfNull(queryPage);

        var items = new List<TItem>();
        var range = DataRange.FromContinuationToken(ContinuationTokenDataRange.Beginning(DataRangeSize.MaxValue));

        while (true)
        {
            var page = await queryPage(range);
            items.AddRange(page.Items);

            if (!page.HasMoreData || page.NextToken is not { } next || page.Items.Count == 0)
            {
                return items;
            }

            range = DataRange.FromContinuationToken(next, DataRangeSize.MaxValue);
        }
    }

    /// <summary>
    /// Returns the total number of items. Uses the store's total count when it provides one
    /// (reading a single item), and falls back to reading all pages otherwise.
    /// </summary>
    public static async Task<int> CountAsync<TItem>(Func<DataRange, Task<QueryResult<TItem>>> queryPage)
    {
        ArgumentNullException.ThrowIfNull(queryPage);

        var first = await queryPage(DataRange.FromContinuationToken(ContinuationTokenDataRange.Beginning(1)));
        if (first.TotalCount is { } total)
        {
            return checked((int)total);
        }

        return (await ReadAllAsync(queryPage)).Count;
    }
}
