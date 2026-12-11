namespace Honu.EntityBlueprint;

/// <summary>
/// Property types every target understands. Any other type name must be an enum of the model.
/// </summary>
public static class BuiltInTypes
{
    public static IReadOnlyList<string> All { get; } =
        ["string", "int", "long", "decimal", "double", "bool", "datetime", "date", "guid", "bytes"];

    public static bool Contains(string type) => All.Contains(type);
}
