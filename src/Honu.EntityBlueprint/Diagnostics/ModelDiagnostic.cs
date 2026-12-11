namespace Honu.EntityBlueprint;

/// <summary>
/// A problem found in a model file. Errors stop generation; warnings are only reported.
/// </summary>
/// <param name="Line">1-based line in the model file.</param>
public sealed record ModelDiagnostic(int Line, Severity Severity, string Message)
{
    public bool IsError => Severity == Severity.Error;
}
