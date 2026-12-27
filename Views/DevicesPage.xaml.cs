using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class DevicesPage : ContentPage
{
    readonly HubClient _hub;
    IDispatcherTimer? _timer;   // sondeo en vivo (sensores + mandos detectados)
    string _sig = "";           // firma de la última lista, para no reconstruir sin cambios
    bool _settingBand;

    public DevicesPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // El navegador de catalogo HA conecta al broker LOCAL de HA: en modo remoto no se alcanza.
        HaItem.IsEnabled = HubConfig.Mode != "remote";
        await LoadRadios();
        await Load(force: true);
        StartPolling();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _timer?.Stop();
        _timer = null;
    }

    void StartPolling()
    {
        _timer?.Stop();
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(4);
        _timer.Tick += async (_, _) => await Load();
        _timer.Start();
    }

    // Un selector por radio (como la web): 433 con sus bandas, 868 con la(s) suya(s).
    // Preparado para más bandas/radios sin tocar nada: se pinta desde /api/radios.
    async Task LoadRadios()
    {
        try
        {
            var radios = await _hub.GetRadiosAsync();
            _settingBand = true;
            BandBar.Children.Clear();
            foreach (var r in radios)
            {
                var bands = r.Bands ?? new();
                if (bands.Count == 0) continue;

                var col = new VerticalStackLayout { Spacing = 2 };
                col.Add(new Label { Text = r.Label, FontSize = 11, TextColor = Color.FromArgb("#6B7280") });

                var picker = new Picker { TextColor = Color.FromArgb("#1F2430"), MinimumWidthRequest = 130 };
                var hz = new List<long>();
                int sel = 0;
                for (int i = 0; i < bands.Count; i++)
                {
                    picker.Items.Add(bands[i].Label);
                    hz.Add(bands[i].Hz);
                    if (bands[i].Hz == r.Sel) sel = i;
                }
                picker.SelectedIndex = sel;

                int radioId = r.Id;
                picker.SelectedIndexChanged += async (_, _) =>
                {
                    if (_settingBand) return;
                    var idx = picker.SelectedIndex;
                    if (idx < 0 || idx >= hz.Count) return;
                    try { await _hub.SetRxBandAsync(hz[idx], radioId); await Load(force: true); }
                    catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
                };

                col.Add(picker);
                BandBar.Add(col);
            }
            _settingBand = false;
        }
        catch { /* sin radios: la barra queda vacía; la lista sigue */ }
    }

    async void OnClear(object? sender, EventArgs e)
    {
        if (!await DisplayAlert("Limpiar detectados", "¿Vaciar la lista de mandos detectados? Se repuebla al pulsarlos.", "Vaciar", "Cancelar"))
            return;
        try { await _hub.ClearRfRemotesAsync(); await Load(force: true); }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async Task Load(bool force = false)
    {
        try
        {
            var saved = await _hub.GetDevicesAsync();
            var ble = await _hub.GetBleAsync();
            var rf = await _hub.GetRfAsync();
            var savedRemotes = await _hub.GetRemotesAsync();
            var rfRemotes = await _hub.GetRfRemotesAsync();
            var signals = await _hub.GetSignalsAsync();

            // Valor vivo por dispositivo (metrica principal). Los sensores MQTT no traen lectura
            // adjunta en /api/devices (su valor vive en la capa de senales), asi que lo tomamos aqui.
            var sigByDev = signals.Where(s => s.Metric == 0)
                                  .GroupBy(s => s.DevId)
                                  .ToDictionary(g => g.Key, g => g.First());

            var savedAddrs = saved.Select(d => d.Addr).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var savedRemKeys = savedRemotes.Select(r => $"{r.Proto}:{r.Serial}").ToHashSet();

            var savedVms = saved.Select(d => DeviceVm.FromDevice(d, sigByDev.GetValueOrDefault(d.Id))).ToList();

            var detectedSensors = ble.Where(b => !savedAddrs.Contains(b.Mac)).Select(DeviceVm.FromBle)
                .Concat(rf.Where(r => !savedAddrs.Contains(r.Addr)).Select(DeviceVm.FromRf))
                .ToList();

            var detectedRemotes = rfRemotes
                .Where(e => !savedRemKeys.Contains($"{e.Proto}:{e.Serial}"))
                .Select(e => DeviceVm.FromRemote(new RfRemoteVm(e)))
                .ToList();

            // Firma: si nada cambió, no reconstruyas (evita parpadeo en cada tick).
            var sig = string.Join("|", saved.Select(d =>
                    {
                        var sg = sigByDev.GetValueOrDefault(d.Id);
                        return $"d{d.Id}:{d.Name}:{(sg is { Valida: true } ? sg.Valor.ToString("0.#") : "")}";
                    }))
                    + "#" + string.Join("|", detectedSensors.Select(v => v.Addr))
                    + "#" + string.Join("|", detectedRemotes.Select(v => $"{v.Remote!.Proto}:{v.Remote!.SerialHex}:{v.Remote!.Ready}"));
            if (!force && sig == _sig) return;
            _sig = sig;

            var groups = new List<DeviceGroup>();
            if (savedVms.Count > 0) groups.Add(new DeviceGroup("Guardados", savedVms));
            if (detectedSensors.Count > 0) groups.Add(new DeviceGroup("Sensores detectados (sin guardar)", detectedSensors));
            if (detectedRemotes.Count > 0) groups.Add(new DeviceGroup("Mandos detectados (sin guardar)", detectedRemotes));

            List.ItemsSource = groups;
        }
        catch
        {
            // sondeo silencioso: un fallo puntual se reintenta solo en el siguiente tick
        }
        finally
        {
            Refresh.IsRefreshing = false;
        }
    }

    async void OnRefresh(object? sender, EventArgs e) => await Load(force: true);

    static DeviceVm? Vm(object? sender) => (sender as BindableObject)?.BindingContext as DeviceVm;

    async void OnSave(object? sender, EventArgs e)
    {
        if (Vm(sender) is not { } vm) return;
        // Sin sugerir la dirección: la lectura (addr) se mantiene como identificador; el nombre es aparte.
        var name = await DisplayPromptAsync("Guardar sensor", "Nombre:", maxLength: 23);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            await _hub.AddDeviceAsync(vm.Addr, name.Trim(), vm.SourceCode, vm.Dclass);
            await Load(force: true);
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    // Alta manual de un sensor externo que llega por MQTT (p.ej. de HA/Zigbee2MQTT). El hub lo
    // guarda como device DSRC_MQTT y se suscribe a su topic; luego es usable en reglas como
    // cualquier sensor. Fase B (alta manual); el navegador del catalogo de HA vendra despues.
    async void OnBrowseHa(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync("browsemqtt");

    async void OnAddMqtt(object? sender, EventArgs e)
    {
        var topic = await DisplayPromptAsync("Sensor MQTT", "Topic MQTT (ej. zigbee2mqtt/Sensor salon):",
            maxLength: 110, keyboard: Keyboard.Url);
        if (string.IsNullOrWhiteSpace(topic)) return;
        topic = topic.Trim();

        var name = await DisplayPromptAsync("Sensor MQTT", "Nombre:", maxLength: 23);
        if (string.IsNullOrWhiteSpace(name)) return;

        // Tipo -> dclass del hub (DCLASS_NUM=4, TEMP=3, DOOR=1, MOTION=2).
        const string tNum = "Numero (humedad, lux, potencia...)";
        var tipo = await DisplayActionSheet("Tipo de sensor", "Cancelar", null,
            tNum, "Temperatura", "Puerta / contacto", "Movimiento");
        int dclass = tipo switch
        {
            "Temperatura"        => 3,
            "Puerta / contacto"  => 1,
            "Movimiento"         => 2,
            string s when s == tNum => 4,
            _ => -1,   // "Cancelar" o descartado
        };
        if (dclass < 0) return;

        // Clave JSON opcional: si el payload es JSON, que campo leer (ej. "humidity").
        // Vacio = el payload entero es el valor (p.ej. un topic que publica solo "21.5").
        var key = await DisplayPromptAsync("Sensor MQTT",
            "Clave JSON a leer (vacio si el valor es el payload entero):", maxLength: 30);
        key = (key ?? "").Trim();

        try
        {
            await _hub.AddMqttSensorAsync(topic, name.Trim(), dclass, string.IsNullOrEmpty(key) ? null : key);
            await Load(force: true);
            await DisplayAlert("MQTT", "Sensor anadido. El hub se suscribira a su topic al reconectar al broker.", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async void OnAddRemote(object? sender, EventArgs e)
    {
        if (Vm(sender) is not { IsRemote: true, Remote: { } rm }) return;
        if (await RemoteAdd.SaveAsync(this, _hub, rm)) await Load(force: true);
    }

    async void OnManage(object? sender, EventArgs e)
    {
        if (Vm(sender) is not { } vm) return;
        var a = await DisplayActionSheet(vm.Name, "Cancelar", null, "Renombrar", "Borrar");
        if (a == "Renombrar")
        {
            var nn = await DisplayPromptAsync("Renombrar sensor", "Nuevo nombre:", initialValue: vm.Name, maxLength: 23);
            if (!string.IsNullOrWhiteSpace(nn)) { await _hub.RenameDeviceAsync(vm.SavedId, nn.Trim()); await Load(force: true); }
        }
        else if (a == "Borrar")
        {
            if (await DisplayAlert("Borrar sensor", $"¿Borrar \"{vm.Name}\"?", "Borrar", "Cancelar"))
            {
                await _hub.DeleteDeviceAsync(vm.SavedId);
                await Load(force: true);
            }
        }
    }
}
