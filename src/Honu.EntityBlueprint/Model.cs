using Scriban.Runtime;

namespace Honu.EntityBlueprint;

// Target-neutral, resolved model. Templates see these objects with snake_case member names
// (e.g. Entity.IsOwned -> entity.is_owned).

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

/// <summary>
/// A place in the model that names a target, e.g. the <c>ef:</c> in <c>ef: { table: Products }</c>.
/// </summary>
/// <param name="Where">Readable location for messages, e.g. "entity Product".</param>
public sealed record TargetUse(string Target, string Where, int Line);

/// <summary>
/// Property types every target understands. Any other type name must be an enum of the model.
/// </summary>
public static class BuiltInTypes
{
    public static IReadOnlyList<string> All { get; } =
        ["string", "int", "long", "decimal", "double", "bool", "datetime", "date", "guid", "bytes"];

    public static bool Contains(string type) => All.Contains(type);
}

public sealed class EnumDef
{
    public string Name { get; set; } = "";
    public int Line { get; set; }
    public List<string> Values { get; } = new();
}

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

public sealed class EntityDef
{
    public string Name { get; set; } = "";
    public string Plural { get; set; } = "";
    public int Line { get; set; }
    /// <summary>
    /// Properties this entity declares: its own, then those of its mixins in the order they are
    /// included. Inherited ones are in <see cref="AllProperties"/>.
    /// </summary>
    public List<PropertyDef> Properties { get; } = new();
    public List<NavDef> Navigations { get; } = new();
    /// <summary>
    /// Mixins the entity includes; its class implements their interfaces.
    /// </summary>
    public List<MixinDef> Mixins { get; } = new();
    public ScriptObject Hints { get; set; } = new();

    // ---- inheritance (extends:) ----------------------------------------------------------------
    // Properties and Navigations hold only what this entity declares; the rest it inherits from
    // Base. Each target stores a hierarchy its own default way: EF Core one table (TPH), XPO a
    // table per class, LiteDB one collection of the root.

    /// <summary>
    /// <c>abstract: true</c> – the class is abstract; only derived entities are stored.
    /// </summary>
    public bool IsAbstract { get; set; }
    /// <summary>
    /// The entity this one <c>extends:</c>; null for an entity without a base.
    /// </summary>
    public EntityDef? Base { get; set; }
    /// <summary>
    /// Entities that extend this one directly.
    /// </summary>
    public List<EntityDef> Derived { get; } = new();

    public bool IsDerived => Base != null;
    public bool HasDerived => Derived.Count > 0;
    public bool IsInHierarchy => IsDerived || HasDerived;
    /// <summary>
    /// The top of the hierarchy: it has the key, the table (EF Core) or the collection (LiteDB).
    /// </summary>
    public EntityDef Root => Base?.Root ?? this;
    /// <summary>
    /// Base, its base and so on, nearest first.
    /// </summary>
    public IEnumerable<EntityDef> Ancestors
    {
        get { for (var e = Base; e != null; e = e.Base) yield return e; }
    }
    /// <summary>
    /// All entities below this one, depth first.
    /// </summary>
    public IEnumerable<EntityDef> Descendants => Derived.SelectMany(d => d.Descendants.Prepend(d));
    /// <summary>
    /// Inherited properties first (from the root down), then this entity's own.
    /// </summary>
    public IEnumerable<PropertyDef> AllProperties => Ancestors.Reverse().SelectMany(a => a.Properties).Concat(Properties);

    /// <summary>
    /// Entity is owned (composition) by another entity – e.g. embedded document in LiteDB.
    /// </summary>
    public bool IsOwned => OwnedBy != null;
    public RelationDef? OwnedBy { get; set; }
    public EntityDef? Owner => OwnedBy?.Principal;

    /// <summary>
    /// Navigations that hold a foreign key (dependent side of 1:N and 1:1).
    /// </summary>
    public IEnumerable<NavDef> References => Navigations.Where(n => n.HasForeignKey);
    public IEnumerable<NavDef> Collections => Navigations.Where(n => n.IsCollection);
    public IEnumerable<PropertyDef> IndexedProperties => Properties.Where(p => p.Unique || p.Index);

    public override string ToString() => Name;
}

