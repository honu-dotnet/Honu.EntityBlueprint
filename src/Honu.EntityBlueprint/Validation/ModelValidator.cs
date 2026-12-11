namespace Honu.EntityBlueprint;

/// <summary>
/// Semantic checks on a resolved <see cref="ModelDef"/>: everything that parses, but would generate
/// code that does not compile or a database schema that does not work.
/// </summary>
/// <remarks>
/// <see cref="ModelLoader"/> runs it after loading. It can also check a model built in code.
/// </remarks>
public sealed class ModelValidator
{
    readonly ModelDef _model;
    readonly List<ModelDiagnostic> _diagnostics = [];

    ModelValidator(ModelDef model) => _model = model;

    /// <param name="knownTargets">Names of the targets the generator has; when given, target options
    /// and hints naming any other target are reported as warnings.</param>
    public static List<ModelDiagnostic> Validate(ModelDef model, IReadOnlyCollection<string>? knownTargets = null)
    {
        var validator = new ModelValidator(model);
        validator.CheckModelName();
        validator.CheckTypeNames();
        validator.CheckEnums();
        validator.CheckMixins();
        validator.CheckEntities();
        validator.CheckRelations();
        if (knownTargets != null)
        {
            validator.CheckTargetNames(knownTargets);
        }

        return validator._diagnostics;
    }

    void CheckModelName()
    {
        if (_model.Name != "")
        {
            if (!Naming.IsIdentifier(_model.Name))
            {
                Error(_model.Line, $"model name '{_model.Name}' is not a valid identifier");
            }
            else
            {
                CheckNotKeyword(_model.Line, "model name", _model.Name);
            }
        }

        var namespaceParts = _model.Namespace.Split('.');
        if (_model.Namespace != "" && !namespaceParts.All(p => Naming.IsIdentifier(p) && !Naming.IsCSharpKeyword(p)))
        {
            Error(_model.NamespaceLine, $"namespace '{_model.Namespace}' is not a valid C# namespace");
        }
    }

    /// <summary>
    /// Enums, entities and the interfaces of mixins become types in one namespace, and files in one
    /// folder, so their names must differ – also in case, as Windows file names are case-insensitive.
    /// A mixin itself becomes no type, but sharing a name with one would only confuse.
    /// </summary>
    void CheckTypeNames()
    {
        var types = _model.Enums.Select(e => (e.Name, e.Line, Kind: "enum"))
            .Concat(_model.Mixins.Select(m => (m.Name, m.Line, Kind: "mixin")))
            .Concat(_model.Mixins.Select(m => (Name: m.InterfaceName, m.Line, Kind: $"the interface of mixin {m.Name}")))
            .Concat(_model.Entities.Select(e => (e.Name, e.Line, Kind: "entity")));

        foreach (var (first, duplicates) in Duplicates(types, t => t.Name, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var dup in duplicates)
        {
            Error(dup.Line, dup.Name == first.Name
                ? $"duplicate type name '{dup.Name}' ({dup.Kind}; already used by {first.Kind} at line {first.Line})"
                : $"{dup.Kind} '{dup.Name}' differs from {first.Kind} '{first.Name}' (line {first.Line}) only in case – generated file names would collide");
        }
        }
    }

    void CheckEnums()
    {
        foreach (var en in _model.Enums)
        {
            CheckNotKeyword(en.Line, "enum", en.Name);
            if (BuiltInTypes.Contains(en.Name))
            {
                Error(en.Line, $"enum '{en.Name}' has the name of a built-in type");
            }

            if (en.Values.Count == 0)
            {
                Warning(en.Line, $"enum {en.Name} has no values");
            }

            foreach (var (first, _) in Duplicates(en.Values, v => v))
            {
                Error(en.Line, $"enum {en.Name}: duplicate value '{first}'");
            }

            foreach (var value in en.Values)
            {
                CheckNotKeyword(en.Line, $"enum {en.Name}: value", value);
            }
        }
    }

    /// <summary>
    /// Problems of a mixin's own properties are reported once, here, and not again for each entity
    /// that includes the mixin.
    /// </summary>
    void CheckMixins()
    {
        foreach (var mixin in _model.Mixins)
        {
            CheckNotKeyword(mixin.Line, "mixin", mixin.Name);
            if (BuiltInTypes.Contains(mixin.Name))
            {
                Error(mixin.Line, $"mixin '{mixin.Name}' has the name of a built-in type");
            }

            if (mixin.Properties.Count == 0)
            {
                Warning(mixin.Line, $"mixin {mixin.Name} has no properties");
            }

            if (!_model.Entities.Any(e => e.Mixins.Contains(mixin)))
            {
                Warning(mixin.Line, $"mixin {mixin.Name} is not included by any entity");
            }

            foreach (var prop in mixin.Properties)
            {
                if (prop.Name == "Id")
                {
                    Error(prop.Line, $"{mixin.Name}.Id: the key 'Id' is generated automatically (see idType)");
                }
                else
                {
                    CheckNotKeyword(prop.Line, $"mixin {mixin.Name}: property", prop.Name);
                }

                CheckProperty(mixin.Name, prop);
            }
        }
    }

