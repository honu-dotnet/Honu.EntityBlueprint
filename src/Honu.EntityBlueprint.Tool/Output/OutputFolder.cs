namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// Puts generated files into a folder. Generated files (<c>*.g.*</c>) that are no longer produced
/// are deleted; any other file, such as the hand-written half of a partial class, is left alone.
/// </summary>
static class OutputFolder
{
    public sealed record Result(int Files, int Changed, int Deleted);

    public static Result Sync(string folder, IEnumerable<RenderedFile> outputs)
    {
        Directory.CreateDirectory(folder);

        var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int changed = 0;
        foreach (var output in outputs)
        {
            var file = Path.GetFullPath(Path.Combine(folder, output.RelativePath));
            written.Add(file);
            if (WriteIfChanged(file, output.Content))
            {
                changed++;
            }
        }

        int deleted = 0;
        foreach (var file in Directory.GetFiles(folder, "*.g.*", SearchOption.AllDirectories))
        {
            if (written.Contains(Path.GetFullPath(file)))
            {
                continue;
            }

            File.Delete(file);
            deleted++;
        }

        return new Result(written.Count, changed, deleted);
    }

    /// <summary>
    /// Leaves an unchanged file untouched, so its timestamp does not trigger an incremental build.
    /// </summary>
    static bool WriteIfChanged(string file, string content)
    {
        if (File.Exists(file) && File.ReadAllText(file) == content)
        {
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return true;
    }
}
