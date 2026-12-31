using System.Collections;
using System.Text.Json;

namespace Diagramma.PowerShell.Settings;

/// <summary>What <c>-Config</c> means: Mermaid's configuration as a hashtable, or the JSON file that has it.</summary>
internal static class ConfigArgument {
    private const long MaxLength = 4 * 1024 * 1024;

    /// <summary>The configuration as JSON.</summary>
    internal static string Read(object argument, Func<string, string> resolve) {
        switch (Records.Unwrap(argument)) {
            case IDictionary table:
                using (var written = new MemoryStream()) {
                    using (var json = new Utf8JsonWriter(written))
                        Write(json, table);
                    return Encoding.UTF8.GetString(written.GetBuffer(), 0, (int)written.Length);
                }
            case FileInfo file:
                return Text(file.FullName);
            case string path:
                return Text(resolve(path));
            case var other:
                throw new SettingException("InvalidConfig", $"-Config takes a hashtable or the path of a JSON file, not {other.GetType()}.", other);
        }
    }

    private static string Text(string path) {
        try {
            return new FileInfo(path).Length <= MaxLength ? File.ReadAllText(path) : throw new SettingException("InvalidConfig", $"-Config: '{Names.Clean(path)}' is too large for a configuration.", path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException) {
            throw new SettingException("ConfigNotRead", $"-Config: {Names.Clean(exception.Message)}", path, exception);
        }
    }

    private static void Write(Utf8JsonWriter json, object? value) {
        switch (value is null ? null : Records.Unwrap(value)) {
            case null:
                json.WriteNullValue();
                break;
            case IDictionary table:
                json.WriteStartObject();
                foreach (DictionaryEntry entry in table) {
                    json.WritePropertyName(entry.Key.ToString() ?? "");
                    Write(json, entry.Value);
                }
                json.WriteEndObject();
                break;
            case bool flag:
                json.WriteBooleanValue(flag);
                break;
            case string or char or Enum:
                json.WriteStringValue(value!.ToString());
                break;
            case IEnumerable list:
                json.WriteStartArray();
                foreach (object? item in list)
                    Write(json, item);
                json.WriteEndArray();
                break;
            case var other when LanguagePrimitives.TryConvertTo(other, System.Globalization.CultureInfo.InvariantCulture, out decimal number):
                json.WriteNumberValue(number);
                break;
            case var other:
                throw new SettingException("InvalidConfig", $"-Config: a {Names.Clean(other!.GetType().ToString())} is no setting of Mermaid.", other);
        }
    }
}
