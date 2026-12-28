using System.Text;
using TokenHud.Core.Handoff;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
    PrintUsage();
    return args.Length == 0 ? 1 : 0;
}

if (!string.Equals(args[0], "handoff", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"Unknown command '{args[0]}'.");
    PrintUsage();
    return 1;
}

string? inputPath = null;
var provider = "auto";
var maxTokens = 2_200;
string? outPath = null;
string? title = null;
var refine = false;
string? endpoint = null;
string? model = null;

for (var i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--provider" when i + 1 < args.Length:
            provider = args[++i];
            break;
        case "--max-tokens" when i + 1 < args.Length:
            if (!int.TryParse(args[++i], out maxTokens) || maxTokens < 150)
            {
                Console.Error.WriteLine("Error: --max-tokens must be an integer >= 150.");
                return 1;
            }

            break;
        case "--out" when i + 1 < args.Length:
            outPath = args[++i];
            break;
        case "--title" when i + 1 < args.Length:
            title = args[++i];
            break;
        case "--refine":
            refine = true;
            break;
        case "--endpoint" when i + 1 < args.Length:
            endpoint = args[++i];
            break;
        case "--model" when i + 1 < args.Length:
            model = args[++i];
            break;
        case "-h" or "--help":
            PrintUsage();
            return 0;
        default:
            if (args[i].StartsWith('-'))
            {
                Console.Error.WriteLine($"Error: unknown or incomplete option '{args[i]}'.");
                PrintUsage();
                return 1;
            }

            if (inputPath is null)
            {
                inputPath = args[i];
            }
            else
            {
                Console.Error.WriteLine($"Error: unexpected argument '{args[i]}'.");
                PrintUsage();
                return 1;
            }

            break;
    }
}

if (string.IsNullOrWhiteSpace(inputPath))
{
    Console.Error.WriteLine("Error: missing transcript file path.");
    PrintUsage();
    return 1;
}

if (!File.Exists(inputPath))
{
    Console.Error.WriteLine($"Error: file not found: {inputPath}");
    return 1;
}

ISessionTranscriptReader reader;
try
{
    reader = HandoffAutoDetector.ResolveReader(inputPath, provider);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}

var hint = new TranscriptMetadata(reader.ProviderName, title, null, null, null, null, null);
var document = await reader.ReadAsync(inputPath, hint);
var options = new HandoffOptions(MaxEstimatedTokens: maxTokens);
var packet = new DeterministicHandoffGenerator().Generate(document, options);

if (refine)
{
    using var httpClient = new HttpClient();
    var refiner = new HttpHandoffRefiner(new HandoffRefinerOptions(true, endpoint, model), httpClient);
    packet = await refiner.RefineAsync(packet, document, options);
}

foreach (var warning in packet.Warnings)
{
    Console.Error.WriteLine($"Warning: {warning}");
}

if (!string.IsNullOrWhiteSpace(outPath))
{
    var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
    if (!string.IsNullOrEmpty(dir))
    {
        Directory.CreateDirectory(dir);
    }

    await File.WriteAllTextAsync(outPath, packet.Markdown, Encoding.UTF8);
    Console.Error.WriteLine(
        $"Saved handoff ({reader.ProviderName}) · Before: ~{packet.BeforeTokens} -> Handoff: ~{packet.EstimatedHandoffTokens} tokens (~{packet.ReductionPercent:0.#}% smaller) -> {outPath}");
}
else
{
    Console.WriteLine(packet.Markdown);
}

return 0;

static void PrintUsage()
{
    Console.Error.WriteLine("Usage: tokenhud-cli handoff <path> [--provider auto|codex|antigravity|claude] [--max-tokens N] [--title TEXT] [--out FILE] [--refine --endpoint URL --model NAME]");
}