public sealed class PropertyDef
{
    public string Name { get; set; } = "";
    public int Line { get; set; }
    /// <summary>
    /// Canonical model type: string, int, long, decimal, double, bool, datetime, date, guid, bytes or an enum name.
    /// </summary>
    public string Type { get; set; } = "";
    public bool IsEnum { get; set; }
    /// <summary>
    /// Max length for strings; null = unlimited.
    /// </summary>
    public int? Length { get; set; }
    public int? Precision { get; set; }
    public int? Scale { get; set; }
    public bool Nullable { get; set; }
    public bool Unique { get; set; }
    public bool Index { get; set; }
    public ScriptObject Hints { get; set; } = new();
    /// <summary>
    /// The mixin this property comes from; null for a property the entity declares itself.
    /// </summary>
    public MixinDef? Mixin { get; set; }

    public bool IsString => Type == "string";
    public bool IsDecimal => Type == "decimal";

    /// <summary>
    /// C# type without nullability marker.
    /// </summary>
    public string ClrType => Type switch
    {
        "string" => "string",
        "int" => "int",
        "long" => "long",
        "decimal" => "decimal",
        "double" => "double",
        "bool" => "bool",
        "datetime" or "date" => "DateTime",
        "guid" => "Guid",
        "bytes" => "byte[]",
        _ => Type, // enum
    };

    public bool IsReferenceType => Type is "string" or "bytes";

    /// <summary>
    /// A copy of this mixin property for an entity that includes the mixin.
    /// </summary>
    public PropertyDef CopyFrom(MixinDef mixin)
    {
        var copy = (PropertyDef)MemberwiseClone();
        copy.Mixin = mixin;
        return copy;
    }
}

public enum RelationKind { OneToOne, OneToMany, ManyToMany }

/// <summary>
/// Normalized relation. Principal is always on the left; Dependent holds the foreign key (1:1, 1:N).
/// For M:N "principal" is just the left side.
/// </summary>
public sealed class RelationDef
{
    public RelationKind Kind { get; set; }
    public EntityDef Principal { get; set; } = null!;
    public string? PrincipalNav { get; set; }
    public EntityDef Dependent { get; set; } = null!;
    public string? DependentNav { get; set; }
    /// <summary>
    /// Multiplicity at principal end: "1", "0..1" or "*".
    /// </summary>
    public string PrincipalMultiplicity { get; set; } = "1";
    /// <summary>
    /// Multiplicity at dependent end: "1", "0..1" or "*".
    /// </summary>
    public string DependentMultiplicity { get; set; } = "*";
    public bool Owned { get; set; }
    /// <summary>
    /// Dependent must have a principal (FK not null).
    /// </summary>
    public bool Required => PrincipalMultiplicity == "1";
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    public int Line { get; set; }
    public ScriptObject Hints { get; set; } = new();

    public bool IsOneToOne => Kind == RelationKind.OneToOne;
    public bool IsOneToMany => Kind == RelationKind.OneToMany;
    public bool IsManyToMany => Kind == RelationKind.ManyToMany;
}

/// <summary>
/// One end of a relation as seen from the entity that owns this navigation property.
/// </summary>
public sealed class NavDef
{
    public string Name { get; set; } = "";
    public EntityDef Target { get; set; } = null!;
    public RelationDef Relation { get; set; } = null!;
    /// <summary>
    /// This navigation is on the principal (left) side of the relation.
    /// </summary>
    public bool IsPrincipalSide { get; set; }
    public bool IsDependentSide => !IsPrincipalSide;
    /// <summary>
    /// Navigation name on the other side, null for unidirectional relations.
    /// </summary>
    public string? Inverse { get; set; }
    public bool IsCollection { get; set; }
    public bool IsReference => !IsCollection;

    /// <summary>
    /// True for the dependent side of 1:1 and 1:N – the side that stores the foreign key.
    /// </summary>
    public bool HasForeignKey => IsDependentSide && !Relation.IsManyToMany;
    public string? FkName => HasForeignKey ? Name + "Id" : null;
    /// <summary>
    /// Reference must not be null (dependent side of a required relation).
    /// </summary>
    public bool Required => HasForeignKey && Relation.Required;
    /// <summary>
    /// The collection/reference contains owned (composed) entities.
    /// </summary>
    public bool IsOwning => IsPrincipalSide && Relation.Owned;
    /// <summary>
    /// Back-reference from an owned entity to its owner.
    /// </summary>
    public bool IsOwnerReference => IsDependentSide && Relation.Owned;

    public bool IsOneToOne => Relation.IsOneToOne;
    public bool IsOneToMany => Relation.IsOneToMany;
    public bool IsManyToMany => Relation.IsManyToMany;
}
