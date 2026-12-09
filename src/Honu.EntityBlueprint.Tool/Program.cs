using Honu.EntityBlueprint;
using Honu.EntityBlueprint.Tool;

// Exit codes: 0 = success, 1 = the model or a template has errors, 2 = wrong command line.

CommandLine cli;
try
{
    cli = CommandLine.Parse(args);
}
catch (UsageException ex)
{
    Console.Error.WriteLine($"{ex.Message}\n\n{CommandLine.Usage}");
    return 2;
}

if (cli.ShowHelp)
{
    Console.WriteLine(CommandLine.Usage);
    return 0;
}
if (cli.ListTargets)
{
    foreach (var name in TargetFolders.Bundled(cli.TemplatesRoot))
        Console.WriteLine(name);
    return 0;
}
if (!cli.IsComplete)
{
    Console.Error.WriteLine(CommandLine.Usage);
    return 2;
}

var model = LoadModel(cli);
if (model == null) return 1;
Console.WriteLine($"model {model.Name}: {Count(model.Entities.Count, "entity", "entities")}, " +
                  $"{Count(model.Relations.Count, "relation", "relations")}, {Count(model.Enums.Count, "enum", "enums")}" +
                  (model.Mixins.Count > 0 ? $", {Count(model.Mixins.Count, "mixin", "mixins")}" : "") + " – OK");
if (cli.CheckOnly) return 0;

if (cli.Focus != null && !ModelFocus.Apply(model, cli.Focus, cli.Depth))
{
    Console.Error.WriteLine($"--focus: unknown entity '{cli.Focus}'");
    return 1;
}

try
{
    foreach (var target in cli.Targets)
        if (!Generate(model, target, cli)) return 1;
}
catch (Exception ex) when (ex is InvalidOperationException or Scriban.Syntax.ScriptRuntimeException)
{
    Console.Error.WriteLine("error: " + ex.Message);
    return 1;
}
return 0;


// Prints errors and warnings in the format IDEs and CI logs recognise: file(line): error: message
static ModelDef? LoadModel(CommandLine cli)
{
    var loader = new ModelLoader();
    var model = loader.Load(cli.ModelPath!, TargetFolders.KnownNames(cli.TemplatesRoot, cli.Targets));
    foreach (var d in loader.Diagnostics.OrderBy(d => d.Line))
        Console.Error.WriteLine($"{cli.ModelPath}({d.Line}): {(d.IsError ? "error" : "warning")}: {d.Message}");
    return model;
}

static bool Generate(ModelDef model, string target, CommandLine cli)
{
    var targetDir = TargetFolders.Resolve(cli.TemplatesRoot, target);
    if (targetDir == null)
    {
        Console.Error.WriteLine($"unknown target '{target}' (try --list)");
        return false;
    }

    var renderer = new Renderer(model, targetDir, cli.Focus);
    // With several targets, each gets its own subfolder.
    var outputDir = cli.Targets.Count > 1 ? Path.Combine(cli.OutputDir!, renderer.TargetName) : cli.OutputDir!;
    var result = OutputFolder.Sync(outputDir, renderer.Render());

    Console.WriteLine($"{renderer.TargetName,-8} -> {outputDir}: {Count(result.Files, "file", "files")} " +
                      $"({result.Changed} changed, {result.Deleted} deleted)");
    return true;
}

static string Count(int n, string singular, string plural) => $"{n} {(n == 1 ? singular : plural)}";
