using System.Globalization;
using System.Linq;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes › Diagnóstico: RSSI por radio en vivo (/api/hub/rssi) + calibración de
/// frecuencia 433/868 (/api/hub/freqcal).</summary>
public partial class SettingsDiagPage : ContentPage
{
    readonly HubClient _hub;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    IDispatcherTimer? _diag;   // sondeo del RSSI mientras la pantalla está visible

    public SettingsDiagPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadFreqcal();

        _diag?.Stop();
        _diag = Dispatcher.CreateTimer();
        _diag.Interval = TimeSpan.FromMilliseconds(1500);
        _diag.Tick += async (_, _) => await RefreshDiag();
        _diag.Start();
        await RefreshDiag();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _diag?.Stop();
        _diag = null;
    }

    async Task RefreshDiag()
    {
        try
        {
            var d = await _hub.GetRssiAsync();
            DiagBox.Children.Clear();
            var textColor = Application.Current?.Resources.TryGetValue("AppText", out var tv) == true && tv is Color tc
                ? tc : Color.FromArgb("#1F2430");
            foreach (var r in d?.Radios ?? new())
            {
                var col = new VerticalStackLayout { Spacing = 2 };
                col.Add(new Label
                {
                    // El RSSI es válido siempre que leamos (lo hacemos bajo el lock del bus).
                    // El flag rx del 868 no lo mantiene la ruta io, así que no gateamos por él.
                    Text = $"{r.Label}: {r.Rssi} dBm",
                    FontSize = 13,
                    TextColor = Color.FromArgb("#1F2430"),
                });
                double p = Math.Clamp((r.Rssi + 110) / 80.0, 0, 1);   // -110 dBm (suelo) .. -30 dBm (fuerte)
                col.Add(new ProgressBar { Progress = p, ProgressColor = Color.FromArgb("#2563EB") });
                DiagBox.Children.Add(col);
            }
        }
        catch { /* sondeo silencioso */ }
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

    static bool TryNum(string? s, out double v)
        => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
}
