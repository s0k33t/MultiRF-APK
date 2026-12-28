using System.Linq;

namespace MultiRfApp.Views;

/// <summary>Ajustes: lista de secciones; cada entrada abre su propia sub-página
/// (Hub / MQTT / Diagnóstico / Hora y ubicación / Bluetooth / Acceso remoto).</summary>
public partial class SettingsPage : ContentPage
{
    record SettingEntry(string Title, string Desc, string Route);

    static readonly SettingEntry[] Entries =
    {
        new("Hub", "URL del hub, reiniciar y actualizar (OTA).", "sethub"),
        new("Tema", "Claro, oscuro o automático.", "settema"),
        new("MQTT", "Conexión al broker para Home Assistant.", "setmqtt"),
        new("Diagnóstico", "Señal RX (RSSI) y calibración de frecuencia.", "setdiag"),
        new("Hora y ubicación", "Zona horaria y lat/lon (orto/ocaso).", "settime"),
        new("Bluetooth", "Escaneo BLE del hub (encender/apagar).", "setble"),
        new("Acceso remoto", "Control fuera de casa por hyperion (TLS).", "setremote"),
    };

    public SettingsPage()
    {
        InitializeComponent();
        List.ItemsSource = Entries;
    }

    async void OnPick(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not SettingEntry s) return;
        if (sender is CollectionView cv) cv.SelectedItem = null;   // permite re-tocar la misma
        await Shell.Current.GoToAsync(s.Route);
    }
}
