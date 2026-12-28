using System.Globalization;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes › Hora y ubicación: TZ POSIX + lat/lon (/api/hub/time). La hora llega por
/// NTP y el orto/ocaso de la ubicación alimenta las automatizaciones.</summary>
public partial class SettingsTimePage : ContentPage
{
    readonly HubClient _hub;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public SettingsTimePage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadTime();
    }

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

    static bool TryNum(string? s, out double v)
        => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
}
