using System.Text.RegularExpressions;
using HnswNet;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.VectorData;

/// <summary>
/// The store, inside the process: the vectors in the HNSW collection of Hnsw.Net, through Microsoft.Extensions.VectorData,
/// and the keywords in a SQLite FTS5 table, merged by reciprocal rank fusion. Both live in .cache/ and are
/// rebuilt from index/ when a file there is newer; the collection is saved to a file by the provider.
/// </summary>
public sealed class HnswStore : IDisposable
{
    private readonly string _dbFile = Path.Combine(".cache", "keywords.db");
    private readonly string _graphFile = Path.Combine(".cache", "vectors.hnsw");
    private readonly HnswCollection<string, PieceRecord> _collection;
    private SqliteConnection? _db;

    public HnswStore()
    {
        Directory.CreateDirectory(".cache");
        HnswVectorStore store = new(new HnswVectorStoreOptions { Seed = 42 });
        _collection = (HnswCollection<string, PieceRecord>)store.GetCollection<string, PieceRecord>("pieces");
    }

    /// <summary>Loads the caches, or rebuilds them if they are missing or older than index/.</summary>
    public async Task EnsureAsync()
    {
        List<string> files = IndexFiles.All().ToList();
        DateTime newest = files.Count == 0 ? DateTime.MinValue : files.Max(File.GetLastWriteTimeUtc);
        bool fresh = File.Exists(_dbFile) && File.Exists(_graphFile)
            && File.GetLastWriteTimeUtc(_dbFile) >= newest && File.GetLastWriteTimeUtc(_graphFile) >= newest;
        await _collection.EnsureCollectionExistsAsync();
        if (fresh)
        {
            using FileStream stream = File.OpenRead(_graphFile);
            _collection.Load(stream);
            Open();
            return;
        }

        File.Delete(_dbFile);
        File.Delete(_graphFile);
        Open();
        Execute("CREATE TABLE chunk (id TEXT PRIMARY KEY, rowno INTEGER UNIQUE, kind TEXT, title TEXT, text TEXT)");
        Execute("CREATE VIRTUAL TABLE chunk_fts USING fts5(title, text, content='chunk', content_rowid='rowno')");
        await UpsertAsync(files.Select(IndexFiles.Read).SelectMany(PieceRecord.From).ToList());
    }

    public async Task UpsertAsync(IReadOnlyList<PieceRecord> records)
    {
        if (records.Count == 0)
        {
            return;
        }

        WriteKeywords(records);
        await _collection.UpsertAsync(records);
        Save();
    }

    private void WriteKeywords(IReadOnlyList<PieceRecord> records)
    {
        using (SqliteTransaction transaction = _db!.BeginTransaction())
        {
            foreach (PieceRecord record in records)
            {
                using SqliteCommand insert = _db.CreateCommand();
                insert.CommandText = "INSERT OR REPLACE INTO chunk (id, rowno, kind, title, text) VALUES ($id, " +
                                     "COALESCE((SELECT rowno FROM chunk WHERE id = $id), (SELECT COALESCE(MAX(rowno), 0) + 1 FROM chunk)), $kind, $title, $text)";
                insert.Parameters.AddWithValue("$id", record.Id);
                insert.Parameters.AddWithValue("$kind", record.Kind);
                insert.Parameters.AddWithValue("$title", record.Title);
                insert.Parameters.AddWithValue("$text", record.Text);
                insert.ExecuteNonQuery();
            }

            Execute("INSERT INTO chunk_fts(chunk_fts) VALUES ('rebuild')");
            transaction.Commit();
        }
    }

    public async Task DeleteAsync(IReadOnlyList<string> ids)
    {
        if (ids.Count == 0)
        {
            return;
        }

        foreach (string id in ids)
        {
            using SqliteCommand delete = _db!.CreateCommand();
            delete.CommandText = "DELETE FROM chunk WHERE id = $id";
            delete.Parameters.AddWithValue("$id", id);
            delete.ExecuteNonQuery();
        }

        Execute("INSERT INTO chunk_fts(chunk_fts) VALUES ('rebuild')");
        await _collection.DeleteAsync(ids);
        Save();
    }

    /// <summary>The best candidates for a question, keywords and vector merged, optionally of one kind.</summary>
    public async Task<List<PieceRecord>> CandidatesAsync(string question, ReadOnlyMemory<float> vector, string? kind, int top)
    {
        List<string> keywords = KeywordRanking(question, kind, top);
        VectorSearchOptions<PieceRecord> options = new();
        if (kind is not null)
        {
            options.Filter = r => r.Kind == kind;
        }

        List<string> vectors = [];
        await foreach (VectorSearchResult<PieceRecord> hit in _collection.SearchAsync(vector, top, options))
        {
            vectors.Add(hit.Record.Id);
        }

        List<string> fused = Fuse(keywords, vectors).Take(top).ToList();
        Dictionary<string, PieceRecord> records = [];
        await foreach (PieceRecord record in _collection.GetAsync(fused))
        {
            records[record.Id] = record;
        }

        return fused.Where(records.ContainsKey).Select(id => records[id]).ToList();
    }

    // Keywords: every word of the question, any of them, ranked by BM25 (FTS5 returns lower is better).
    private List<string> KeywordRanking(string question, string? kind, int top)
    {
        string[] words = Regex.Matches(question, @"[\p{L}\p{N}_]{2,}").Select(m => m.Value).Distinct().ToArray();
        if (words.Length == 0)
        {
            return [];
        }

        using SqliteCommand command = _db!.CreateCommand();
        command.CommandText = "SELECT c.id FROM chunk_fts f JOIN chunk c ON c.rowno = f.rowid WHERE chunk_fts MATCH $q" +
                              (kind is null ? "" : " AND c.kind = $kind") + $" ORDER BY bm25(chunk_fts) LIMIT {top}";
        command.Parameters.AddWithValue("$q", string.Join(" OR ", words.Select(w => $"\"{w}\"")));
        if (kind is not null)
        {
            command.Parameters.AddWithValue("$kind", kind);
        }

        List<string> ids = [];
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            ids.Add(reader.GetString(0));
        }

        return ids;
    }

    // Reciprocal rank fusion: a piece high in either list comes first, one high in both comes before them all.
    private static IEnumerable<string> Fuse(List<string> keywords, List<string> vectors)
    {
        Dictionary<string, double> score = [];
        foreach (List<string> ranking in new[] { keywords, vectors })
        {
            for (int rank = 0; rank < ranking.Count; rank++)
            {
                score[ranking[rank]] = score.GetValueOrDefault(ranking[rank]) + 1.0 / (60 + rank);
            }
        }

        return score.OrderByDescending(s => s.Value).Select(s => s.Key);
    }

    private void Open()
    {
        _db = new SqliteConnection($"Data Source={_dbFile}");
        _db.Open();
    }

    private void Execute(string sql)
    {
        using SqliteCommand command = _db!.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void Save()
    {
        using FileStream stream = File.Create(_graphFile);
        _collection.Save(stream);
    }

    public void Dispose()
    {
        _db?.Dispose();
        _collection.Dispose();
    }
}
