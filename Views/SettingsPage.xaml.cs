using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Ajustes. De momento: la URL base del hub (persistida en Preferences via HubConfig).
/// HubClient la lee en cada peticion, asi que al guardar surte efecto sin reiniciar.
/// Pendiente (siguiente pasada de Ajustes): hora/ubicacion, calibracion de frecuencia,
/// reiniciar hub (/api/hub/time, /api/hub/freqcal, /api/reboot).
/// </summary>
public partial class SettingsPage : ContentPage
{
    readonly HubClient _hub;

    public SettingsPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
        UrlEntry.Text = HubConfig.BaseUrl;
    }

    void OnSave(object? sender, EventArgs e)
    {
        var v = (UrlEntry.Text ?? "").Trim();
        if (v.Length == 0) { Result.Text = "URL vacía."; return; }
        if (!v.StartsWith("http", StringComparison.OrdinalIgnoreCase)) v = "http://" + v;
        HubConfig.BaseUrl = v;
        UrlEntry.Text = v;
        Result.Text = "Guardado. Se usa en la próxima petición.";
    }

    async void OnTest(object? sender, EventArgs e)
    {
        OnSave(sender, e);               // persiste lo escrito antes de probar
        Result.Text = "Probando…";
        try
        {
            var heap = await _hub.HeapAsync();
            Result.Text = "Conexión OK · " + heap;
        }
        catch (Exception ex)
        {
            Result.Text = "Error: " + ex.Message;
        }
    }
}
