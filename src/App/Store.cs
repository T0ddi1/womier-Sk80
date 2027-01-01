using System.Text.Json;
using SK80.Core;

namespace SK80.App;

public sealed class Macro
{
    public string Name { get; set; } = "";
    public List<MacroEvent> Events { get; set; } = [];
}

/// <summary>O que o usuário montou no aplicativo. O teclado não devolve essas tabelas, então guardamos aqui.</summary>
public sealed class Config
{
    public Lighting Lighting { get; set; } = new(Effect.Fixo, new(255, 255, 255), false, 5, 3, 0);
    public Dictionary<byte, Rgb> Colors { get; set; } = KeyLayout.Keys.ToDictionary(k => k.Index, _ => new Rgb(255, 176, 58));
    public int ColorBrightness { get; set; } = 5;
    public Dictionary<byte, KeyAction> Normal { get; set; } = [];
    public Dictionary<byte, KeyAction> Fn { get; set; } = [];
    public List<Macro> Macros { get; set; } = [];
    public bool MacrosWritten { get; set; }
    /// <summary>Há teclas ou macros mudadas que o teclado ainda não recebeu.</summary>
    public bool KeysPending { get; set; }
    /// <summary>Idioma da interface. Nulo segue o Windows.</summary>
    public string? Language { get; set; }
    public KeyboardSettings Settings { get; set; } = new(false, false, false, false, false, 2, 2);
}

static class Store
{
    public static string Dir { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SK80 Studio");
    static string FilePath => Path.Combine(Dir, "config.json");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    static Config? _current;
    public static Config Current => _current ??= Load();

    static Config Load()
    {
        if (!File.Exists(FilePath)) return new();
        try { return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new(); }
        catch (JsonException)
        {
            File.Copy(FilePath, FilePath + ".com-erro", true); // não perde o arquivo que não abriu
            return new();
        }
    }

    public static void Save()
    {
        Directory.CreateDirectory(Dir);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Options));
        File.Move(tmp, FilePath, true);
    }

    /// <summary>Macros e teclas vão juntas porque as teclas apontam para a posição da macro na lista.</summary>
    public static async Task WriteKeysAndMacros()
    {
        Save();
        var macros = Current.Macros.Select(m => (IReadOnlyList<MacroEvent>)m.Events.ToList()).ToList();
        var normal = new Dictionary<byte, KeyAction>(Current.Normal);
        var fn = new Dictionary<byte, KeyAction>(Current.Fn);
        bool writeMacros = macros.Count > 0 || Current.MacrosWritten;
        await Device.Run(k =>
        {
            if (writeMacros) k.SetMacros(macros);
            k.SetKeyMap(normal, fn);
        });
        Current.MacrosWritten = macros.Count > 0;
        Current.KeysPending = false;
        Save();
    }

    /// <summary>Guarda uma mudança de tecla ou macro e marca que falta gravar.</summary>
    public static void SaveKeys() { Current.KeysPending = true; Save(); }

    public static void DeleteMacro(int index)
    {
        Current.Macros.RemoveAt(index);
        foreach (var map in new[] { Current.Normal, Current.Fn })
            foreach (var (key, a) in map.ToList())
            {
                if (a.A != 6) continue;
                if (a.B == index) map.Remove(key);
                else if (a.B > index) map[key] = a with { B = (byte)(a.B - 1) };
            }
    }
}
