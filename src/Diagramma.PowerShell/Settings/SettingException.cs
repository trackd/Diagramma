namespace Diagramma.PowerShell.Settings;

/// <summary>A value of a parameter that cannot be used; the command cannot go on.</summary>
internal sealed class SettingException(string id, string message, object? value = null, Exception? inner = null) : Exception(message, inner) {
    internal string Id { get; } = id;
    internal object? Value { get; } = value;
}
