/// <summary>One passage found, with where it comes from and the score of the reranker.</summary>
public sealed record Passage(string Id, string Kind, string Title, string Url, string Text, float Score);

/// <summary>
/// The search: the store gives the candidates, keywords and vector together, and the cross-encoder re-orders them.
/// Two passes, source files first and then everything: otherwise the prose about a rule hides the code that applies it.
/// </summary>
public sealed class SearchEngine(HnswStore store, string modelsFolder) : IDisposable
{
    private const int Candidates = 50;
    private const int Reranked = 20;

    private readonly Embedder _embedder = new(modelsFolder);
    private readonly Reranker _reranker = new(modelsFolder);

    public async Task<List<Passage>> SearchAsync(string question)
    {
        float[] query = _embedder.EmbedQuery(question);
        List<Passage> passages = [];
        foreach ((string? kind, int keep) in new (string?, int)[] { ("code", 2), (null, 3) })
        {
            List<PieceRecord> candidates = await store.CandidatesAsync(question, query, kind, Candidates);
            IEnumerable<Passage> ranked = candidates
                .Take(Reranked)
                .Select(r => new Passage(r.Id, r.Kind, r.Title, r.Url, r.Text, _reranker.Score(question, r.Text)))
                .OrderByDescending(p => p.Score);
            int kept = 0;
            foreach (Passage passage in ranked)
            {
                // at most two passages from the same source
                if (passages.Any(p => p.Id == passage.Id) || passages.Count(p => p.Title == passage.Title) >= 2)
                {
                    continue;
                }

                passages.Add(passage);
                if (++kept == keep)
                {
                    break;
                }
            }
        }

        return [.. passages.OrderByDescending(p => p.Score)];
    }

    public void Dispose()
    {
        _embedder.Dispose();
        _reranker.Dispose();
    }
}
