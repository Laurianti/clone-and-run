// Runs an example from the first command of its README to the last.
//
//   dotnet run start.cs                    lists the examples
//   dotnet run start.cs deploy-a-model     creates the resources, runs the program, deletes everything

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

Example[] examples = [.. Directory.GetDirectories(".")
    .SelectMany(Directory.GetDirectories)
    .Where(folder => File.Exists(Path.Combine(folder, "README.md")))
    .Select(folder => new Example(folder))
    .OrderBy(example => example.Category).ThenBy(example => example.Name)];

if (examples.Length == 0)
{
    Console.Error.WriteLine("Run this command from the clone-and-run folder.");
    return 1;
}

Example? example = args.Length == 1
    ? examples.FirstOrDefault(e => e.Name == args[0].TrimEnd('/', '\\').Split('/', '\\')[^1])
    : null;

if (example is null)
{
    foreach (var category in examples.GroupBy(e => e.Category))
    {
        Console.WriteLine($"\n{category.Key,-36}{"Time",-44}Cost");
        foreach (Example e in category)
        {
            Console.WriteLine($"  {e.Name,-34}{e.Time.Replace(", mostly waiting", ""),-44}{e.Cost}");
        }
    }
    Console.WriteLine("\nStart one like this: dotnet run start.cs deploy-a-model");
    return args.Length == 0 ? 0 : 1;
}

string shell = !OperatingSystem.IsWindows() ? "bash" : IsInstalled("pwsh") ? "pwsh" : "powershell";
bool interrupted = false, canLeave = false;

// Ctrl+C stops the command that is running, not this program: the resources still have to be deleted
Console.CancelKeyPress += (_, key) => { key.Cancel = !canLeave; interrupted = true; };

// the programs sign in like the Azure CLI, even if Visual Studio uses another account
Environment.SetEnvironmentVariable("AZURE_TOKEN_CREDENTIALS", "AzureCliCredential");

// some commands last for an hour: a computer that falls asleep would interrupt them (for Windows, see Run)
if (OperatingSystem.IsMacOS()) Process.Start("caffeinate", $"-i -w {Environment.ProcessId}");

Console.WriteLine($"{example.Title}\nTime: {example.Time}\nCost: {example.Cost}");
if (example.Needs("New cores limit"))
{
    // without the quota the training would wait in a queue forever, with no error
    Console.WriteLine("Quota: a machine with a GPU. Ask Microsoft for it before you start: the README of this example explains how.");
}

// without this library ONNX Runtime and TorchSharp stop, and their messages speak of something else
if (OperatingSystem.IsWindows() && example.Needs("Visual C++ Redistributable")
    && !File.Exists(Path.Combine(Environment.SystemDirectory, "vcruntime140_1.dll")))
{
    Console.Error.WriteLine("Install the Visual C++ Redistributable, then start again: https://aka.ms/vc14/vc_redist.x64.exe");
    return 1;
}

bool usesAzure = example.Steps.Any(step => step.Commands.Any(command => command.StartsWith("az ")));
if (usesAzure)
{
    Console.Write("Azure subscription: ");
    // the first command answers even when the sign-in has expired, the second does not
    if (Run("az account show --query name --output tsv") != 0 || Run("az account get-access-token --output none") != 0)
    {
        Console.Error.WriteLine("Install the Azure CLI, sign in with az login, then start again.");
        return 1;
    }
    // the older 32-bit Azure CLI cannot install the ml extension, and its message does not say why
    if (OperatingSystem.IsWindows() && example.Needs("64-bit one") && Run("if ((az --version) -match '32 bit') { exit 2 }") == 2)
    {
        Console.Error.WriteLine("This example needs the 64-bit Azure CLI. To change yours: https://learn.microsoft.com/cli/azure/install-azure-cli-windows#migrate-to-64-bit-azure-cli");
        return 1;
    }
    WaitForEnter("Press Enter to start. To use another subscription, press Ctrl+C and choose it with az account set.");
}

Stopwatch clock = Stopwatch.StartNew();
Step? delete = example.Steps.LastOrDefault(step => step.Title == "Delete everything");
bool worked = true;

foreach (Step step in example.Steps.Where(step => step != delete))
{
    // new roles and deployments can need a few minutes: the steps that use them try more times
    worked = RunStep(step, attempts: !usesAzure ? 1 : step == example.Steps[0] ? 3 : 6);
    if (!worked) break;
}

if (delete is not null)
{
    WaitForEnter($"""
        Press Enter to delete everything. To keep it, press Ctrl+C and delete it later with:
          {string.Join("\n  ", delete.Commands)}
        """);
    worked &= RunStep(delete, attempts: usesAzure ? 2 : 1);
}

Console.WriteLine($"\n{(worked ? "Done" : "Something did not work, read the messages above")}. Time: {clock.Elapsed:h\\:mm\\:ss}");
return worked ? 0 : 1;

