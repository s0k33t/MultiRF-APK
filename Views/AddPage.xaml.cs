using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class AddPage : ContentPage
{
    readonly HubClient _hub;
    List<long> _bandHz = new();   // hz de cada opcion del BandPicker (todas las radios)
    List<int> _bandRadio = new(); // id de radio de cada opcion (0=433, 1=868)
    bool _settingBand;            // evita disparar el POST durante el set inicial
    IDispatcherTimer? _timer;     // sondeo en vivo de la lista de detectados
    string _sig = "";             // firma de la ultima lista, para no reconstruir sin cambios

    public AddPage(HubClient hub)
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
        _timer.Interval = TimeSpan.FromSeconds(3);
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
                    if (r.Id == 0 && b.Hz == r.Sel) selIndex = k;   // banda activa del 433
                    k++;
                }
            BandPicker.ItemsSource = labels;
            BandPicker.SelectedIndex = labels.Count > 0 ? selIndex : -1;
            _settingBand = false;
        }
        catch { /* si no hay radios, el selector queda vacio; la lista sigue funcionando */ }
    }

    async Task Load(bool force = false)
    {
        try
        {
            var list = await _hub.GetRfRemotesAsync();
            var sig = string.Join("|", list.Select(d => $"{d.Proto}:{d.Serial}:{d.Ready}"));
            if (!force && sig == _sig) return;   // nada nuevo -> no reconstruir (evita parpadeo)
            _sig = sig;
            List.ItemsSource = list.Select(d => new RfRemoteVm(d)).ToList();
        }
        catch
        {
            // en el sondeo silencioso no molestamos con alertas; un fallo puntual se reintenta solo
        }
        finally { Refresh.IsRefreshing = false; }
    }

    async void OnRefresh(object? sender, EventArgs e) => await Load(force: true);

    async void OnBandChanged(object? sender, EventArgs e)
    {
        if (_settingBand) return;
        var i = BandPicker.SelectedIndex;
        if (i < 0 || i >= _bandHz.Count) return;
        try
        {
            await _hub.SetRxBandAsync(_bandHz[i], _bandRadio[i]);
            await Load(force: true);   // la lista se repuebla con lo que llegue en la banda nueva
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async void OnManual(object? sender, EventArgs e) => await Shell.Current.GoToAsync("addmanual");

    async void OnClear(object? sender, EventArgs e)
    {
        if (!await DisplayAlert("Limpiar detectados", "¿Vaciar la lista de mandos detectados?", "Vaciar", "Cancelar"))
            return;
        try { await _hub.ClearRfRemotesAsync(); await Load(force: true); }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async void OnAdd(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not RfRemoteVm vm) return;
        if (!vm.Ready) return;

        var name = await DisplayPromptAsync("Guardar mando", "Nombre:", initialValue: "", maxLength: 23);
        if (string.IsNullOrWhiteSpace(name)) return;

        // V2 y BFT van forzados a "un botón" (el firmware lo impone igualmente).
        int kind;
        if (vm.Proto == ProtoNames.V2 || vm.Proto == ProtoNames.BFT)
            kind = 1;
        else
        {
            kind = await AskKind();
            if (kind < 0) return;
        }

        // Rolling: se manda salvo en protos de codigo FIJO (Ditec, Came, AOK).
        long? rolling = (vm.Proto == ProtoNames.DITEC || vm.Proto == ProtoNames.CAME || vm.Proto == ProtoNames.AOK)
            ? (long?)null : vm.Rolling;
        int? btn = vm.Proto == ProtoNames.V2 ? vm.Button : (int?)null;
        int? variant = vm.Variant;                                   // 0 por defecto, inocuo
        string? seed = (vm.Proto == ProtoNames.BFT && vm.SeedHex != "0") ? vm.SeedHex : null;

        try
        {
            await _hub.AddRemoteAsync(name.Trim(), vm.Proto, kind, vm.SerialHex, rolling, btn, variant, seed);
            await Shell.Current.GoToAsync("//mandos");   // vuelve a la pestaña Mandos
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async Task<int> AskKind()
    {
        var pick = await DisplayActionSheet("Tipo de mando", "Cancelar", null, Kinds.Labels.ToArray());
        if (string.IsNullOrEmpty(pick) || pick == "Cancelar") return -1;
        var found = Kinds.All.FirstOrDefault(x => x.Label == pick);
        return found.Label == null ? 0 : found.K;
    }
}
