using Scriban.Runtime;

namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// The <c>target</c> object of templates: name, namespace and options.
/// </summary>
static class TargetObject
{
    /// <summary>
    /// Options are the target's defaults, overridden by the model's <c>targets: { &lt;name&gt;: {...} }</c>.
    /// </summary>
    public static ScriptObject Create(ModelDef model, string targetName, TargetSpec spec)
    {
        var options = new ScriptObject();
        options.Import(spec.Defaults);
        if (model.Targets[targetName] is ScriptObject fromModel)
        {
            options.Import(fromModel);
        }

        return new ScriptObject
        {
            ["name"] = targetName,
            ["namespace"] = options["namespace"] as string ?? model.Namespace,
            ["options"] = options,
        };
    }
}
