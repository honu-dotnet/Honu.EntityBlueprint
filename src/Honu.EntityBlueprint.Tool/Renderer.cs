using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;
using YamlDotNet.RepresentationModel;

namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// Renders one target – a folder with <c>target.yaml</c> and Scriban templates – for a model.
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
/// Templates see <c>model</c>, <c>target</c> (name, namespace, options), <c>focus</c>, the current
/// <c>entity</c> or <c>enum</c>, and the function <c>camel</c>. An output that renders to whitespace
/// only is skipped.
/// </remarks>
public sealed class Renderer(ModelDef model, string targetDir, string? focus)
{
    public string TargetName { get; } = TargetFolders.NameOf(targetDir);

    public record Output(string RelativePath, string Content);

    public List<Output> Render()
    {
        var spec = TargetSpec.Load(Path.Combine(targetDir, "target.yaml"));
        var target = TargetObject(spec);

        var results = new List<Output>();
        foreach (var output in spec.Outputs)
        {
            var content = ParseFile(output.Template);
            var path = ParseText(output.Path, output.Template + " (path)");

            foreach (var globals in GlobalsFor(output, target))
            {
                var text = content.Render(NewContext(globals));
                if (string.IsNullOrWhiteSpace(text)) continue;
                results.Add(new Output(path.Render(NewContext(globals)).Trim(), text));
            }
        }
        return results;
    }

    /// <summary>
    /// The <c>target</c> object of templates. Options are the target's defaults, overridden by the
    /// model's <c>targets: { &lt;name&gt;: {...} }</c>.
    /// </summary>
    ScriptObject TargetObject(TargetSpec spec)
    {
        var options = new ScriptObject();
        options.Import(spec.Defaults);
        if (model.Targets[TargetName] is ScriptObject fromModel) options.Import(fromModel);

        return new ScriptObject
        {
            ["name"] = TargetName,
            ["namespace"] = options["namespace"] as string ?? model.Namespace,
            ["options"] = options,
        };
    }

    /// <summary>
    /// One set of template globals per file the output produces.
    /// </summary>
    IEnumerable<ScriptObject> GlobalsFor(TargetSpec.OutputSpec output, ScriptObject target)
    {
        ScriptObject Globals(EntityDef? entity = null, EnumDef? en = null)
        {
            var globals = new ScriptObject
            {
                ["model"] = model,
                ["target"] = target,
                ["focus"] = focus,
                ["entity"] = entity,
                ["enum"] = en,
            };
            globals.Import("camel", new Func<string, string>(Camel));
            return globals;
        }

        return output.Foreach switch
        {
            null or "" or "model" => [Globals()],
            "entity" => model.Entities.Select(e => Globals(entity: e)),
            "enum" => model.Enums.Select(e => Globals(en: e)),
            var other => throw new InvalidOperationException($"{TargetName}/target.yaml: unknown foreach '{other}'"),
        };
    }

    static string Camel(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];

    TemplateContext NewContext(ScriptObject globals)
    {
        var context = new TemplateContext
        {
            StrictVariables = true,
            // entity.hints.ef.table is null when there is no such hint, instead of an error.
            EnableRelaxedMemberAccess = true,
            EnableRelaxedTargetAccess = true,
            TemplateLoader = new FolderLoader(targetDir),
            LoopLimit = 0,
        };
        context.PushGlobal(globals);
        return context;
    }

    Template ParseFile(string file)
    {
        var path = Path.Combine(targetDir, file);
        return ParseText(File.ReadAllText(path), path);
    }

    static Template ParseText(string text, string name)
    {
        var template = Template.Parse(text, name);
        if (template.HasErrors)
            throw new InvalidOperationException($"template {name}:\n  " + string.Join("\n  ", template.Messages));
        return template;
    }

    /// <summary>
    /// The contents of <c>target.yaml</c>.
    /// </summary>
    sealed record TargetSpec(List<TargetSpec.OutputSpec> Outputs, ScriptObject Defaults)
    {
        public sealed record OutputSpec(string Template, string? Foreach, string Path);

        public static TargetSpec Load(string file)
        {
            if (!File.Exists(file)) throw new InvalidOperationException($"missing {file}");
            var yaml = new YamlStream();
            using (var reader = new StreamReader(file)) yaml.Load(reader);
            var root = (YamlMappingNode)yaml.Documents[0].RootNode;

            var defaults = new ScriptObject();
            if (root.Children.TryGetValue("defaults", out var node) && node is YamlMappingNode map)
                foreach (var (key, value) in map.Children)
                    defaults[((YamlScalarNode)key).Value!] = ((YamlScalarNode)value).Value;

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

    /// <summary>
    /// Lets templates use <c>{{ include "_helpers.sbn" }}</c> relative to the target folder.
    /// </summary>
    sealed class FolderLoader(string dir) : ITemplateLoader
    {
        public string GetPath(TemplateContext context, SourceSpan callerSpan, string templateName) =>
            Path.Combine(dir, templateName);

        public string Load(TemplateContext context, SourceSpan callerSpan, string templatePath) =>
            File.ReadAllText(templatePath);

        public ValueTask<string?> LoadAsync(TemplateContext context, SourceSpan callerSpan, string templatePath) =>
            new(File.ReadAllText(templatePath));
    }
}
