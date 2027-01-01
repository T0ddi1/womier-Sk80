using SK80.Core;

namespace SK80.App;

/// <summary>Situação da conexão, conferida a cada 2 segundos pela janela.</summary>
static class Link
{
    public static bool Known { get; private set; }
    public static bool Present { get; private set; }
    public static bool Rival { get; private set; }
    public static event Action? Changed;

    /// <summary>Por que não dá para enviar agora; nulo quando dá.</summary>
    public static string? Blocked => !Known ? "Procurando o teclado" : !Present ? "Conecte o SK80 pelo cabo para enviar" : Rival ? "Feche o programa da Womier para enviar" : null;

    public static async Task Check()
    {
        var (present, rival) = await Task.Run(() => (HidTransport.IsPresent(), Core.Keyboard.OriginalDriverRunning()));
        if (Known && present == Present && rival == Rival) return;
        (Known, Present, Rival) = (true, present, rival);
        Changed?.Invoke();
    }
}
