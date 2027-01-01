using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace SK80.App;

/// <summary>
/// Idiomas da interface. O texto em português é a chave; cada arquivo em Lang/ traz as traduções dele.
/// Para acrescentar um idioma: copie Lang/en.json, traduza e inclua uma linha em <see cref="All"/>.
/// </summary>
public static class L
{
    public static readonly (string Code, string Name)[] All =
    [
        ("pt", "Português"), ("en", "English"), ("es", "Español"), ("fr", "Français"), ("de", "Deutsch"), ("it", "Italiano"),
        ("ru", "Русский"), ("zh", "简体中文"), ("ja", "日本語"), ("ko", "한국어"),
    ];

    static Dictionary<string, string> _map = [];
    public static string Code { get; private set; } = "pt";
    public static CultureInfo Culture { get; private set; } = new("pt-BR");
    public static event Action? Changed;
    /// <summary>Textos pedidos que o idioma atual não tem. Usado na conferência em Shots.</summary>
    internal static readonly HashSet<string> Missing = [];

    /// <summary>O idioma do Windows, se existir aqui; senão, inglês.</summary>
    static string Default => All.Any(x => x.Code == CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName : "en";

    public static void Use(string? code)
    {
        Code = All.Any(x => x.Code == code) ? code! : Default;
        Culture = new(Code switch { "pt" => "pt-BR", "zh" => "zh-CN", "en" => "en-US", _ => Code });
        _map = Code == "pt" ? [] : Load(Code);
        Live.Instance.Raise();
        Changed?.Invoke();
    }

    internal static Dictionary<string, string> Load(string code)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Lang.{code}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(s)!;
    }

    /// <summary>Traduz um texto do programa.</summary>
    public static string T(string pt)
    {
        if (Code == "pt") return pt;
        if (_map.TryGetValue(pt, out var t)) return t;
        Missing.Add(pt);
        return pt;
    }

    /// <summary>Traduz um texto com lacunas {0}, {1}.</summary>
    public static string F(string pt, params object[] args) => string.Format(T(pt), args);

    /// <summary>Nome impresso numa tecla. Quase todos são iguais em qualquer idioma, então não cobra tradução.</summary>
    public static string Cap(string label) => _map.GetValueOrDefault(label, label);

    /// <summary>Liga uma propriedade a um texto, que muda sozinho com o idioma.</summary>
    public static void Bind(DependencyObject o, DependencyProperty p, string pt) => BindingOperations.SetBinding(o, p, Live.To(pt));

    internal sealed class Live : INotifyPropertyChanged, IValueConverter
    {
        public static readonly Live Instance = new();
        public int Version { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Raise() { Version++; PropertyChanged?.Invoke(this, new(nameof(Version))); }
        public static Binding To(string pt) => new(nameof(Version)) { Source = Instance, Converter = Instance, ConverterParameter = pt, Mode = BindingMode.OneWay };
        public object Convert(object value, Type target, object parameter, CultureInfo culture) => T((string)parameter);
        public object ConvertBack(object value, Type target, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}

/// <summary>No XAML: Text="{a:T 'Texto em português'}".</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension(string text) : MarkupExtension
{
    [ConstructorArgument("text")] public string Text { get; set; } = text;
    public override object ProvideValue(IServiceProvider services) => L.Live.To(Text).ProvideValue(services);
}