    void CheckEntities()
    {
        // The plural names the DbSet, the LiteDB collection and similar – one per entity.
        foreach (var (first, duplicates) in Duplicates(_model.Entities, e => e.Plural, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var dup in duplicates)
            {
                Error(dup.Line, $"entity {dup.Name}: plural '{dup.Plural}' is already used by {first.Name} (set 'plural:')");
            }
        }

        foreach (var entity in _model.Entities)
        {
            CheckNotKeyword(entity.Line, "entity", entity.Name);
            if (!Naming.IsIdentifier(entity.Plural))
            {
                Error(entity.Line, $"entity {entity.Name}: plural '{entity.Plural}' is not a valid identifier");
            }
            else
            {
                CheckNotKeyword(entity.Line, $"entity {entity.Name}: plural", entity.Plural);
            }

            CheckMembers(entity);
            foreach (var prop in entity.Properties.Where(p => p.Mixin == null))
            {
                CheckProperty(entity.Name, prop);
            }

            CheckInheritance(entity);
        }
    }

    void CheckInheritance(EntityDef entity)
    {
        // An owned entity is stored inside its owner (embedded in LiteDB, cascade-deleted in EF
        // Core); a hierarchy needs a table or collection of its own.
        if (entity.IsInHierarchy && entity.IsOwned)
        {
            Error(entity.Line, $"entity {entity.Name}: an owned entity cannot take part in inheritance ({(entity.IsDerived ? $"it extends {entity.Base!.Name}" : $"{entity.Derived[0].Name} extends it")})");
        }

        if (entity.IsAbstract && !entity.HasDerived)
        {
            Warning(entity.Line, $"entity {entity.Name} is abstract but no entity extends it – it can never be stored");
        }
    }

    /// <summary>
    /// A member of the generated entity class, with the line of the model that declares it.
    /// </summary>
    /// <param name="Checked">The name was already checked elsewhere (a mixin's or base entity's member).</param>
    /// <param name="Inherited">Declared by a base entity.</param>
    readonly record struct Member(string Name, int Line, string Kind, bool Checked = false, bool Inherited = false);

    const string GeneratedKey = "the generated key";

    /// <summary>
    /// The generated key, inherited members (from the root down), then the entity's own.
    /// </summary>
    static IEnumerable<Member> MembersOf(EntityDef entity)
    {
        yield return new Member("Id", entity.Root.Line, GeneratedKey, Checked: true, Inherited: entity.IsDerived);
        foreach (var ancestor in entity.Ancestors.Reverse())
        {
            foreach (var member in DeclaredMembers(ancestor))
            {
                yield return member with { Kind = $"{member.Kind} inherited from {ancestor.Name}", Checked = true, Inherited = true };
            }
        }

        foreach (var member in DeclaredMembers(entity))
        {
            yield return member;
        }
    }

    static IEnumerable<Member> DeclaredMembers(EntityDef entity)
    {
        foreach (var prop in entity.Properties)
        {
            yield return prop.Mixin == null
                ? new Member(prop.Name, prop.Line, "property")
                : new Member(prop.Name, prop.Line, $"property of mixin {prop.Mixin.Name}", Checked: true);
        }
        foreach (var nav in entity.Navigations)
        {
            yield return new Member(nav.Name, nav.Relation.Line, "navigation");
            if (nav.FkName != null)
            {
                yield return new Member(nav.FkName, nav.Relation.Line, $"foreign key of {nav.Name}");
            }
        }
    }

    void CheckMembers(EntityDef entity)
    {
        var members = MembersOf(entity).ToList();

        foreach (var (first, duplicates) in Duplicates(members, m => m.Name))
        {
            foreach (var dup in duplicates)
        {
            if (first.Kind == GeneratedKey && dup.Checked)
                {
                    continue; // a mixin's Id, reported with the mixin
                }

                if (first.Inherited && dup.Inherited)
                {
                    continue;          // reported with the base entity
                }

                // Report at the entity's own line rather than in a mixin or base entity.
                var (here, other) = dup.Checked && !first.Checked ? (first, dup) : (dup, first);
            Error(here.Line, first.Kind == GeneratedKey
                ? $"{entity.Name}.Id: the key 'Id' is generated automatically (see idType)"
                : $"{entity.Name}.{here.Name}: {here.Kind} collides with {other.Kind} (line {other.Line})");
        }
        }

        foreach (var member in members.Where(m => m.Kind != GeneratedKey && !m.Inherited))
        {
            if (!member.Checked)
            {
                CheckNotKeyword(member.Line, $"{entity.Name}: {member.Kind}", member.Name);
            }

            if (member.Name == entity.Name) // C# error CS0542
            {
                Error(member.Line, $"{entity.Name}.{member.Name}: a member cannot have the name of its class");
            }
        }
    }

