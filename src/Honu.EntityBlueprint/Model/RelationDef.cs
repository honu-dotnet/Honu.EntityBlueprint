using Scriban.Runtime;

namespace Honu.EntityBlueprint;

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
