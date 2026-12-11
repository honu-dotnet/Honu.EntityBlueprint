namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// A target is a folder with <c>target.yaml</c> and templates. <c>-t ef</c> names a folder under the
/// templates root; <c>-t path/to/folder</c> names any folder.
/// </summary>
static class TargetFolders
{
    /// <summary>
    /// Names of the targets in the templates root, sorted.
    /// </summary>
    public static IEnumerable<string> Bundled(string templatesRoot) =>
        Directory.Exists(templatesRoot)
            ? Directory.GetDirectories(templatesRoot).Select(Path.GetFileName).OfType<string>().Order()
            : [];

    /// <summary>
    /// The folder for a <c>-t</c> argument, or null when there is none.
    /// </summary>
    public static string? Resolve(string templatesRoot, string target)
    {
        if (Directory.Exists(target))
        {
            return target;
        }

        var bundled = Path.Combine(templatesRoot, target);
        return Directory.Exists(bundled) ? bundled : null;
    }

    public static string NameOf(string folder) => Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));

    /// <summary>
    /// Every target name the model may refer to in this run: the bundled targets and those given with -t.
    /// </summary>
    public static HashSet<string> KnownNames(string templatesRoot, IEnumerable<string> targets) =>
        Bundled(templatesRoot)
            .Concat(targets.Select(t => Directory.Exists(t) ? NameOf(t) : t))
            .ToHashSet(StringComparer.Ordinal);
}
