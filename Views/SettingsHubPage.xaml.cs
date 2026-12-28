using Microsoft.Maui.Storage;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes › Hub: URL del hub (HubConfig) + reiniciar (/api/reboot) + OTA (.bin por WiFi).</summary>
public partial class SettingsHubPage : ContentPage
{
    readonly HubClient _hub;

    public SettingsHubPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
        UrlEntry.Text = HubConfig.BaseUrl;
    }

    // ---- Hub URL ----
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
        OnSave(sender, e);
        Result.Text = "Probando…";
        try { Result.Text = "Conexión OK · " + await _hub.HeapAsync(); }
        catch (Exception ex) { Result.Text = "Error: " + ex.Message; }
    }

    // ---- Sistema ----
    async void OnReboot(object? sender, EventArgs e)
    {
        if (!await DisplayAlert("Reiniciar hub", "¿Reiniciar el hub? Tarda unos segundos en volver.", "Reiniciar", "Cancelar"))
            return;
        try { await _hub.RebootAsync(); } catch { /* la conexión se corta al reiniciar: normal */ }
        await DisplayAlert("Hub", "Reiniciando… vuelve en unos segundos.", "OK");
    }

    // ---- OTA ----
    async void OnOtaFw(object? sender, EventArgs e) => await DoOta(false);
    async void OnOtaFs(object? sender, EventArgs e) => await DoOta(true);

    async Task DoOta(bool fs)
    {
        FileResult? file;
        try { file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = fs ? "Elige littlefs.bin" : "Elige firmware.bin" }); }
        catch (Exception ex) { await DisplayAlert("Error", "No se pudo abrir el selector: " + ex.Message, "OK"); return; }
        if (file is null) return;

        if (!file.FileName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)
            && !await DisplayAlert("¿Seguro?", $"\"{file.FileName}\" no acaba en .bin. ¿Subirlo igualmente?", "Subir", "Cancelar"))
            return;
        if (!await DisplayAlert("Actualizar hub", $"Se va a subir {(fs ? "el filesystem/web" : "el firmware")} y el hub se reiniciará. ¿Seguir?", "Actualizar", "Cancelar"))
            return;

        try
        {
            OtaStatus.Text = "Subiendo… no cierres la app.";
            using var s = await file.OpenReadAsync();
            var msg = await _hub.OtaAsync(s, fs);
            OtaStatus.Text = msg.Trim().Length > 0 ? msg.Trim() : "OTA OK. El hub se está reiniciando.";
        }
        catch (Exception ex) { OtaStatus.Text = "Error: " + ex.Message; }
    }
}
