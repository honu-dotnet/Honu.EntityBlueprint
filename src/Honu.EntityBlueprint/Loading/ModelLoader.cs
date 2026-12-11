using Scriban.Runtime;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Honu.EntityBlueprint;

/// <summary>
/// Reads a <c>*.blueprint.yaml</c> file into a resolved <see cref="ModelDef"/>.
/// </summary>
/// <remarks>
/// Loading runs in three passes:
/// <list type="number">
/// <item>read the sections: model settings, enums, mixins, entities with their properties;</item>
/// <item>resolve property types, included mixins and relations, which may refer to anything declared in the file;</item>
/// <item>run <see cref="ModelValidator"/> on the result.</item>
/// </list>
/// Problems are collected in <see cref="Diagnostics"/> instead of being thrown, so a single run
/// reports all of them. This file holds the sections; properties and relations have their own files.
/// </remarks>
public sealed partial class ModelLoader
{
    readonly List<ModelDiagnostic> _diagnostics = [];
    /// <summary>
    /// The <c>includes:</c> of each entity, resolved once all mixins are read.
    /// </summary>
    readonly Dictionary<EntityDef, YamlNode> _includes = [];
    /// <summary>
    /// The <c>extends:</c> of each entity, resolved once all entities are read.
    /// </summary>
    readonly Dictionary<EntityDef, YamlNode> _extends = [];

    public IReadOnlyList<ModelDiagnostic> Diagnostics => _diagnostics;
    public IEnumerable<ModelDiagnostic> Errors => _diagnostics.Where(d => d.IsError);

    /// <param name="knownTargets">Names of the targets the generator has. When given, a target option
    /// or hint naming any other target is reported as a warning (most likely a typo).</param>
    /// <returns>The model, or null when there are errors (see <see cref="Diagnostics"/>).</returns>
    public ModelDef? Load(string path, IReadOnlyCollection<string>? knownTargets = null)
    {
        var root = ReadYaml(path);
        if (root == null)
        {
            return null;
        }

        var model = new ModelDef { SourceFile = Path.GetFileName(path) };
        var relationEntries = LoadSections(model, root);
        ResolvePropertyTypes(model);
        ResolveIncludes(model);
        ResolveBases(model);
        foreach (var entry in relationEntries)
        {
            LoadRelation(model, entry);
        }

        _diagnostics.AddRange(ModelValidator.Validate(model, knownTargets));
        return Errors.Any() ? null : model;
    }

    YamlMappingNode? ReadYaml(string path)
    {
        var stream = new YamlStream();
        try
        {
            using var reader = new StreamReader(path);
            stream.Load(reader);
        }
        catch (YamlException ex)
        {
            Error((int)ex.Start.Line, "YAML syntax: " + ex.Message);
            return null;
        }

        if (stream.Documents.FirstOrDefault()?.RootNode is YamlMappingNode root)
        {
            return root;
        }

        Error(1, "model file must be a YAML mapping");
        return null;
    }

    /// <returns>The entries of the relations: section. They are loaded last, when every entity is known.</returns>
    List<YamlNode> LoadSections(ModelDef model, YamlMappingNode root)
    {
        var relationEntries = new List<YamlNode>();
        foreach (var (keyNode, value) in root.Children)
        {
            switch (keyNode.Key())
            {
                case "model":
                    model.Name = Scalar(value);
                    model.Line = keyNode.Line();
                    break;
                case "namespace":
                    model.Namespace = Scalar(value);
                    model.NamespaceLine = keyNode.Line();
                    break;
                case "idType":
                    model.IdType = Scalar(value);
                    if (model.IdType is not ("int" or "long" or "guid"))
                    {
                        Error(value, $"idType must be int, long or guid, not '{model.IdType}'");
                    }

                    break;
                case "targets":
                    LoadTargetOptions(model, value);
                    break;
                case "enums":
                    LoadEnums(model, value);
                    break;
                case "mixins":
                    LoadMixins(model, value);
                    break;
                case "entities":
                    LoadEntities(model, value);
                    break;
                case "relations":
                    if (value is YamlSequenceNode list)
                    {
                        relationEntries.AddRange(list.Children);
                    }
                    else
                    {
                        Error(value, "relations must be a list");
                    }

                    break;
                default:
                    Error(keyNode, $"unknown top-level key '{keyNode.Key()}'");
                    break;
            }
        }

        if (model.Name == "")
        {
            Error(1, "missing 'model: <Name>'");
        }

        if (model.Namespace == "")
        {
            model.Namespace = model.Name;
        }

        return relationEntries;
    }

