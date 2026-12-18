using System.Text.Json;
using System.Text.Json.Serialization;

namespace CalcClassic.Engine;

public sealed record CalcPreferences(CalcMode Mode, bool DigitGrouping);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(CalcPreferences))]
internal partial class CalcPreferencesContext : JsonSerializerContext;

public static class PreferencesStore {
	private static string GetSettingsPath() {
		string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		return Path.Combine(baseDir, "CalcClassic", "settings.json");
	}

	public static CalcPreferences Load() {
		try {
			string path = GetSettingsPath();
			if (!File.Exists(path))
				return new CalcPreferences(CalcMode.Standard, false);
			return Parse(File.ReadAllText(path));
		}
		catch {
			return new CalcPreferences(CalcMode.Standard, false);
		}
	}

	public static CalcPreferences Parse(string json) {
		using JsonDocument document = JsonDocument.Parse(json);
		JsonElement root = document.RootElement;
		// Read independently so a malformed choice cannot discard the other setting.
		CalcMode mode = root.TryGetProperty("mode", out JsonElement layout) &&
			layout.ValueKind == JsonValueKind.Number && layout.TryGetInt32(out int value) &&
			Enum.IsDefined((CalcMode)value) ? (CalcMode)value : CalcMode.Standard;
		bool grouping = root.TryGetProperty("digitGrouping", out JsonElement group) && group.ValueKind == JsonValueKind.True;
		return new CalcPreferences(mode, grouping);
	}

	public static string Serialize(CalcPreferences prefs) =>
		JsonSerializer.Serialize(prefs, CalcPreferencesContext.Default.CalcPreferences);

	public static void Save(CalcPreferences prefs) {
		try {
			string path = GetSettingsPath();
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			string json = Serialize(prefs);
			File.WriteAllText(path, json);
		}
		catch {
			// An unavailable store still permits changes for the session.
		}
	}
}
