using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class DevicesPage : ContentPage
{
    readonly HubClient _hub;
    IDispatcherTimer? _timer;   // sondeo en vivo (sensores + mandos detectados)
    string _sig = "";           // firma de la última lista, para no reconstruir sin cambios
    List<long> _bandHz = new();
    List<int> _bandRadio = new();
    bool _settingBand;

    public DevicesPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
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

    async Task LoadRadios()
    {
        try
        {
            var radios = await _hub.GetRadiosAsync();
            _settingBand = true;
            _bandHz = new();
            _bandRadio = new();
            var labels = new List<string>();
            int selIndex = 0, k = 0;
            foreach (var r in radios)
                foreach (var b in r.Bands ?? new())
                {
                    _bandHz.Add(b.Hz);
                    _bandRadio.Add(r.Id);
                    labels.Add(b.Label);
                    if (r.Id == 0 && b.Hz == r.Sel) selIndex = k;
                    k++;
                }
            BandPicker.ItemsSource = labels;
            BandPicker.SelectedIndex = labels.Count > 0 ? selIndex : -1;
            _settingBand = false;
        }
        catch { /* sin radios: el selector queda vacío; la lista sigue */ }
    }

    async void OnBandChanged(object? sender, EventArgs e)
    {
        if (_settingBand) return;
        var i = BandPicker.SelectedIndex;
        if (i < 0 || i >= _bandHz.Count) return;
        try
        {
            await _hub.SetRxBandAsync(_bandHz[i], _bandRadio[i]);
            await Load(force: true);
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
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

            var savedAddrs = saved.Select(d => d.Addr).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var savedRemKeys = savedRemotes.Select(r => $"{r.Proto}:{r.Serial}").ToHashSet();

            var savedVms = saved.Select(DeviceVm.FromDevice).ToList();

            var detectedSensors = ble.Where(b => !savedAddrs.Contains(b.Mac)).Select(DeviceVm.FromBle)
                .Concat(rf.Where(r => !savedAddrs.Contains(r.Addr)).Select(DeviceVm.FromRf))
                .ToList();

            var detectedRemotes = rfRemotes
                .Where(e => !savedRemKeys.Contains($"{e.Proto}:{e.Serial}"))
                .Select(e => DeviceVm.FromRemote(new RfRemoteVm(e)))
                .ToList();

            // Firma: si nada cambió, no reconstruyas (evita parpadeo en cada tick).
            var sig = string.Join("|", saved.Select(d => $"d{d.Id}:{d.Name}"))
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
