/// <summary>
/// Keeps the folder index/ up to date with a project: one JSON file per source, rewritten only when its text
/// changed. Then it sends the same changes to the store.
/// </summary>
public static class IndexBuilder
{
    public static async Task RunAsync(List<Chunk> chunks, HnswStore store, string modelsFolder)
    {
        Console.WriteLine($"{chunks.Count} pieces read: " +
            string.Join(", ", chunks.GroupBy(c => c.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")));

        // the store first: caches that are missing or stale are rebuilt from index/ as it is now, then they get the changes
        await store.EnsureAsync();
        using Embedder embedder = new(modelsFolder);
        HashSet<string> written = [];
        List<PieceRecord> changed = [];
        List<string> removed = [];
        int unchanged = 0, updated = 0, created = 0;
        foreach (IGrouping<(string Kind, string Repo, string Path), Chunk> source in chunks.GroupBy(c => (c.Kind, c.Repo, c.Path)))
        {
            string file = IndexFiles.PathFor(source.Key.Kind, source.Key.Repo, source.Key.Path);
            written.Add(Path.GetFullPath(file));
            List<Chunk> pieces = source.OrderBy(c => c.Number).ToList();

            if (File.Exists(file))
            {
                IndexedSource existing = IndexFiles.Read(file);
                bool same = existing.Model == Embedder.ModelName
                    && existing.Chunks.Count == pieces.Count
                    && existing.Chunks.Zip(pieces).All(pair => pair.First.Text == pair.Second.Content);
                if (same)
                {
                    unchanged++;
                    continue;
                }

                // pieces beyond the new count disappear from the store too
                removed.AddRange(existing.Chunks.Skip(pieces.Count).Select(c => PieceRecord.IdFor(existing.Kind, existing.Repo, existing.Path, c.Number)));
                updated++;
            }
            else
            {
                created++;
            }

            Chunk first = pieces[0];
            List<IndexedChunk> indexed = pieces
                .Select(piece => new IndexedChunk(piece.Number, piece.Content, IndexedChunk.Encode(embedder.EmbedPassage(piece.Content))))
                .ToList();
            IndexedSource fresh = new(first.Kind, first.Repo, first.Path, first.Title, first.Url, Embedder.ModelName, indexed);
            IndexFiles.Write(file, fresh);
            changed.AddRange(PieceRecord.From(fresh));
        }

        int stale = 0;
        foreach (string file in IndexFiles.All().Where(file => !written.Contains(Path.GetFullPath(file))).ToList())
        {
            IndexedSource gone = IndexFiles.Read(file);
            removed.AddRange(gone.Chunks.Select(c => PieceRecord.IdFor(gone.Kind, gone.Repo, gone.Path, c.Number)));
            File.Delete(file);
            stale++;
        }

        await store.DeleteAsync(removed);
        await store.UpsertAsync(changed);
        Console.WriteLine($"index/: {created} new, {updated} updated, {unchanged} unchanged, {stale} removed");
    }
}
