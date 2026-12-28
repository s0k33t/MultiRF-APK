using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes › Bluetooth: enciende/apaga el escaneo BLE del hub (/api/hub/ble).
/// Apagarlo libera memoria (perfil Home Assistant / remoto); cambiarlo reinicia el hub.
/// Nota: de momento es util como debug; acabara fuera del alcance del usuario final.</summary>
public partial class SettingsBlePage : ContentPage
{
    readonly HubClient _hub;
    bool _settingBle;   // suprime el Toggled del switch al cargarlo

    public SettingsBlePage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadBle();
    }

    async Task LoadBle()
    {
        try
        {
            var on = await _hub.GetBleEnabledAsync();
            _settingBle = true;
            BleActivo.IsToggled = on;
            _settingBle = false;
            BleStatus.Text = on
                ? "Encendido: el hub escanea sensores BLE (perfil standalone)."
                : "Apagado: sensores por MQTT; memoria liberada (perfil Home Assistant / remoto).";
        }
        catch { /* firmware sin el endpoint: deja la seccion por defecto */ }
    }

    async void OnToggleBle(object? sender, ToggledEventArgs e)
    {
        if (_settingBle) return;   // cambio programatico al cargar, no accion del usuario
        bool on = e.Value;
        string msg = on
            ? "El hub escaneará sensores BLE directamente. Usa más memoria (puede no quedar sitio para el acceso remoto con TLS). El hub se reiniciará."
            : "El hub dejará de escanear Bluetooth: los sensores BLE tendrán que venir por MQTT desde Home Assistant. A cambio libera memoria para el acceso remoto. El hub se reiniciará.";
        bool ok = await DisplayAlert("Bluetooth del hub", msg, on ? "Encender y reiniciar" : "Apagar y reiniciar", "Cancelar");
        if (!ok)
        {
            _settingBle = true; BleActivo.IsToggled = !on; _settingBle = false;   // revertir
            return;
        }
        try { await _hub.SetBleEnabledAsync(on); } catch { /* la conexion se corta al reiniciar: normal */ }
        BleStatus.Text = "Reiniciando el hub… vuelve en unos segundos.";
    }
}
