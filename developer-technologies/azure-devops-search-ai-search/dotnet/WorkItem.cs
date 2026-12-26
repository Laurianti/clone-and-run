using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>One work item as the Azure DevOps REST API returns it.</summary>
public sealed partial record WorkItem(int Id, Dictionary<string, JsonElement> Fields)
{
    /// <summary>The fields the index needs.</summary>
    public const string FieldNames = "System.Id,System.WorkItemType,System.Title,System.State,System.Tags,System.Description," +
                                     "Microsoft.VSTS.Common.AcceptanceCriteria,Microsoft.VSTS.TCM.ReproSteps";

    private string Type => Field("System.WorkItemType");

    public string Title => $"{Type} #{Id}: {Field("System.Title")}";

    public string Text
    {
        get
        {
            StringBuilder text = new();
            text.AppendLine(Title);
            text.AppendLine($"State: {Field("System.State")}");
            if (Field("System.Tags") is { Length: > 0 } tags)
            {
                text.AppendLine($"Tags: {tags}");
            }

            AppendSection(text, "Description", Field("System.Description"));
            AppendSection(text, "Acceptance criteria", Field("Microsoft.VSTS.Common.AcceptanceCriteria"));
            AppendSection(text, "Repro steps", Field("Microsoft.VSTS.TCM.ReproSteps"));
            return text.ToString();
        }
    }

    private string Field(string name) =>
        Fields.TryGetValue(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    private static void AppendSection(StringBuilder text, string heading, string html)
    {
        string plain = StripHtml(html);
        if (plain.Length > 0)
        {
            text.AppendLine();
            text.AppendLine($"{heading}:");
            text.AppendLine(plain);
        }
    }

    /// <summary>Work item fields are HTML: keep the text, turn block ends into line breaks.</summary>
    private static string StripHtml(string html)
    {
        string text = BlockEnd().Replace(html, "\n");
        text = Tag().Replace(text, " ");
        text = WebUtility.HtmlDecode(text);
        text = Spaces().Replace(text, " ");
        text = BlankLines().Replace(text, "\n");
        return text.Trim();
    }

    [GeneratedRegex("</(p|div|li|tr|h[1-6])>|<br ?/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex("[ \t]+")]
    private static partial Regex Spaces();

    [GeneratedRegex("\\s*\n\\s*")]
    private static partial Regex BlankLines();
}
