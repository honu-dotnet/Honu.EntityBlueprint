using Scriban;
using Scriban.Runtime;

namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// Renders one target – a folder with <c>target.yaml</c> (see <see cref="TargetSpec"/>) and Scriban
/// templates – for a model.
/// </summary>
/// <remarks>
/// Templates see <c>model</c>, <c>target</c> (name, namespace, options), <c>focus</c>, the current
/// <c>entity</c> or <c>enum</c>, and the function <c>camel</c>. An output that renders to whitespace
/// only is skipped.
/// </remarks>
public sealed class Renderer(ModelDef model, string targetDir, string? focus)
{
    public string TargetName { get; } = TargetFolders.NameOf(targetDir);

    public List<RenderedFile> Render()
    {
        var spec = TargetSpec.Load(Path.Combine(targetDir, "target.yaml"));
        var target = TargetObject.Create(model, TargetName, spec);

        var results = new List<RenderedFile>();
        foreach (var output in spec.Outputs)
        {
            var content = ParseFile(output.Template);
            var path = ParseText(output.Path, output.Template + " (path)");

            foreach (var globals in GlobalsFor(output, target))
            {
                var text = content.Render(NewContext(globals));
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                results.Add(new RenderedFile(path.Render(NewContext(globals)).Trim(), text));
            }
        }
        return results;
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
            TemplateLoader = new FolderTemplateLoader(targetDir),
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
        {
            throw new InvalidOperationException($"template {name}:\n  " + string.Join("\n  ", template.Messages));
        }

        return template;
    }
}
