using System.Text.Json;

/// <summary>Reads the sample project in the folder data/: the same content an Azure DevOps project has, on disk.</summary>
public static class SampleReader
{
    public static List<Chunk> Read()
    {
        List<Chunk> chunks = [];
        foreach (string repository in Directory.GetDirectories("data/repositories"))
        {
            foreach (string file in Directory.GetFiles(repository, "*", SearchOption.AllDirectories))
            {
                string path = "/" + Path.GetRelativePath(repository, file).Replace('\\', '/');
                chunks.AddRange(Chunker.OfFile(Path.GetFileName(repository), path, file.Replace('\\', '/'), File.ReadAllText(file)));
            }
        }

        // the file of a wiki page has its title as name, with dashes in place of the spaces
        foreach (string page in Directory.GetFiles("data/wiki"))
        {
            string path = "/" + Path.GetFileNameWithoutExtension(page).Replace('-', ' ');
            chunks.AddRange(Chunker.OfWikiPage("plant-shop.wiki", path, page.Replace('\\', '/'), File.ReadAllText(page)));
        }

        const string workItems = "data/work-items.json";
        WorkItemPage items = JsonSerializer.Deserialize<WorkItemPage>(File.ReadAllText(workItems), JsonSerializerOptions.Web)!;
        chunks.AddRange(items.Value.SelectMany(item => Chunker.OfWorkItem(item, workItems)));
        return chunks;
    }

    private sealed record WorkItemPage(List<WorkItem> Value);
}
