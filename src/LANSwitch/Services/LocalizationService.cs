using System.Globalization;
using System.Reflection;
using System.Text.Json;
using LANSwitch.Config;

namespace LANSwitch.Services;

public sealed record LanguageOption(string Code, string NativeName);

/// <summary>
/// Lightweight extensible JSON localization service.
/// Loads embedded Resources/lang/*.json packs and allows optional external *.json packs
/// placed in {AppDir}/lang or %LocalAppData%/LANSwitch/lang without recompiling.
/// </summary>
public static class LocalizationService
{
    private const string EmbeddedPrefix = "LANSwitch.Resources.lang.";
    private const string FallbackCode = "en";

    private static readonly Dictionary<string, LanguagePack> Packs = new(StringComparer.OrdinalIgnoreCase);
    private static bool _initialized;
    private static string _activeCode = FallbackCode;

    public static string ActiveLanguageCode
    {
        get
        {
            EnsureInitialized();
            return _activeCode;
        }
    }

    public static IReadOnlyList<LanguageOption> GetAvailableLanguages()
    {
        EnsureInitialized();
        return Packs.Values
            .OrderBy(p => p.NativeName, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new LanguageOption(p.Code, p.NativeName))
            .ToList();
    }

    public static void Initialize(string? configuredCode)
    {
        Packs.Clear();
        _initialized = true;

        LoadEmbeddedPacks();
        LoadExternalDirectory(Path.Combine(AppContext.BaseDirectory, "lang"));
        LoadExternalDirectory(Path.Combine(AppConfig.ConfigDirectory, "lang"));

        SetLanguage(configuredCode);
    }

    public static void SetLanguage(string? requestedCode)
    {
        EnsureInitialized();
        _activeCode = ResolveLanguageCode(requestedCode);
    }

    public static string ResolveLanguageCode(string? requestedCode)
    {
        EnsureInitialized();

        string? normalized = NormalizeInstallerOrCultureCode(requestedCode);
        if (!string.IsNullOrEmpty(normalized) && Packs.ContainsKey(normalized))
        {
            return normalized;
        }

        string osCode = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        if (Packs.ContainsKey(osCode))
        {
            return osCode;
        }

        return Packs.ContainsKey(FallbackCode) ? FallbackCode : Packs.Keys.FirstOrDefault() ?? FallbackCode;
    }

    /// <summary>
    /// Maps Inno Setup {language} names or BCP-47 tags (e.g. "spanish", "es-ES") to 2-letter pack codes.
    /// </summary>
    public static string? NormalizeInstallerOrCultureCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string v = raw.Trim().ToLowerInvariant();
        if (v is "auto" or "system") return null;
        if (v == "spanish") return "es";
        if (v == "english") return "en";

        int dash = v.IndexOf('-');
        return dash > 0 ? v[..dash] : v;
    }

    public static string T(string key)
    {
        EnsureInitialized();

        if (Packs.TryGetValue(_activeCode, out var active) && active.Strings.TryGetValue(key, out var val))
        {
            return val;
        }
        if (Packs.TryGetValue(FallbackCode, out var fallback) && fallback.Strings.TryGetValue(key, out var fbVal))
        {
            return fbVal;
        }
        return key;
    }

    public static string T(string key, params object[] args)
    {
        string template = T(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch
        {
            return template;
        }
    }

    private static void EnsureInitialized()
    {
        if (!_initialized)
        {
            Initialize(null);
        }
    }

    private static void LoadEmbeddedPacks()
    {
        var asm = Assembly.GetExecutingAssembly();
        foreach (string resName in asm.GetManifestResourceNames())
        {
            if (!resName.StartsWith(EmbeddedPrefix, StringComparison.OrdinalIgnoreCase)
                || !resName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                using Stream? stream = asm.GetManifestResourceStream(resName);
                if (stream is null) continue;
                using var reader = new StreamReader(stream);
                string json = reader.ReadToEnd();
                RegisterPack(json);
            }
            catch
            {
                // Ignore malformed embedded pack cleanly.
            }
        }
    }

    private static void LoadExternalDirectory(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.EnumerateFiles(dir, "*.json"))
            {
                try
                {
                    string json = File.ReadAllText(file);
                    RegisterPack(json);
                }
                catch
                {
                    // Skip invalid external language packs without breaking startup.
                }
            }
        }
        catch
        {
            // External language directory is optional.
        }
    }

    private static void RegisterPack(string json)
    {
        var dto = JsonSerializer.Deserialize<LanguagePackDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (dto?.Meta is null || string.IsNullOrWhiteSpace(dto.Meta.Code) || dto.Strings is null)
        {
            return;
        }

        string code = dto.Meta.Code.Trim().ToLowerInvariant();
        string nativeName = string.IsNullOrWhiteSpace(dto.Meta.NativeName) ? code : dto.Meta.NativeName.Trim();
        Packs[code] = new LanguagePack(code, nativeName, new Dictionary<string, string>(dto.Strings, StringComparer.Ordinal));
    }

    private sealed record LanguagePack(string Code, string NativeName, Dictionary<string, string> Strings);

    private sealed class LanguagePackDto
    {
        public LanguageMetaDto? Meta { get; set; }
        public Dictionary<string, string>? Strings { get; set; }
    }

    private sealed class LanguageMetaDto
    {
        public string? Code { get; set; }
        public string? NativeName { get; set; }
    }
}
