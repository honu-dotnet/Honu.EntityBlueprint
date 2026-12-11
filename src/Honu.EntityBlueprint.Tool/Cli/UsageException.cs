namespace Honu.EntityBlueprint.Tool;

/// <summary>
/// The command line is wrong: an unknown option, or an option without its value.
/// </summary>
sealed class UsageException(string message) : Exception(message);
