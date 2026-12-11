using System.Text.RegularExpressions;

namespace Honu.EntityBlueprint;

/// <summary>
/// Rules for the names that end up in generated code.
/// </summary>
public static class Naming
{
    static readonly Regex IdentifierPattern = new(@"^[A-Za-z_][A-Za-z0-9_]*$");

    // Reserved C# keywords. Contextual keywords (var, record, value, …) are valid identifiers.
    static readonly HashSet<string> CSharpKeywords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class",
        "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event",
        "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if",
        "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null",
        "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly",
        "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct",
        "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while",
    ];

    /// <summary>
    /// A letter or underscore followed by letters, digits or underscores (ASCII only).
    /// </summary>
    public static bool IsIdentifier(string name) => IdentifierPattern.IsMatch(name);

    public static bool IsCSharpKeyword(string name) => CSharpKeywords.Contains(name);

    /// <summary>
    /// English plural for collection and table names: Category → Categories, Address → Addresses,
    /// Order → Orders. Irregular plurals are set in the model with <c>plural:</c>.
    /// </summary>
    public static string Pluralize(string name)
    {
        if (name.Length > 1 && name.EndsWith('y') && !IsVowel(name[^2]))
        {
            return name[..^1] + "ies";
        }

        string[] sibilantEndings = ["s", "x", "z", "ch", "sh"];
        
        if (sibilantEndings.Any(name.EndsWith))
        { 
            return name + "es";
        }

        return name + "s";
    }

    static bool IsVowel(char c) => "aeiou".Contains(char.ToLowerInvariant(c));
}
