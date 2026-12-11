using System.Text.RegularExpressions;
using YamlDotNet.RepresentationModel;

namespace Honu.EntityBlueprint;

public sealed partial class ModelLoader
{
    // type, optional (arguments), optional ?, flags:   string(100)? unique index
    static readonly Regex PropertySyntax = new(
        @"^(?<type>[A-Za-z_]\w*)\s*(\(\s*(?<args>[^)]*)\))?\s*(?<nullable>\?)?(?<flags>(\s+\w+)*)\s*$");

    /// <summary>
    /// <c>properties: { Name: string(100) index, Email: string(200)? unique }</c> of an entity, or
    /// the body of a mixin.
    /// </summary>
    /// <param name="owner">Name of the entity or mixin, for messages.</param>
    /// <param name="what">What the mapping is called in messages, e.g. "Order.properties".</param>
    void LoadProperties(ModelDef model, string owner, string what, List<PropertyDef> into, YamlNode node)
    {
        if (node is not YamlMappingNode properties) { Error(node, $"{what} must be a mapping"); return; }

        foreach (var (nameNode, value) in properties.Children)
        {
            var prop = new PropertyDef { Name = Identifier(nameNode), Line = nameNode.Line() };
            var spec = value switch
            {
                YamlScalarNode shortForm => shortForm.Value ?? "",
                YamlMappingNode longForm => ReadLongForm(model, owner, prop, longForm),
                _ => null,
            };
            if (spec == null)
            {
                Error(value, $"{owner}.{prop.Name}: expected 'type(args)? flags' or a mapping");
                continue;
            }

            ParseSpec(owner, prop, spec, value);
            into.Add(prop);
        }
    }

    /// <summary>
    /// The long form, for a property that needs target hints:
    /// <code>
    /// Price:
    ///   type: decimal(18,2)
    ///   unique: true
    ///   ef: { column: ListPrice }
    /// </code>
    /// </summary>
    /// <returns>The same property in short form, e.g. <c>decimal(18,2) unique</c>.</returns>
    string ReadLongForm(ModelDef model, string owner, PropertyDef prop, YamlMappingNode map)
    {
        var type = "";
        var flags = new List<string>();
        foreach (var (keyNode, value) in map.Children)
        {
            var key = keyNode.Key();
            if (key == "type")
            {
                type = Scalar(value);
            }
            else if (key is "unique" or "index")
            {
                if (Scalar(value) == "true")
                {
                    flags.Add(key);
                }
            }
            else if (value is YamlMappingNode)
            {
                AddHint(model, prop.Hints, keyNode, value, $"{owner}.{prop.Name}");
            }
            else
            {
                Error(keyNode, $"{owner}.{prop.Name}: unknown key '{key}'");
            }
        }
        return string.Join(" ", [type, .. flags]);
    }

    void ParseSpec(string owner, PropertyDef prop, string spec, YamlNode node)
    {
        var where = $"{owner}.{prop.Name}";
        var match = PropertySyntax.Match(spec.Trim());
        if (!match.Success)
        {
            Error(node, $"{where}: cannot parse '{spec}' (expected e.g. 'string(100)? unique')");
            return;
        }

        prop.Type = match.Groups["type"].Value;
        prop.Nullable = match.Groups["nullable"].Success;

        var args = match.Groups["args"].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        ParseTypeArguments(where, prop, args, node);

        foreach (var flag in SplitWords(match.Groups["flags"].Value))
        {
            switch (flag)
            {
                case "unique": prop.Unique = true; break;
                case "index": prop.Index = true; break;
                default: Error(node, $"{where}: unknown flag '{flag}' (allowed: unique, index)"); break;
            }
        }
    }

    /// <summary>
    /// Only two types take arguments: <c>string(100)</c> or <c>string(max)</c>, and <c>decimal(18,2)</c>.
    /// </summary>
    void ParseTypeArguments(string where, PropertyDef prop, string[] args, YamlNode node)
    {
        switch (prop.Type, args)
        {
            case (_, []):
            case ("string", ["max"]):
                break;

            case ("string", [var lengthText]):
                if (int.TryParse(lengthText, out var length) && length > 0)
                {
                    prop.Length = length;
                }
                else
                {
                    Error(node, $"{where}: string length must be a positive number or 'max'");
                }

                break;

            case ("decimal", [var precisionText, var scaleText]):
                if (int.TryParse(precisionText, out var precision) && int.TryParse(scaleText, out var scale))
                {
                    (prop.Precision, prop.Scale) = (precision, scale);
                }
                else
                {
                    Error(node, $"{where}: decimal expects (precision, scale)");
                }

                break;

            default:
                Error(node, $"{where}: type '{prop.Type}' does not take arguments ({string.Join(",", args)})");
                break;
        }
    }
}
