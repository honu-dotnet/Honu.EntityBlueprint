using Scriban.Runtime;
using YamlDotNet.RepresentationModel;

namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// The contents of <c>target.yaml</c>.
/// </summary>
/// <remarks>
/// <code>
/// # target.yaml
/// description: ...
/// defaults: { optionName: value }        # overridable from the model's targets: section
/// outputs:
///   - template: entity.sbn
///     foreach: entity                    # entity | enum | omitted = once per model
///     path: "{{ entity.name }}.g.cs"     # rendered with Scriban as well
/// </code>
/// </remarks>
sealed record TargetSpec(List<TargetSpec.OutputSpec> Outputs, ScriptObject Defaults)
{
    public sealed record OutputSpec(string Template, string? Foreach, string Path);

    public static TargetSpec Load(string file)
    {
        if (!File.Exists(file))
        {
            throw new InvalidOperationException($"missing {file}");
        }

        var yaml = new YamlStream();
        using (var reader = new StreamReader(file))
        {
            yaml.Load(reader);
        }

        var root = (YamlMappingNode)yaml.Documents[0].RootNode;

        var defaults = new ScriptObject();
        if (root.Children.TryGetValue("defaults", out var node) && node is YamlMappingNode map)
        {
            foreach (var (key, value) in map.Children)
            {
                defaults[((YamlScalarNode)key).Value!] = ((YamlScalarNode)value).Value;
            }
        }

        var outputs = new List<OutputSpec>();
        foreach (var output in ((YamlSequenceNode)root.Children["outputs"]).Children.Cast<YamlMappingNode>())
        {
            string? Get(string key) => output.Children.TryGetValue(key, out var v) ? ((YamlScalarNode)v).Value : null;
            outputs.Add(new OutputSpec(
                Get("template") ?? throw new InvalidOperationException($"{file}: output without 'template'"),
                Get("foreach"),
                Get("path") ?? throw new InvalidOperationException($"{file}: output without 'path'")));
        }
        return new TargetSpec(outputs, defaults);
    }
}
