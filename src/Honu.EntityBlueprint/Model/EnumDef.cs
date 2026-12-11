namespace Honu.EntityBlueprint;

public sealed class EnumDef
{
    public string Name { get; set; } = "";
    public int Line { get; set; }
    public List<string> Values { get; } = new();
}
