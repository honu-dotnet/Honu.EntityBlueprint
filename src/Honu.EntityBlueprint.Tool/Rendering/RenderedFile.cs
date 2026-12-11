namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// One file a target produces, with its path relative to the output folder.
/// </summary>
public sealed record RenderedFile(string RelativePath, string Content);
