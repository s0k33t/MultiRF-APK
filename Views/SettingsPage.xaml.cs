using System.Globalization;
using System.Linq;
using Microsoft.Maui.Storage;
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
    IDispatcherTimer? _diag;   // sondeo del RSSI mientras la pantalla está visible
    bool _settingBle;          // suprime el Toggled del switch de BLE al cargarlo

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
        await LoadMqtt();
        await LoadBle();
        LoadRemote();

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

    // ---- MQTT (Home Assistant) ----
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

    // ---- Bluetooth (perfil de sensores del hub) ----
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

    // ---- Acceso remoto (hyperion por MQTT+TLS) ----
    void LoadRemote()
    {
        RemHost.Text  = HubConfig.RemoteHost;
        RemPort.Text  = HubConfig.RemotePort.ToString();
        RemUser.Text  = HubConfig.RemoteUser;
        RemHubId.Text = HubConfig.RemoteHubId;
        RemCa.Text    = HubConfig.RemoteCaPem;
        RemPass.Text  = "";   // la clave no se muestra; vacio = no se toca
        RemMode.SelectedIndex = HubConfig.Mode switch { "remote" => 1, "auto" => 2, _ => 0 };
        RemStatus.Text = $"Modo actual: {HubConfig.Mode}.";
    }

    async void OnSaveRemote(object? sender, EventArgs e)
    {
        HubConfig.RemoteHost  = (RemHost.Text ?? "").Trim();
        HubConfig.RemotePort  = (int.TryParse((RemPort.Text ?? "").Trim(), out var p) && p > 0 && p < 65536) ? p : 8883;
        HubConfig.RemoteUser  = (RemUser.Text ?? "").Trim();
        HubConfig.RemoteHubId = (RemHubId.Text ?? "").Trim();
        HubConfig.RemoteCaPem = (RemCa.Text ?? "").Trim();
        HubConfig.Mode = RemMode.SelectedIndex switch { 1 => "remote", 2 => "auto", _ => "local" };

        var pass = RemPass.Text ?? "";
        if (pass.Length > 0)
            try { await SecureStorage.Default.SetAsync("remote_pass", pass); } catch { /* sin keystore */ }
        RemPass.Text = "";

        RemStatus.Text = $"Guardado. Modo: {HubConfig.Mode}.";
        await DisplayAlert("Acceso remoto", "Guardado. Se usa en la próxima petición.", "OK");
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

    static bool TryNum(string? s, out double v)
        => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
}