    /// <summary>
    /// <c>targets: { ef: { context: ShopDbContext } }</c> – options that override a target's defaults.
    /// </summary>
    void LoadTargetOptions(ModelDef model, YamlNode node)
    {
        if (node is not YamlMappingNode targets) { Error(node, "targets must be a mapping"); return; }

        model.Targets = targets.ToScriptObject();
        foreach (var (name, _) in targets.Children)
        {
            model.TargetUses.Add(new TargetUse(name.Key(), "targets", name.Line()));
        }
    }

    /// <summary>
    /// <c>enums: { OrderStatus: [New, Paid, Shipped] }</c>
    /// </summary>
    void LoadEnums(ModelDef model, YamlNode node)
    {
        if (node is not YamlMappingNode enums) { Error(node, "enums must be a mapping"); return; }

        foreach (var (nameNode, valuesNode) in enums.Children)
        {
            var en = new EnumDef { Name = Identifier(nameNode), Line = nameNode.Line() };
            model.Enums.Add(en);

            if (valuesNode is YamlSequenceNode values)
            {
                en.Values.AddRange(values.Select(Identifier));
            }
            else
            {
                Error(valuesNode, $"enum {en.Name}: values must be a list, e.g. [A, B, C]");
            }
        }
    }

    /// <summary>
    /// <code>
    /// mixins:
    ///   Auditable:
    ///     CreatedAt:  datetime
    ///     ModifiedAt: datetime?
    /// </code>
    /// The body of a mixin is a properties mapping, in the same notation as an entity's.
    /// </summary>
    void LoadMixins(ModelDef model, YamlNode node)
    {
        if (node is not YamlMappingNode mixins) { Error(node, "mixins must be a mapping"); return; }

        foreach (var (nameNode, body) in mixins.Children)
        {
            var mixin = new MixinDef { Name = Identifier(nameNode), Line = nameNode.Line() };
            model.Mixins.Add(mixin);
            if (body is YamlScalarNode { Value: null or "" })
            {
                continue; // reported by the validator
            }

            LoadProperties(model, mixin.Name, $"mixin {mixin.Name}", mixin.Properties, body);
        }
    }

    void LoadEntities(ModelDef model, YamlNode node)
    {
        if (node is not YamlMappingNode entities) { Error(node, "entities must be a mapping"); return; }

        foreach (var (nameNode, body) in entities.Children)
        {
            var entity = new EntityDef { Name = Identifier(nameNode), Line = nameNode.Line() };
            model.Entities.Add(entity);
            LoadEntityBody(model, entity, body);
            if (entity.Plural == "")
            {
                entity.Plural = Naming.Pluralize(entity.Name);
            }
        }
    }

    /// <summary>
    /// <code>
    /// Product:
    ///   plural: Products              # optional
    ///   includes: [Auditable]         # optional, mixins
    ///   extends: Item                 # optional, base entity
    ///   abstract: true                # optional
    ///   properties: { ... }
    ///   ef: { table: CatalogProducts } # hints for one target
    /// </code>
    /// </summary>
    void LoadEntityBody(ModelDef model, EntityDef entity, YamlNode body)
    {
        if (body is YamlScalarNode { Value: null or "" })
        {
            return; // an entity with nothing under it
        }

        if (body is not YamlMappingNode map) { Error(body, $"entity {entity.Name} must be a mapping"); return; }

        foreach (var (keyNode, value) in map.Children)
        {
            var key = keyNode.Key();
            if (key == "properties")
            {
                LoadProperties(model, entity.Name, $"{entity.Name}.properties", entity.Properties, value);
            }
            else if (key == "plural")
            {
                entity.Plural = Scalar(value);
            }
            else if (key == "includes")
            {
                _includes[entity] = value;
            }
            else if (key == "extends")
            {
                _extends[entity] = value;
            }
            else if (key == "abstract")
            {
                var flag = Scalar(value);
                if (flag is "true" or "false")
                {
                    entity.IsAbstract = flag == "true";
                }
                else
                {
                    Error(value, $"entity {entity.Name}: abstract must be true or false, not '{flag}'");
                }
            }
            else if (value is YamlMappingNode)
            {
                AddHint(model, entity.Hints, keyNode, value, $"entity {entity.Name}");
            }
            else
            {
                Error(keyNode, $"entity {entity.Name}: unknown key '{key}' (expected properties, plural, includes, extends, abstract or a target hint mapping like 'ef: {{...}}')");
            }
        }
    }

