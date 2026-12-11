using Scriban.Runtime;

namespace Honu.EntityBlueprint;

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
        get
        {
            for (var e = Base; e != null; e = e.Base)
            {
                yield return e;
            }
        }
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
