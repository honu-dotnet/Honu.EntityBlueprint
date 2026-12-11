using Scriban.Runtime;

namespace Honu.EntityBlueprint;

/// <summary>
/// Target-neutral, resolved model. Templates see these objects with snake_case member names
/// (e.g. Entity.IsOwned -> entity.is_owned).
/// </summary>
public sealed class ModelDef
{
    public string Name { get; set; } = "";
    public string Namespace { get; set; } = "";
    public string IdType { get; set; } = "int";
    public string IdClrType => IdType switch { "long" => "long", "guid" => "Guid", _ => "int" };
    public string SourceFile { get; set; } = "";
    public int Line { get; set; } = 1;
    public int NamespaceLine { get; set; } = 1;
    public List<EnumDef> Enums { get; } = new();
    public List<MixinDef> Mixins { get; } = new();
    public List<EntityDef> Entities { get; } = new();
    public List<RelationDef> Relations { get; } = new();
    public ScriptObject Targets { get; set; } = new();

    /// <summary>
    /// Every place the model names a target (targets: section, hints), to check against the available targets.
    /// </summary>
    public List<TargetUse> TargetUses { get; } = new();

    public EntityDef? FindEntity(string name) => Entities.FirstOrDefault(e => e.Name == name);
}
