namespace Honu.EntityBlueprint;

/// <summary>
/// A place in the model that names a target, e.g. the <c>ef:</c> in <c>ef: { table: Products }</c>.
/// </summary>
/// <param name="Where">Readable location for messages, e.g. "entity Product".</param>
public sealed record TargetUse(string Target, string Where, int Line);