    /// <param name="owner">The entity or mixin that declares the property.</param>
    void CheckProperty(string owner, PropertyDef prop)
    {
        var where = $"{owner}.{prop.Name}";

        // The range SQL Server, PostgreSQL and .NET's decimal all support.
        if (prop.IsDecimal && prop.Precision is { } precision)
        {
            if (precision is < 1 or > 38)
            {
                Error(prop.Line, $"{where}: decimal precision must be 1–38, not {precision}");
            }
            else if (prop.Scale < 0 || prop.Scale > precision)
            {
                Error(prop.Line, $"{where}: decimal scale must be 0–{precision}, not {prop.Scale}");
            }
        }

        if (prop.Unique || prop.Index)
        {
            var flag = prop.Unique ? "unique" : "index";
            if (prop.Type == "bytes")
            {
                Warning(prop.Line, $"{where}: '{flag}' on bytes – most databases cannot index binary columns");
            }
            else if (prop.IsString && prop.Length == null)
            {
                Warning(prop.Line, $"{where}: '{flag}' on a string without length – SQL Server cannot index nvarchar(max); give it a length, e.g. string(200)");
            }
        }
    }

    void CheckRelations()
    {
        // The name becomes the XPO association name; two relations cannot share one.
        foreach (var (first, duplicates) in Duplicates(_model.Relations, r => r.Name))
        {
            foreach (var dup in duplicates)
            {
                Error(dup.Line, $"relation '{dup.Source}': name '{dup.Name}' is already used by '{first.Source}' (line {first.Line})");
            }
        }

        foreach (var rel in _model.Relations)
        {
            // An owned entity lives inside its owner (in LiteDB it is embedded in the owner's
            // document). It may reference other entities, but nothing else may point at it.
            if (rel.IsManyToMany && (rel.Principal.IsOwned || rel.Dependent.IsOwned))
            {
                Error(rel.Line, $"relation '{rel.Source}': owned entities cannot take part in M:N");
            }

            if (rel.Principal.IsOwned && !rel.Owned && !rel.IsManyToMany)
            {
                Error(rel.Line, $"relation '{rel.Source}': owned entity {rel.Principal.Name} cannot be referenced from {rel.Dependent.Name}");
            }

            if (!rel.IsManyToMany && rel.Required && rel.Principal == rel.Dependent)
            {
                Warning(rel.Line, $"relation '{rel.Source}': required self-reference – the first {rel.Principal.Name} can never be saved (use 0..1)");
            }
        }

        foreach (var entity in _model.Entities.Where(IsInOwnershipCycle))
        {
            Error(entity.Line, $"ownership cycle through {entity.Name}");
        }
    }

    /// <summary>
    /// A owns B owns … owns A: no entity in the chain would have a root to be stored under.
    /// </summary>
    static bool IsInOwnershipCycle(EntityDef entity)
    {
        var seen = new HashSet<EntityDef>();
        for (var current = entity; current.Owner != null; current = current.Owner)
        {
            if (!seen.Add(current))
            {
                return true;
            }
        }

        return false;
    }

    void CheckTargetNames(IReadOnlyCollection<string> knownTargets)
    {
        var known = string.Join(", ", knownTargets.Order());
        foreach (var use in _model.TargetUses.Where(u => !knownTargets.Contains(u.Target)))
        {
            Warning(use.Line, $"{use.Where}: '{use.Target}' is not a known target ({known}) – it will be ignored");
        }
    }

    // ---- helpers -------------------------------------------------------------------------------

    /// <summary>
    /// Groups of items sharing a key: the first occurrence, and the ones after it.
    /// </summary>
    static IEnumerable<(T First, IEnumerable<T> Duplicates)> Duplicates<T>(
        IEnumerable<T> items, Func<T, string> key, IEqualityComparer<string>? comparer = null) =>
        items.GroupBy(key, comparer)
            .Where(g => g.Count() > 1)
            .Select(g => (g.First(), g.Skip(1)));

    void CheckNotKeyword(int line, string what, string name)
    {
        if (Naming.IsCSharpKeyword(name))
        {
            Error(line, $"{what} '{name}' is a C# keyword");
        }
    }

    void Error(int line, string message) => _diagnostics.Add(new ModelDiagnostic(line, Severity.Error, message));
    void Warning(int line, string message) => _diagnostics.Add(new ModelDiagnostic(line, Severity.Warning, message));
}
