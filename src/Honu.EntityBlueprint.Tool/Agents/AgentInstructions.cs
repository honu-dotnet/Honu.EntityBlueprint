namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// Instructions for AI coding agents: the full guide printed by <c>--agent-help</c>, and the short
/// section <c>--init-agents</c> keeps in a project's AGENTS.md that points agents to it.
/// </summary>
static class AgentInstructions
{
    const string BeginMarker = "<!-- honu-blueprint:begin -->";
    const string EndMarker = "<!-- honu-blueprint:end -->";
    const string ToolPackageId = "honu.entityblueprint.tool";

    public enum Outcome { Created, Added, Updated, Unchanged }

    /// <summary>
    /// The full guide, embedded in the tool so that it always matches the installed version.
    /// </summary>
    public static string Guide()
    {
        using var stream = typeof(AgentInstructions).Assembly.GetManifestResourceStream("AgentGuide.md")
            ?? throw new InvalidOperationException("the agent guide is missing from the tool");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Adds the section to <paramref name="agentsFile"/>, or replaces the one a previous run wrote.
    /// Everything outside the markers is kept as it is.
    /// </summary>
    /// <param name="blueprintPath">The project's blueprint, or null when it is not known.</param>
    public static Outcome WriteSection(string agentsFile, string? blueprintPath)
    {
        var agentsDir = Path.GetDirectoryName(Path.GetFullPath(agentsFile))!;
        var section = Section(agentsDir, blueprintPath, IsLocalTool(agentsDir));

        if (!File.Exists(agentsFile))
        {
            Directory.CreateDirectory(agentsDir);
            File.WriteAllText(agentsFile, $"# {Path.GetFileName(agentsFile)}\n\n{section}\n");
            return Outcome.Created;
        }

        var text = File.ReadAllText(agentsFile);
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        section = section.Replace("\n", newline);

        var begin = text.IndexOf(BeginMarker, StringComparison.Ordinal);
        var end = begin < 0 ? -1 : text.IndexOf(EndMarker, begin, StringComparison.Ordinal);
        string updated;
        if (begin >= 0 && end >= 0)
        {
            updated = text[..begin] + section + text[(end + EndMarker.Length)..];
        }
        else
        {
            var separator = text.Length == 0 ? "" : text.EndsWith(newline + newline) ? "" : text.EndsWith(newline) ? newline : newline + newline;
            updated = text + separator + section + newline;
        }

        if (updated == text)
        {
            return Outcome.Unchanged;
        }

        File.WriteAllText(agentsFile, updated);
        return begin >= 0 && end >= 0 ? Outcome.Updated : Outcome.Added;
    }

    static string Section(string agentsDir, string? blueprintPath, bool localTool)
    {
        var tool = localTool ? "dotnet honu-blueprint" : "honu-blueprint";
        var blueprint = blueprintPath == null
            ? null
            : Path.GetRelativePath(agentsDir, Path.GetFullPath(blueprintPath)).Replace('\\', '/');
        var where = blueprint == null ? "a `*.blueprint.yaml` file" : $"`{blueprint}`";
        var check = $"{tool} {blueprint ?? "<blueprint.yaml>"} --check";

        return $"""
            {BeginMarker}
            ## Domain model (Honu.EntityBlueprint)

            The domain model is defined in {where}.
            Persistence classes and diagrams are generated from it by `{tool}`.

            - Before changing the model, or code generated from it, run `{tool} --agent-help`
              and follow the instructions it prints.
            - Never edit generated `*.g.*` files. Change the blueprint, validate it with
              `{check}`, and regenerate with the project's usual command.
            {EndMarker}
            """.ReplaceLineEndings("\n");
    }

    /// <summary>
    /// True when a tool manifest in <paramref name="dir"/> or above lists the tool, so that it runs
    /// as <c>dotnet honu-blueprint</c>.
    /// </summary>
    static bool IsLocalTool(string dir)
    {
        for (var current = new DirectoryInfo(dir); current != null; current = current.Parent)
        {
            foreach (var manifest in new[] { Path.Combine(current.FullName, ".config", "dotnet-tools.json"),
                                             Path.Combine(current.FullName, "dotnet-tools.json") })
            {
                if (File.Exists(manifest) && File.ReadAllText(manifest).Contains(ToolPackageId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
