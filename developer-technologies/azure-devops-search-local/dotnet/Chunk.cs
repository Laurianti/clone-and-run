/// <summary>One piece of text to index, with where it comes from. Kind is code, doc, test, wiki or workitem.</summary>
public sealed record Chunk(string Kind, string Repo, string Path, string Title, string Url, int Number, string Content);
