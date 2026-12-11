using System.Text.RegularExpressions;
using Scriban.Runtime;
using YamlDotNet.RepresentationModel;

namespace Honu.EntityBlueprint;

public sealed partial class ModelLoader
{
    // Entity[.navigation] multiplicity--multiplicity Entity[.navigation] [flags]
    //   Customer.Orders 1--* Order.Customer owned
    static readonly Regex RelationSyntax = new(
        @"^(?<leftEntity>\w+)(\.(?<leftNav>\w+))?\s+(?<leftMult>1|0\.\.1|\*)--(?<rightMult>1|0\.\.1|\*)\s+" +
        @"(?<rightEntity>\w+)(\.(?<rightNav>\w+))?(?<flags>(\s+\w+)*)\s*$");

    /// <summary>
    /// One side of a relation as written. The multiplicity is the number next to the entity: how many
    /// of it the other side has.
    /// </summary>
    readonly record struct RelationEnd(EntityDef Entity, string? Navigation, string Multiplicity);

    /// <summary>
    /// A relation entry: a plain line, or a mapping with <c>rel:</c>, <c>name:</c>, <c>owned:</c>
    /// and target hints.
    /// </summary>
    sealed class RelationEntry
    {
        public string Text = "";
        public string? Name;
        public bool Owned;
        public ScriptObject Hints = new();
    }

    void LoadRelation(ModelDef model, YamlNode node)
    {
        var entry = ReadRelationEntry(model, node);
        if (entry == null)
        {
            return;
        }

        var text = entry.Text;
        var match = RelationSyntax.Match(text.Trim());
        if (!match.Success)
        {
            Error(node, $"cannot parse relation '{text}' (expected e.g. 'Customer.Orders 1--* Order.Customer [owned]')");
            return;
        }

        foreach (var flag in SplitWords(match.Groups["flags"].Value))
        {
            if (flag == "owned")
            {
                entry.Owned = true;
            }
            else
            {
                Error(node, $"relation '{text}': unknown flag '{flag}' (allowed: owned)");
            }
        }

        var left = ReadEnd(model, match, "left", text, node);
        var right = ReadEnd(model, match, "right", text, node);
        if (left == null || right == null)
        {
            return;
        }

        var relation = Build(entry, left.Value, right.Value, node);
        model.Relations.Add(relation);
        AddNavigations(relation, node);
    }

    RelationEntry? ReadRelationEntry(ModelDef model, YamlNode node)
    {
        if (node is YamlScalarNode line)
        {
            return new RelationEntry { Text = line.Value ?? "" };
        }

        if (node is not YamlMappingNode map)
        {
            Error(node, "relation must be a string or a mapping with 'rel:'");
            return null;
        }

        var entry = new RelationEntry();
        var hintNodes = new List<(YamlNode Target, YamlNode Value)>();
        foreach (var (keyNode, value) in map.Children)
        {
            switch (keyNode.Key())
            {
                case "rel": entry.Text = Scalar(value); break;
                case "name": entry.Name = Scalar(value); break;
                case "owned": entry.Owned = Scalar(value) == "true"; break;
                default:
                    if (value is YamlMappingNode)
                    {
                        hintNodes.Add((keyNode, value));
                    }
                    else
                    {
                        Error(keyNode, $"relation: unknown key '{keyNode.Key()}' (expected rel, name, owned or a target hint mapping)");
                    }

                    break;
            }
        }

        // Hints are added once rel: is known, so that messages can name the relation.
        foreach (var (target, value) in hintNodes)
        {
            AddHint(model, entry.Hints, target, value, $"relation '{entry.Text}'");
        }

        return entry;
    }

    RelationEnd? ReadEnd(ModelDef model, Match match, string side, string text, YamlNode node)
    {
        var name = match.Groups[side + "Entity"].Value;
        var entity = model.FindEntity(name);
        if (entity == null)
        {
            Error(node, $"relation '{text}': unknown entity '{name}'");
            return null;
        }

        var navigation = match.Groups[side + "Nav"];
        return new RelationEnd(entity, navigation.Success ? navigation.Value : null, match.Groups[side + "Mult"].Value);
    }

