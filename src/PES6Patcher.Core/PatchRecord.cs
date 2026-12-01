using PES6Patcher.Core.Config;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace PES6Patcher.Core;

/// <summary>
/// The settings of the last apply, saved next to the exe (<see cref="GameInstall.PatchRecordFile"/>) as a flat ini file
/// (one "Name=value" per line, the names of <see cref="InstallSettings"/>), with the SHA-256 of the exe they produced, so
/// the window can show what a patched exe has. A record whose hash no longer matches the exe (replaced, restored, patched by
/// another tool) is ignored; a missing or unreadable setting takes its default.
/// </summary>
public static class PatchRecord
{
	private const string HashKey = "ExeSha256";

	private static readonly ParameterInfo[] Parameters = typeof(InstallSettings).GetConstructors().Single().GetParameters();

	public static void Save(GameInstall game, InstallSettings settings, byte[] exe)
	{
		var text = new StringBuilder();
		text.AppendLine("; PES6 Patcher: the options this exe was patched with").AppendLine($"{HashKey}={Sha256(exe)}");
		foreach (var p in Parameters)
		{
			object? value = typeof(InstallSettings).GetProperty(p.Name!)!.GetValue(settings);
			text.AppendLine($"{p.Name}={(value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value)}");
		}
		File.WriteAllText(game.PatchRecordFile, text.ToString(), TextFiles.Ascii);
	}

	/// <summary>The settings that produced the current exe, or null when unknown.</summary>
	public static InstallSettings? Load(GameInstall game)
	{
		try
		{
			if (!File.Exists(game.PatchRecordFile) || !File.Exists(game.Exe)) return null;
			var values = ReadValues(game.PatchRecordFile);
			if (!values.TryGetValue(HashKey, out var hash) || !hash.Equals(Sha256(File.ReadAllBytes(game.Exe)), StringComparison.OrdinalIgnoreCase))
				return null;
			var arguments = new object?[Parameters.Length];
			for (int i = 0; i < Parameters.Length; i++)
			{
				var p = Parameters[i];
				if (values.TryGetValue(p.Name!, out var text) && Parse(text, p.ParameterType) is (true, var value)) arguments[i] = value;
				else if (p.HasDefaultValue) arguments[i] = p.DefaultValue;
				else return null;   // the first parameters (resolution, speed...) have no default: without them the record is of no use
			}
			return (InstallSettings)Activator.CreateInstance(typeof(InstallSettings), arguments)!;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>The settings that belong to the user's own machine or files (screen, game speed, physics mod, intro) and the test keys (the "...Debug" ones): not shared.</summary>
	private static readonly HashSet<string> Personal = new(StringComparer.OrdinalIgnoreCase)
	{
		nameof(InstallSettings.Width), nameof(InstallSettings.Height), nameof(InstallSettings.BorderlessWindow), nameof(InstallSettings.Display),
		nameof(InstallSettings.Speed), nameof(InstallSettings.PhysicsMod), nameof(InstallSettings.SkipIntro),
	};

	private static bool IsPersonal(string name) => Personal.Contains(name) || name.EndsWith("Debug", StringComparison.Ordinal);

	/// <summary>Saves the gameplay settings to a file to share (the same "Name=value" lines, without the exe hash and the personal settings).</summary>
	public static void Export(string path, InstallSettings settings)
	{
		var text = new StringBuilder();
		text.AppendLine("; PES6 Patcher: shared gameplay settings (load them with Import settings)");
		foreach (var p in Parameters.Where(p => !IsPersonal(p.Name!)))
		{
			object? value = typeof(InstallSettings).GetProperty(p.Name!)!.GetValue(settings);
			text.AppendLine($"{p.Name}={(value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value)}");
		}
		File.WriteAllText(path, text.ToString(), TextFiles.Ascii);
	}

	/// <summary>
	/// <paramref name="current"/> with the gameplay settings of a shared file: the personal settings stay as they are, an option the file
	/// does not give (a file from an older version) or gives a bad value for takes its default. <c>Read</c> counts the options read,
	/// <c>Skipped</c> the lines with a bad value. A file with no known option is not a settings file: <see cref="InvalidDataException"/>.
	/// </summary>
	public static (InstallSettings Settings, int Read, int Skipped) Import(string path, InstallSettings current)
	{
		var values = ReadValues(path);
		var arguments = new object?[Parameters.Length];
		int read = 0, skipped = 0;
		for (int i = 0; i < Parameters.Length; i++)
		{
			var p = Parameters[i];
			if (IsPersonal(p.Name!)) arguments[i] = typeof(InstallSettings).GetProperty(p.Name!)!.GetValue(current);
			else
			{
				bool given = values.TryGetValue(p.Name!, out var text);
				if (given && Parse(text!, p.ParameterType) is (true, var value)) { arguments[i] = value; read++; }
				else
				{
					if (given) skipped++;
					arguments[i] = p.DefaultValue;
				}
			}
		}
		if (read == 0) throw new InvalidDataException(path);
		return ((InstallSettings)Activator.CreateInstance(typeof(InstallSettings), arguments)!, read, skipped);
	}

	private static Dictionary<string, string> ReadValues(string path)
	{
		var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (string line in File.ReadAllLines(path, TextFiles.Ascii))
		{
			int equals = line.IndexOf('=');
			if (line.TrimStart().StartsWith(';') || equals <= 0) continue;
			values[line[..equals].Trim()] = line[(equals + 1)..].Trim();
		}
		return values;
	}

	public static void Delete(GameInstall game)
	{
		if (File.Exists(game.PatchRecordFile)) File.Delete(game.PatchRecordFile);
	}

	private static (bool Ok, object? Value) Parse(string text, Type type)
	{
		var inner = Nullable.GetUnderlyingType(type);
		if (inner != null) return text.Length == 0 ? (true, null) : Parse(text, inner);
		if (type == typeof(bool)) return (bool.TryParse(text, out var b), b);
		if (type == typeof(int)) return (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i), i);
		if (type == typeof(double)) return (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d), d);
		return (false, null);
	}

	private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
