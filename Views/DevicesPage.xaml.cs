using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class DevicesPage : ContentPage
{
    readonly HubClient _hub;
    IDispatcherTimer? _timer;   // sondeo en vivo (sensores + mandos detectados)
    string _sig = "";           // firma de ESTRUCTURA: solo reconstruye si aparece/desaparece/renombra algo
    Dictionary<string, DeviceVm> _byKey = new();   // filas actuales por Key, para actualizarlas en sitio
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
        _hub.OnRemoteSignal -= OnPushSignal;   // F3: push de sensores (idempotente ante varios OnAppearing)
        _hub.OnRemoteSignal += OnPushSignal;
        await LoadRadios();
        await Load(force: true);
        StartPolling();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _hub.OnRemoteSignal -= OnPushSignal;
        _timer?.Stop();
        _timer = null;
    }

    void StartPolling()
    {
        _timer?.Stop();
        _timer = Dispatcher.CreateTimer();
        // En remoto los cambios llegan por push (F3) -> sondeo lento de respaldo; en local/auto, rapido.
        _timer.Interval = TimeSpan.FromSeconds(HubConfig.Mode == "remote" ? 20 : 4);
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

            // Todas las metricas por dispositivo (0 principal, 1 humedad, 2 bateria) para componer
            // la linea; el push (evt) luego actualiza la pieza que cambie. Los sensores MQTT no traen
            // lectura en /api/devices (su valor vive en la capa de senales), por eso se toma de aqui.
            var sigByDev = signals.GroupBy(s => s.DevId)
                                  .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.Metric, x => x));

            var savedAddrs = saved.Select(d => d.Addr).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var savedRemKeys = savedRemotes.Select(r => $"{r.Proto}:{r.Serial}").ToHashSet();

            var savedVms = saved.Select(d =>
            {
                sigByDev.TryGetValue(d.Id, out var m);
                SignalDto? g(int k) => m != null && m.TryGetValue(k, out var s) ? s : null;
                return DeviceVm.FromDevice(d, g(0), g(1), g(2));
            }).ToList();

            var detectedSensors = ble.Where(b => !savedAddrs.Contains(b.Mac)).Select(DeviceVm.FromBle)
                .Concat(rf.Where(r => !savedAddrs.Contains(r.Addr)).Select(DeviceVm.FromRf))
                .Where(v => !IgnoreList.Has(v.Key))      // ocultar los ignorados (no son del cliente)
                .ToList();

            var detectedRemotes = rfRemotes
                .Where(e => !savedRemKeys.Contains($"{e.Proto}:{e.Serial}"))
                .Select(e => DeviceVm.FromRemote(new RfRemoteVm(e)))
                .Where(v => !IgnoreList.Has(v.Key))      // idem para mandos detectados (del vecino)
                .ToList();

            var all = savedVms.Concat(detectedSensors).Concat(detectedRemotes).ToList();

            // Firma de ESTRUCTURA (sin valores): solo cambia si aparece/desaparece/renombra algo o
            // cambia el estado "listo" de un mando detectado. Los valores que varian cada tick se
            // actualizan EN SITIO (no se reconstruye la lista -> el scroll no salta).
            var sig = string.Join("|", savedVms.Select(v => $"{v.Key}:{v.Name}"))
                    + "#" + string.Join("|", detectedSensors.Select(v => v.Key))
                    + "#" + string.Join("|", detectedRemotes.Select(v => $"{v.Key}:{v.Remote!.Ready}"));

            if (!force && sig == _sig && _byKey.Count > 0)
            {
                // Misma estructura: copia solo las lecturas nuevas en las filas existentes.
                foreach (var v in all)
                    if (_byKey.TryGetValue(v.Key, out var cur)) cur.AbsorbReadings(v);
                return;
            }

            // Estructura distinta (o primer pintado / force): reconstruye y reindexa por Key.
            _sig = sig;
            _byKey = new Dictionary<string, DeviceVm>();
            foreach (var v in all) _byKey[v.Key] = v;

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

    // F3: un sensor cambio y el hub lo empujo por el canal remoto. Actualiza la fila EN SITIO
    // (sin reconstruir, sin saltar el scroll). Llega del hilo de MQTT -> saltar al hilo de UI.
    void OnPushSignal(Models.SignalDto s)
    {
        // Cualquier metrica (0/1/2): ApplySignal actualiza su pieza y recompone la fila.
        Dispatcher.Dispatch(() =>
        {
            if (_byKey.TryGetValue($"d{s.DevId}", out var vm)) vm.ApplySignal(s);
        });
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
            tNum, "Temperatura", "Puerta / contacto", "Movimiento", "Humo", "Gas", "Fuga de agua");
        int dclass = tipo switch
        {
            "Temperatura"        => 3,
            "Puerta / contacto"  => 1,
            "Movimiento"         => 2,
            "Humo"               => 5,
            "Gas"                => 6,
            "Fuga de agua"       => 7,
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

    // Ignorar un detectado (mando/sensor del vecino): deja de salir en la lista. Reversible.
    async void OnIgnore(object? sender, EventArgs e)
    {
        if (Vm(sender) is not { } vm) return;
        IgnoreList.Add(vm.Key, $"{vm.Name} · {vm.Addr}");
        await Load(force: true);
    }

    // Gestionar la lista de ignorados: elegir uno para QUITARLO (por si se ignoro por error).
    async void OnManageIgnored(object? sender, EventArgs e)
    {
        var entries = IgnoreList.Entries();
        if (entries.Count == 0) { await DisplayAlert("Ignorados", "No hay dispositivos ignorados.", "OK"); return; }
        var labels = entries.Select(x => x.label).ToArray();
        var pick = await DisplayActionSheet("Quitar de ignorados", "Cancelar", null, labels);
        if (string.IsNullOrEmpty(pick) || pick == "Cancelar") return;
        var ent = entries.FirstOrDefault(x => x.label == pick);
        if (ent.key is not null) { IgnoreList.Remove(ent.key); await Load(force: true); }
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