    /// <summary>
    /// Builds the normalized relation: the principal is always on the left and, except for M:N,
    /// the dependent holds the foreign key.
    /// </summary>
    RelationDef Build(RelationEntry entry, RelationEnd left, RelationEnd right, YamlNode node)
    {
        var text = entry.Text;
        var isManyToMany = left.Multiplicity == "*" && right.Multiplicity == "*";

        // "OrderItem.Product *--1 Product" is written from the dependent side: turn it around.
        if (!isManyToMany && left.Multiplicity == "*")
        {
            if (entry.Owned)
            {
                Error(node, $"relation '{text}': 'owned' means the left side owns the right side; write the owner on the left");
            }

            (left, right) = (right, left);
        }
        var (principal, dependent) = (left, right);

        var relation = new RelationDef
        {
            Kind = isManyToMany ? RelationKind.ManyToMany
                : dependent.Multiplicity == "*" ? RelationKind.OneToMany
                : RelationKind.OneToOne,
            Principal = principal.Entity,
            PrincipalNav = principal.Navigation,
            PrincipalMultiplicity = principal.Multiplicity,
            Dependent = dependent.Entity,
            DependentNav = dependent.Navigation,
            DependentMultiplicity = dependent.Multiplicity,
            Owned = entry.Owned,
            Hints = entry.Hints,
            Source = text,
            Line = node.Line(),
        };
        relation.Name = entry.Name ?? DefaultAssociationName(relation);

        if (isManyToMany)
        {
            if (principal.Navigation == null || dependent.Navigation == null)
            {
                Error(node, $"relation '{text}': M:N needs navigation names on both sides");
            }

            if (entry.Owned)
            {
                Error(node, $"relation '{text}': M:N cannot be 'owned'");
            }
        }
        else
        {
            if (dependent.Navigation == null)
            {
                Error(node, $"relation '{text}': the dependent side ({dependent.Entity.Name}) needs a navigation name – it holds the foreign key");
            }

            if (entry.Owned)
            {
                SetOwner(relation, node);
            }
        }
        return relation;
    }

    void SetOwner(RelationDef relation, YamlNode node)
    {
        var text = relation.Source;
        var owned = relation.Dependent;
        if (relation.PrincipalMultiplicity != "1")
        {
            Error(node, $"relation '{text}': owned entity must have exactly one owner (use 1--…)");
        }

        if (owned.OwnedBy != null)
        {
            Error(node, $"relation '{text}': {owned.Name} is already owned by {owned.OwnedBy.Principal.Name}");
        }

        owned.OwnedBy = relation;
    }

    /// <summary>
    /// XPO-style association name, e.g. "Customer-Orders". Unique, because a navigation name is
    /// unique within its entity.
    /// </summary>
    static string DefaultAssociationName(RelationDef relation) => relation.PrincipalNav != null
        ? $"{relation.Principal.Name}-{relation.PrincipalNav}"
        : $"{relation.Dependent.Name}-{relation.DependentNav}";

    void AddNavigations(RelationDef relation, YamlNode node)
    {
        if (relation.PrincipalNav != null)
        {
            AddNavigation(relation.Principal, new NavDef
            {
                Name = relation.PrincipalNav,
                Target = relation.Dependent,
                Inverse = relation.DependentNav,
                Relation = relation,
                IsPrincipalSide = true,
                IsCollection = !relation.IsOneToOne, // the principal of 1:N and M:N sees many
            }, node);
        }

        if (relation.DependentNav != null)
        {
            AddNavigation(relation.Dependent, new NavDef
            {
                Name = relation.DependentNav,
                Target = relation.Principal,
                Inverse = relation.PrincipalNav,
                Relation = relation,
                IsPrincipalSide = false,
                IsCollection = relation.IsManyToMany, // a dependent of 1:N sees one principal
            }, node);
        }
    }

    void AddNavigation(EntityDef entity, NavDef navigation, YamlNode node)
    {
        Identifier(navigation.Name, node); // collisions with other members are checked by ModelValidator
        entity.Navigations.Add(navigation);
    }
}
