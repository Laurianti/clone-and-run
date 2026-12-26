using System.Text.RegularExpressions;
using Microsoft.Extensions.VectorData;

/// <summary>
/// The store, behind a Microsoft.Extensions.VectorData connector that does the hybrid search itself,
/// words and vector together. The connector is the one of Azure AI Search, and nothing here depends on it.
/// </summary>
public sealed class MevdStore(VectorStoreCollection<string, PieceRecord> collection)
{
    /// <summary>Creates the index again, so that nothing is left of what was in it.</summary>
    public async Task ReplaceAsync(IReadOnlyList<PieceRecord> records)
    {
        await collection.EnsureCollectionDeletedAsync();
        await collection.EnsureCollectionExistsAsync();

        // in batches: Azure AI Search takes at most 1000 documents per request
        foreach (PieceRecord[] batch in records.Chunk(200))
        {
            await collection.UpsertAsync(batch);
        }
    }

    /// <summary>The best candidates for a question, words and vector merged by the service, optionally of one kind.</summary>
    public async Task<List<PieceRecord>> CandidatesAsync(string question, ReadOnlyMemory<float> vector, string? kind, int top)
    {
        IKeywordHybridSearchable<PieceRecord> hybrid = (IKeywordHybridSearchable<PieceRecord>)collection;
        List<string> words = Regex.Matches(question, @"[\p{L}\p{N}_]{2,}").Select(m => m.Value).Distinct().ToList();
        HybridSearchOptions<PieceRecord> options = new();
        if (kind is not null)
        {
            options.Filter = r => r.Kind == kind;
        }

        List<PieceRecord> records = [];
        await foreach (VectorSearchResult<PieceRecord> hit in hybrid.HybridSearchAsync(vector, words, top, options))
        {
            records.Add(hit.Record);
        }

        return records;
    }
}
