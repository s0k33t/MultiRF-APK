using Microsoft.Maui.Storage;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes › MQTT (Home Assistant): conecta el hub al broker (/api/hub/mqtt).</summary>
public partial class SettingsMqttPage : ContentPage
{
    readonly HubClient _hub;

    public SettingsMqttPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadMqtt();
    }

    async Task LoadMqtt()
    {
        try
        {
            var m = await _hub.GetMqttAsync();
            if (m is null) return;
            MqttActivo.IsToggled = m.Activo;
            MqttHost.Text   = m.Host ?? "";
            MqttPuerto.Text = m.Puerto > 0 ? m.Puerto.ToString() : "1883";
            MqttUser.Text   = m.Usuario ?? "";
            MqttPass.Text   = "";   // la clave nunca llega del hub; vacío = no se toca
            var s = $"Estado: {m.Estado}";
            if (!string.IsNullOrEmpty(m.Error) && m.Estado != "conectado") s += $" · {m.Error}";
            if (!string.IsNullOrEmpty(m.PrefijoEfectivo)) s += $"\nPrefijo: {m.PrefijoEfectivo}";
            MqttStatus.Text = s;
        }
        catch { /* firmware sin el endpoint: deja la sección vacía */ }
    }

    async void OnSaveMqtt(object? sender, EventArgs e)
    {
        var host = (MqttHost.Text ?? "").Trim();
        if (MqttActivo.IsToggled && host.Length == 0)
        { await DisplayAlert("MQTT", "Pon la IP o el host del broker.", "OK"); return; }
        if (!int.TryParse((MqttPuerto.Text ?? "").Trim(), out var puerto) || puerto <= 0 || puerto > 65535)
            puerto = 1883;
        var user = (MqttUser.Text ?? "").Trim();
        var pass = MqttPass.Text ?? "";          // vacío = no cambiar la clave guardada
        try
        {
            await _hub.SetMqttAsync(MqttActivo.IsToggled, host, puerto, user,
                                    pass.Length > 0 ? pass : null);
            if (pass.Length > 0)
                try { await SecureStorage.Default.SetAsync("mqtt_pass", pass); } catch { /* sin keystore: el navegador pedira la clave */ }
            MqttPass.Text = "";
            await LoadMqtt();
            await DisplayAlert("Ajustes", "MQTT guardado. Reconectando…", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }
}