    /// <summary>
    /// <c>extends: Payment</c>. A base that would close a cycle is reported and not set, so the
    /// rest of the model can rely on every hierarchy having a root.
    /// </summary>
    void ResolveBases(ModelDef model)
    {
        foreach (var (entity, node) in _extends)
        {
            var name = Scalar(node);
            if (name == "")
            {
                continue;
            }

            var baseEntity = model.FindEntity(name);
            if (baseEntity == null)
            {
                Error(node, $"entity {entity.Name}: extends unknown entity '{name}'");
            }
            else if (baseEntity == entity || baseEntity.Ancestors.Contains(entity))
            {
                Error(node, $"entity {entity.Name}: extends {name}, which {(baseEntity == entity ? "is the entity itself" : $"already extends {entity.Name}")} – inheritance cycle");
            }
            else
            {
                entity.Base = baseEntity;
                baseEntity.Derived.Add(entity);
            }
        }
    }

    /// <summary>
    /// <c>includes: [Auditable, SoftDelete]</c> or <c>includes: Auditable</c>: appends copies of the
    /// mixins' properties to the entity, after its own. Types are already resolved, so the copies
    /// carry them.
    /// </summary>
    void ResolveIncludes(ModelDef model)
    {
        foreach (var (entity, node) in _includes)
        {
            List<YamlNode>? names = node switch
            {
                YamlScalarNode { Value: null or "" } => [],
                YamlScalarNode one => [one],
                YamlSequenceNode many => many.Children.ToList(),
                _ => null,
            };
            if (names == null)
            {
                Error(node, $"entity {entity.Name}: includes must be a mixin name or a list, e.g. [Auditable]");
                continue;
            }

            foreach (var nameNode in names)
            {
                var name = Scalar(nameNode);
                if (name == "")
                {
                    continue;
                }

                var mixin = model.Mixins.FirstOrDefault(m => m.Name == name);
                if (mixin == null)
                {
                    var known = model.Mixins.Count == 0
                        ? "the model declares no mixins"
                        : "known: " + string.Join(", ", model.Mixins.Select(m => m.Name));
                    Error(nameNode, $"entity {entity.Name}: unknown mixin '{name}' ({known})");
                }
                else if (entity.Mixins.Contains(mixin))
                {
                    Error(nameNode, $"entity {entity.Name}: mixin {name} is included twice");
                }
                else
                {
                    entity.Mixins.Add(mixin);
                    entity.Properties.AddRange(mixin.Properties.Select(p => p.CopyFrom(mixin)));
                }
            }
        }
    }

    /// <summary>
    /// A property type is a built-in type or an enum. Enums may be declared anywhere in the file, so
    /// types are resolved once all sections are read.
    /// </summary>
    void ResolvePropertyTypes(ModelDef model)
    {
        var owners = model.Mixins.Select(m => (m.Name, m.Properties))
            .Concat(model.Entities.Select(e => (e.Name, e.Properties)));

        foreach (var (owner, properties) in owners)
        {
            foreach (var prop in properties.Where(p => p.Type != "")) // "" = spec not parsed, already reported
        {
            var where = $"{owner}.{prop.Name}";
            if (model.Enums.Any(e => e.Name == prop.Type))
                {
                    prop.IsEnum = true;
                }
                else if (model.FindEntity(prop.Type) != null)
                {
                    Error(prop.Line, $"{where}: '{prop.Type}' is an entity – reference it with a relation, e.g. '{where} *--1 {prop.Type}'");
                }
                else if (!BuiltInTypes.Contains(prop.Type))
                {
                    Error(prop.Line, $"{where}: unknown type '{prop.Type}' (built-in: {string.Join(", ", BuiltInTypes.All)}, or an enum)");
                }
            }
        }
    }

    // ---- shared helpers ------------------------------------------------------------------------

    /// <summary>
    /// Stores the hint for templates and remembers where it is, so the validator can flag unknown targets.
    /// </summary>
    static void AddHint(ModelDef model, ScriptObject hints, YamlNode targetNode, YamlNode value, string where)
    {
        hints[targetNode.Key()] = value.ToScriptObject();
        model.TargetUses.Add(new TargetUse(targetNode.Key(), where, targetNode.Line()));
    }

    string Scalar(YamlNode node)
    {
        if (node is YamlScalarNode scalar)
        {
            return scalar.Value ?? "";
        }

        Error(node, "expected a single value");
        return "";
    }

    string Identifier(YamlNode node) => Identifier(Scalar(node), node);

    string Identifier(string name, YamlNode node)
    {
        if (!Naming.IsIdentifier(name))
        {
            Error(node, $"'{name}' is not a valid identifier");
        }

        return name;
    }

    static string[] SplitWords(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    void Error(YamlNode node, string message) => Error(node.Line(), message);
    void Error(int line, string message) => _diagnostics.Add(new ModelDiagnostic(line, Severity.Error, message));
}
