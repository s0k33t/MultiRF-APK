using System.Globalization;
using System.Linq;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Ajustes: URL del hub (Preferences via HubConfig) + hora/ubicación (/api/hub/time),
/// calibración de frecuencia 433/868 (/api/hub/freqcal) y reiniciar (/api/reboot).
/// </summary>
public partial class SettingsPage : ContentPage
{
    readonly HubClient _hub;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public SettingsPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
        UrlEntry.Text = HubConfig.BaseUrl;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadTime();
        await LoadFreqcal();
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

    // ---- Hora y ubicación ----
    async Task LoadTime()
    {
        try
        {
            var t = await _hub.GetTimeAsync();
            if (t is null) return;
            TimeNow.Text = t.Valid
                ? $"Hora del hub: {t.Iso}" + (string.IsNullOrEmpty(t.Orto) ? "" : $"  ·  orto {t.Orto} / ocaso {t.Ocaso}")
                : "Sincronizando… (sin hora aún)";
            if (!string.IsNullOrEmpty(t.Tz)) TzEntry.Text = t.Tz;
            LatEntry.Text = t.Lat.ToString(Inv);
            LonEntry.Text = t.Lon.ToString(Inv);
        }
        catch { /* firmware sin el endpoint: deja los campos vacíos */ }
    }

    async void OnSaveTime(object? sender, EventArgs e)
    {
        if (!TryNum(LatEntry.Text, out var lat) || !TryNum(LonEntry.Text, out var lon))
        { await DisplayAlert("Datos", "Latitud/longitud no válidas.", "OK"); return; }
        try
        {
            await _hub.SetTimeAsync((TzEntry.Text ?? "").Trim(), lat, lon);
            await LoadTime();
            await DisplayAlert("Ajustes", "Hora y ubicación guardadas.", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    // ---- Calibración de frecuencia ----
    async Task LoadFreqcal()
    {
        try
        {
            var f = await _hub.GetFreqcalAsync();
            var r0 = f?.Radios?.FirstOrDefault(x => x.Radio == 0);
            var r1 = f?.Radios?.FirstOrDefault(x => x.Radio == 1);
            if (r0 is not null) Fc0Entry.Text = (r0.Hz / 1000.0).ToString(Inv);
            if (r1 is not null) Fc1Entry.Text = (r1.Hz / 1000.0).ToString(Inv);
        }
        catch { }
    }

    async void OnSaveFc0(object? sender, EventArgs e) => await SaveFreq(0, Fc0Entry.Text);
    async void OnSaveFc1(object? sender, EventArgs e) => await SaveFreq(1, Fc1Entry.Text);

    async Task SaveFreq(int radio, string? khzText)
    {
        if (!TryNum(khzText, out var khz)) { await DisplayAlert("Datos", "Offset (kHz) no válido.", "OK"); return; }
        long hz = (long)Math.Round(khz * 1000.0);
        try
        {
            await _hub.SetFreqcalAsync(radio, hz);
            await DisplayAlert("Ajustes", $"Frecuencia {(radio == 0 ? "433" : "868")} guardada ({khz.ToString(Inv)} kHz).", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    // ---- Sistema ----
    async void OnReboot(object? sender, EventArgs e)
    {
        if (!await DisplayAlert("Reiniciar hub", "¿Reiniciar el hub? Tarda unos segundos en volver.", "Reiniciar", "Cancelar"))
            return;
        try { await _hub.RebootAsync(); } catch { /* la conexión se corta al reiniciar: normal */ }
        await DisplayAlert("Hub", "Reiniciando… vuelve en unos segundos.", "OK");
    }

    static bool TryNum(string? s, out double v)
        => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
}
