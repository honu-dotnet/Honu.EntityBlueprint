namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// What <c>honu-blueprint</c> prints: problems to stderr, progress to stdout.
/// </summary>
static class ConsoleReport
{
    /// <summary>
    /// Prints errors and warnings in the format IDEs and CI logs recognise: file(line): error: message
    /// </summary>
    public static void Diagnostics(string modelPath, IEnumerable<ModelDiagnostic> diagnostics)
    {
        foreach (var d in diagnostics.OrderBy(d => d.Line))
        {
            Console.Error.WriteLine($"{modelPath}({d.Line}): {(d.IsError ? "error" : "warning")}: {d.Message}");
        }
    }

    public static void ModelLoaded(ModelDef model)
    {
        Console.WriteLine($"model {model.Name}: {Count(model.Entities.Count, "entity", "entities")}, " +
                          $"{Count(model.Relations.Count, "relation", "relations")}, {Count(model.Enums.Count, "enum", "enums")}" +
                          (model.Mixins.Count > 0 ? $", {Count(model.Mixins.Count, "mixin", "mixins")}" : "") + " – OK");
    }

    public static void TargetWritten(string targetName, string outputDir, OutputFolder.Result result)
    {
        Console.WriteLine($"{targetName,-8} -> {outputDir}: {Count(result.Files, "file", "files")} " +
                          $"({result.Changed} changed, {result.Deleted} deleted)");
    }

    static string Count(int n, string singular, string plural) => $"{n} {(n == 1 ? singular : plural)}";
}
