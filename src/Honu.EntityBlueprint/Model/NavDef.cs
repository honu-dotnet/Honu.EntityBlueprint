namespace Honu.EntityBlueprint;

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
