using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;

namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// Lets templates use <c>{{ include "_helpers.sbn" }}</c> relative to the target folder.
/// </summary>
sealed class FolderTemplateLoader(string dir) : ITemplateLoader
{
    public string GetPath(TemplateContext context, SourceSpan callerSpan, string templateName) =>
        Path.Combine(dir, templateName);

    public string Load(TemplateContext context, SourceSpan callerSpan, string templatePath) =>
        File.ReadAllText(templatePath);

    public ValueTask<string?> LoadAsync(TemplateContext context, SourceSpan callerSpan, string templatePath) =>
        new(File.ReadAllText(templatePath));
}
