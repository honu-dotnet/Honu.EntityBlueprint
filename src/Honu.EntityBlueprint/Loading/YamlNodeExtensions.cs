using Scriban.Runtime;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Honu.EntityBlueprint;

static class YamlNodeExtensions
{
    /// <summary>
    /// 1-based line where the node starts.
    /// </summary>
    public static int Line(this YamlNode node) => (int)node.Start.Line;

    /// <summary>
    /// Text of a mapping key. Keys in a model file are always plain scalars.
    /// </summary>
    public static string Key(this YamlNode node) => (node as YamlScalarNode)?.Value ?? "";

    /// <summary>
    /// Converts a mapping to a Scriban object, so templates can read it like any other model value
    /// (target options and hints such as <c>ef: { table: Products }</c>).
    /// </summary>
    public static ScriptObject ToScriptObject(this YamlNode node)
    {
        var result = new ScriptObject();
        if (node is YamlMappingNode map)
        {
            foreach (var (key, value) in map.Children)
            {
                result[key.Key()] = ToScriptValue(value);
            }
        }

        return result;
    }

    // Unquoted true/false and integers become bool and long; everything else stays a string.
    static object? ToScriptValue(YamlNode node) => node switch
    {
        YamlMappingNode => node.ToScriptObject(),
        YamlSequenceNode list => new ScriptArray(list.Children.Select(ToScriptValue)),
        YamlScalarNode { Style: ScalarStyle.Plain } s when bool.TryParse(s.Value, out var flag) => flag,
        YamlScalarNode { Style: ScalarStyle.Plain } s when long.TryParse(s.Value, out var number) => number,
        YamlScalarNode s => s.Value,
        _ => null,
    };
}
