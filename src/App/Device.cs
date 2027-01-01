using SK80.Core;

namespace SK80.App;

/// <summary>Uma conversa por vez com o teclado, sempre fora da thread da interface.</summary>
static class Device
{
    static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Etapas que o teclado não confirmou desde o último envio pedido.</summary>
    public static int Unconfirmed { get; set; }

    public static async Task<T> Run<T>(Func<Keyboard, T> work)
    {
        await Gate.WaitAsync();
        try
        {
            return await Task.Run(() =>
            {
                using var k = Keyboard.Open();
                var result = work(k);
                Unconfirmed += k.Unconfirmed;
                return result;
            });
        }
        finally { Gate.Release(); }
    }

    public static Task Run(Action<Keyboard> work) => Run(k => { work(k); return true; });
}