void WaitForEnter(string message)
{
    Console.WriteLine($"\n{message}");
    canLeave = true;
    // on Windows, Ctrl+C can end the reading before it ends the program: the line is null, and the answer is no
    if (Console.ReadLine() is null && !Console.IsInputRedirected) Environment.Exit(1);
    canLeave = false;
}

bool RunStep(Step step, int attempts)
{
    Console.WriteLine($"\n== {step.Title}");
    bool worked = true;
    foreach (string command in step.Commands)
    {
        worked &= RunCommand(command, attempts, step.EndsWithCtrlC);
        if (!worked && step != delete) return false;
    }
    return worked;
}

bool RunCommand(string command, int attempts, bool endsWithCtrlC)
{
    for (int attempt = 1; ; attempt++)
    {
        interrupted = false;
        Console.WriteLine($"\n> {command}\n");
        if (endsWithCtrlC) Console.WriteLine("This program does not stop by itself: when you have finished, press Ctrl+C.\n");
        Stopwatch run = Stopwatch.StartNew();
        if (Run(command) == 0 || (interrupted && endsWithCtrlC)) return true;

        // a program or a training that ran for longer may have cost money: once is enough
        bool canRepeat = run.Elapsed < TimeSpan.FromMinutes(5) || (command.StartsWith("az ") && !command.Contains(" job create "));
        if (interrupted || !canRepeat || attempt == attempts) return false;

        Console.WriteLine($"""

            It did not work. Azure sometimes needs a few minutes: trying again in one minute, {attempt + 1} of {attempts}.
            To stop trying, press Ctrl+C.
            """);
        for (int second = 0; second < 60 && !interrupted; second++) Thread.Sleep(1000);
        if (interrupted) return false;
    }
}

int Run(string command)
{
    string[] arguments = shell switch
    {
        "bash" => ["-c", command],
        "pwsh" => ["-NoProfile", "-Command", $"$ErrorActionPreference = 'Stop'; {command}; exit $LASTEXITCODE"],
        // Windows PowerShell 5.1: there curl is another command, and npx is a script, which is blocked by default
        _ => ["-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-Command", $"$ErrorActionPreference = 'Stop'; Remove-Item Alias:curl; {command}; exit $LASTEXITCODE"],
    };
    ProcessStartInfo start = new(shell, arguments) { WorkingDirectory = example.Folder };

    // the Azure CLI writes pages of JSON about everything it creates: only the commands that ask for something show it
    string verb = command.Split(" --")[0].Split(' ')[^1];
    if (verb is not ("show" or "list" or "get-logs" or "trigger")) start.Environment["AZURE_CORE_OUTPUT"] = "none";

    using Process process = Process.Start(start)!;
    while (!process.WaitForExit(TimeSpan.FromSeconds(50)))
    {
        if (OperatingSystem.IsWindows()) SetThreadExecutionState(1); // tells Windows that the computer is in use
    }
    return process.ExitCode;
}

[DllImport("kernel32.dll")]
static extern uint SetThreadExecutionState(uint flags);

static bool IsInstalled(string program) => (Environment.GetEnvironmentVariable("PATH") ?? "")
    .Split(Path.PathSeparator)
    .Any(folder => File.Exists(Path.Combine(folder, program + ".exe")));

record Step(string Title, string[] Commands, bool EndsWithCtrlC);

class Example(string folder)
{
    // Azure keeps the names of some deleted resources for days, and the names come from the resource group:
    // the group gets a new ending at every run, so an example can start again at once
    static readonly string ending = Path.GetRandomFileName()[..4];

    readonly string text = Regex.Replace(
        File.ReadAllText(Path.Combine(folder, "README.md")).ReplaceLineEndings("\n"),
        "rg-clone-[a-z0-9-]*[a-z0-9]",
        "$0-" + ending);

    public string Folder => Path.GetFullPath(folder);
    public string Name => Path.GetFileName(folder);
    public string Category => Path.GetFileName(Path.GetDirectoryName(folder)!);
    public string Title => Find("^# (.+)$");
    public string Time => Find(@"^- \*\*Time:\*\* (.+)$");
    public string Cost => Find(@"^- \*\*Cost:\*\* (.+)$");

    public bool Needs(string program) => text.Contains(program);

    // "## 1. Title", then the text with its ```bash blocks, up to the next "## "
    public Step[] Steps => field ??= [.. Regex
        .Matches(text, @"^## \d+\. (.+)\n((?:(?!## ).*\n)*)", RegexOptions.Multiline)
        .Select(step => new Step(
            step.Groups[1].Value,
            [.. Regex.Matches(step.Groups[2].Value, @"^```bash\n((?:(?!```).*\n)*)", RegexOptions.Multiline)
                .SelectMany(block => block.Groups[1].Value.Split('\n', StringSplitOptions.RemoveEmptyEntries))],
            step.Groups[2].Value.Contains("Ctrl+C")))
        .Where(step => step.Commands.Length > 0)];

    string Find(string pattern) => Regex.Match(text, pattern, RegexOptions.Multiline).Groups[1].Value;
}
