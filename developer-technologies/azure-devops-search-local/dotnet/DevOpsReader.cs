using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure.Core;

/// <summary>Reads the text of a project from the Azure DevOps REST API: files of the repositories, wiki pages and work items.</summary>
public sealed class DevOpsReader(HttpClient http, string organization, string project)
{
    private const string Api = "api-version=7.1";

    /// <summary>The scope of the token for dev.azure.com: this is the public application ID of Azure DevOps.</summary>
    private const string Scope = "499b84ac-1321-427f-aa17-267ca6975798/.default";

    /// <summary>Files read from the repositories; everything else (images, binaries) is skipped.</summary>
    private static readonly HashSet<string> TextExtensions =
    [
        ".cs", ".csproj", ".sln", ".slnx", ".props", ".targets", ".razor", ".cshtml", ".fs", ".vb",
        ".java", ".kt", ".js", ".jsx", ".ts", ".tsx", ".py", ".go", ".rs", ".rb", ".php", ".html", ".css",
        ".md", ".txt", ".json", ".yml", ".yaml", ".xml", ".sql", ".ps1", ".sh", ".http", ".bicep", ".tf",
    ];

    private static readonly string[] TextFileNames = ["Dockerfile"];

    public static async Task<List<Chunk>> ReadAsync(TokenCredential credential, string organization, string project)
    {
        AccessToken token = await credential.GetTokenAsync(new TokenRequestContext([Scope]), CancellationToken.None);
        using HttpClient http = new() { BaseAddress = new Uri($"https://dev.azure.com/{organization}/") };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        DevOpsReader reader = new(http, organization, project);
        return [.. await reader.ReadRepositoriesAsync(), .. await reader.ReadWikiAsync(), .. await reader.ReadWorkItemsAsync()];
    }

    private async Task<List<Chunk>> ReadRepositoriesAsync()
    {
        List<Chunk> chunks = [];
        Page<Repository> repositories = (await http.GetFromJsonAsync<Page<Repository>>($"{project}/_apis/git/repositories?{Api}"))!;
        foreach (Repository repo in repositories.Value)
        {
            Page<Item> items;
            try
            {
                items = (await http.GetFromJsonAsync<Page<Item>>(
                    $"{project}/_apis/git/repositories/{repo.Id}/items?recursionLevel=Full&$format=json&{Api}"))!;
            }
            catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound)
            {
                // a repository without commits has no items yet
                Console.WriteLine($"repository {repo.Name}: empty, skipped");
                continue;
            }

            int files = 0, skipped = 0;
            foreach (Item item in items.Value.Where(item => !item.IsFolder && IsText(item.Path)))
            {
                Item full = (await http.GetFromJsonAsync<Item>(
                    $"{project}/_apis/git/repositories/{repo.Id}/items?path={Uri.EscapeDataString(item.Path)}&includeContent=true&$format=json&{Api}"))!;
                if (string.IsNullOrWhiteSpace(full.Content) || full.Content.Length > 200_000 || IsGenerated(item.Path, full.Content))
                {
                    skipped++;
                    continue;
                }

                string url = $"{repo.WebUrl}?path={Uri.EscapeDataString(item.Path)}";
                chunks.AddRange(Chunker.OfFile(repo.Name, item.Path, url, full.Content));
                files++;
            }

            Console.WriteLine($"repository {repo.Name}: {files} files, {skipped} skipped");
        }

        return chunks;
    }

    private async Task<List<Chunk>> ReadWikiAsync()
    {
        List<Chunk> chunks = [];
        Page<Wiki> wikis = (await http.GetFromJsonAsync<Page<Wiki>>($"{project}/_apis/wiki/wikis?{Api}"))!;
        foreach (Wiki wiki in wikis.Value)
        {
            WikiPage root = (await http.GetFromJsonAsync<WikiPage>(
                $"{project}/_apis/wiki/wikis/{wiki.Id}/pages?path=/&recursionLevel=Full&{Api}"))!;
            int pages = 0;
            foreach (WikiPage page in Flatten(root).Where(page => page.Path != "/"))
            {
                WikiPage full = (await http.GetFromJsonAsync<WikiPage>(
                    $"{project}/_apis/wiki/wikis/{wiki.Id}/pages?path={Uri.EscapeDataString(page.Path)}&includeContent=true&{Api}"))!;
                if (string.IsNullOrWhiteSpace(full.Content))
                {
                    continue;
                }

                chunks.AddRange(Chunker.OfWikiPage(wiki.Name, page.Path, page.RemoteUrl, full.Content));
                pages++;
            }

            Console.WriteLine($"wiki {wiki.Name}: {pages} pages");
        }

        return chunks;
    }

    private async Task<List<Chunk>> ReadWorkItemsAsync()
    {
        List<Chunk> chunks = [];
        using HttpResponseMessage response = await http.PostAsJsonAsync($"{project}/_apis/wit/wiql?{Api}",
            new { query = "SELECT [System.Id] FROM WorkItems WHERE [System.TeamProject] = @project ORDER BY [System.Id]" });
        response.EnsureSuccessStatusCode();
        WiqlResult result = (await response.Content.ReadFromJsonAsync<WiqlResult>())!;
        foreach (int[] ids in result.WorkItems.Select(reference => reference.Id).Chunk(200))
        {
            Page<WorkItem> items = (await http.GetFromJsonAsync<Page<WorkItem>>(
                $"{project}/_apis/wit/workitems?ids={string.Join(',', ids)}&fields={WorkItem.FieldNames}&{Api}"))!;
            chunks.AddRange(items.Value.SelectMany(item =>
                Chunker.OfWorkItem(item, $"https://dev.azure.com/{organization}/{project}/_workitems/edit/{item.Id}")));
        }

        Console.WriteLine($"work items: {result.WorkItems.Count}");
        return chunks;
    }

    private static bool IsText(string path) =>
        TextFileNames.Contains(Path.GetFileName(path)) || TextExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>In a source file nobody writes lines of 2,000 characters: it is minified or it holds encoded data.</summary>
    private static bool IsGenerated(string path, string content) =>
        Chunker.KindOf(path) != "doc" && content.Split('\n').Any(line => line.Length > 2_000);

    private static IEnumerable<WikiPage> Flatten(WikiPage page) => [page, .. (page.SubPages ?? []).SelectMany(Flatten)];

    // Shapes of the JSON answers of Azure DevOps, only the properties used here.
    private sealed record Page<T>(List<T> Value);

    private sealed record Repository(string Id, string Name, string WebUrl);

    private sealed record Item(string Path, bool IsFolder, string? Content);

    private sealed record Wiki(string Id, string Name);

    private sealed record WikiPage(string Path, string RemoteUrl, string? Content, List<WikiPage>? SubPages);

    private sealed record WiqlResult(List<WorkItemReference> WorkItems);

    private sealed record WorkItemReference(int Id);
}
