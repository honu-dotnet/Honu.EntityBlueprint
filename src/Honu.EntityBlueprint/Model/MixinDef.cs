namespace Honu.EntityBlueprint;

/// <summary>
/// A named set of properties that entities include, e.g. <c>Auditable: { CreatedAt: datetime }</c>.
/// It has no table of its own: its properties are copied into every entity that includes it, and
/// targets generate an interface (<see cref="InterfaceName"/>) that those entities implement.
/// </summary>
public sealed class MixinDef
{
    public string Name { get; set; } = "";
    public int Line { get; set; }
    public List<PropertyDef> Properties { get; } = new();

    public string InterfaceName => "I" + Name;

    public override string ToString() => Name;
}
