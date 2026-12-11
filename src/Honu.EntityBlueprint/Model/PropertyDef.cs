using Scriban.Runtime;

namespace Honu.EntityBlueprint;

public sealed class PropertyDef
{
    public string Name { get; set; } = "";
    public int Line { get; set; }
    /// <summary>
    /// Canonical model type: string, int, long, decimal, double, bool, datetime, date, guid, bytes or an enum name.
    /// </summary>
    public string Type { get; set; } = "";
    public bool IsEnum { get; set; }
    /// <summary>
    /// Max length for strings; null = unlimited.
    /// </summary>
    public int? Length { get; set; }
    public int? Precision { get; set; }
    public int? Scale { get; set; }
    public bool Nullable { get; set; }
    public bool Unique { get; set; }
    public bool Index { get; set; }
    public ScriptObject Hints { get; set; } = new();
    /// <summary>
    /// The mixin this property comes from; null for a property the entity declares itself.
    /// </summary>
    public MixinDef? Mixin { get; set; }

    public bool IsString => Type == "string";
    public bool IsDecimal => Type == "decimal";

    /// <summary>
    /// C# type without nullability marker.
    /// </summary>
    public string ClrType => Type switch
    {
        "string" => "string",
        "int" => "int",
        "long" => "long",
        "decimal" => "decimal",
        "double" => "double",
        "bool" => "bool",
        "datetime" or "date" => "DateTime",
        "guid" => "Guid",
        "bytes" => "byte[]",
        _ => Type, // enum
    };

    public bool IsReferenceType => Type is "string" or "bytes";

    /// <summary>
    /// A copy of this mixin property for an entity that includes the mixin.
    /// </summary>
    public PropertyDef CopyFrom(MixinDef mixin)
    {
        var copy = (PropertyDef)MemberwiseClone();
        copy.Mixin = mixin;
        return copy;
    }
}
