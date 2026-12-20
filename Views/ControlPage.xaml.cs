using System.Linq;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Control diario de un mando. Recibe id+name por query (desde Mandos). Resuelve su cover
/// (GET /api/covers -> el que tiene id == remote.id) y manda abrir/parar/cerrar por
/// /api/covers/cmd. La programación/combos NO van aquí (por diseño, /tx local, no en el
/// canal de cliente). Posición/orientación: pendiente para kinds con esas caps.
/// </summary>
[QueryProperty(nameof(RemoteIdStr), "id")]
[QueryProperty(nameof(RemoteName), "name")]
public partial class ControlPage : ContentPage
{
    readonly HubClient _hub;
    int _remoteId;
    long _coverUid;
    bool _isCover;

    public string RemoteIdStr { set { int.TryParse(value, out _remoteId); } }
    public string RemoteName { set { Title = Uri.UnescapeDataString(value ?? "Control"); } }

    public ControlPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadCover();
    }

    async Task LoadCover()
    {
        SetButtons(false);
        try
        {
            var covers = await _hub.GetCoversAsync();
            var c = covers?.Covers?.FirstOrDefault(x => x.Id == _remoteId);
            if (c is null)
            {
                _isCover = false;
                Status.Text = "Este mando no se controla por covers.\nProgramación/avanzado: pendiente (canal local /tx).";
                return;
            }
            _isCover = true;
            _coverUid = c.Uid;
            Status.Text = $"Listo · caps: {c.Caps}";
            SetButtons(true);
        }
        catch (Exception ex)
        {
            Status.Text = $"Sin conexión: {ex.Message}";
        }
    }

    void SetButtons(bool on)
    {
        BtnUp.IsEnabled = on;
        BtnStop.IsEnabled = on;
        BtnDown.IsEnabled = on;
    }

    async Task Send(string cmd)
    {
        if (!_isCover) return;
        try
        {
            var resp = await _hub.CoverCmdAsync(_coverUid, cmd);
            Status.Text = resp;
        }
        catch (Exception ex)
        {
            Status.Text = $"Error: {ex.Message}";
        }
    }

    async void OnUp(object? sender, EventArgs e) => await Send("abrir");
    async void OnStop(object? sender, EventArgs e) => await Send("parar");
    async void OnDown(object? sender, EventArgs e) => await Send("cerrar");
}
