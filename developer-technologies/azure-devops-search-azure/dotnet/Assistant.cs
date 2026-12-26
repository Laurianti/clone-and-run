using System.Text;
using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Models;
using OpenAI;
using OpenAI.Chat;
using OpenAI.Embeddings;

/// <summary>Finds the passages that may answer a question, then lets the model answer from them, with the sources.</summary>
public static class Assistant
{
    private const string ChatModel = "gpt-5.4-mini";

    // The last sentence names two languages on purpose: with "answer in the language of the question"
    // the model often answers in the language of the passages.
    private const string Instructions =
        "You answer questions about a software project using only the passages provided. " +
        "Cite the passages you use as [n]. If the passages do not contain the answer, say so and cite nothing. " +
        "When asked where something is implemented, answer with the path of the source file and the " +
        "class or method, taken from the passages marked (code); wiki and work items only confirm the rule. " +
        "Write plain text, without Markdown. " +
        "If the question is in English, answer in English; if it is in French, answer in French, and so on.";

    public static async Task AnswerAsync(string question, SearchIndexClient indexes, OpenAIClient models)
    {
        List<SearchDocument> passages = await FindAsync(question, indexes.GetSearchClient(IndexBuilder.IndexName), models);

        StringBuilder context = new();
        for (int i = 0; i < passages.Count; i++)
        {
            context.AppendLine($"[{i + 1}] ({passages[i]["kind"]}) {passages[i]["title"]}");
            context.AppendLine($"{passages[i]["content"]}");
            context.AppendLine();
        }

        ChatCompletion completion = await models.GetChatClient(ChatModel).CompleteChatAsync(
            new SystemChatMessage(Instructions),
            new UserChatMessage($"Question: {question}\n\nPassages:\n{context}"));
        string answer = completion.Content[0].Text;

        Console.WriteLine(answer);
        Console.WriteLine();
        for (int i = 0; i < passages.Count; i++)
        {
            if (answer.Contains($"[{i + 1}]"))
            {
                Console.WriteLine($"[{i + 1}] {passages[i]["kind"]}: {passages[i]["title"]}");
                Console.WriteLine($"    {passages[i]["url"]}");
            }
        }
    }

    /// <summary>
    /// Two hybrid searches, by words and by vector: one on source files only, one on everything, so that the
    /// code is not crowded out by the wiki and the work items that describe the same rule in prose.
    /// </summary>
    private static async Task<List<SearchDocument>> FindAsync(string question, SearchClient search, OpenAIClient models)
    {
        OpenAIEmbedding vector = await models.GetEmbeddingClient(IndexBuilder.EmbeddingModel).GenerateEmbeddingAsync(question);

        List<SearchDocument> passages = [];
        foreach ((string? filter, int keep, bool semantic) in new (string?, int, bool)[] { ("kind eq 'code'", 3, false), (null, 4, true) })
        {
            SearchOptions options = new()
            {
                Size = 10,
                Filter = filter,
                Select = { "id", "kind", "title", "url", "content" },
                VectorSearch = new VectorSearchOptions
                {
                    Queries = { new VectorizedQuery(vector.ToFloats()) { KNearestNeighborsCount = 30, Fields = { "vector" } } },
                },
            };
            if (semantic)
            {
                // the semantic ranker helps with prose, but it moves source code behind the comments that describe it
                options.QueryType = SearchQueryType.Semantic;
                options.SemanticSearch = new SemanticSearchOptions { SemanticConfigurationName = "default" };
            }

            SearchResults<SearchDocument> results = await search.SearchAsync<SearchDocument>(question, options);
            int kept = 0;
            await foreach (SearchResult<SearchDocument> result in results.GetResultsAsync())
            {
                // at most two pieces from the same source
                SearchDocument document = result.Document;
                if (passages.Any(p => Equals(p["id"], document["id"])) || passages.Count(p => Equals(p["title"], document["title"])) >= 2)
                {
                    continue;
                }

                passages.Add(document);
                if (++kept == keep)
                {
                    break;
                }
            }
        }

        return passages;
    }
}
