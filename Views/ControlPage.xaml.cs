using System.Linq;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Control diario de un mando. Recibe id+name por query (desde Mandos). Resuelve su cover
/// (GET /api/covers -> el que tiene id == remote.id) y construye el pad SEGUN SUS CAPS:
///   - "pulso"  -> un solo boton Pulsar (cmd=pulsar)
///   - "abrir"  -> Subir / Stop / Bajar (abrir/parar/cerrar)
///   - "pos_cmd"/"tilt_cmd" -> sliders de posicion/orientacion (pendiente)
/// Todo por /api/covers/cmd. La programacion/combos NO van aqui (por diseño, /tx local).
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
        Pad.Children.Clear();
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
            Status.Text = $"caps: {c.Caps}";
            BuildPad(c.Caps ?? "");
        }
        catch (Exception ex)
        {
            Status.Text = $"Sin conexión: {ex.Message}";
        }
    }

    void BuildPad(string caps)
    {
        Pad.Children.Clear();

        bool pulso = caps.Contains("pulso");
        bool abrir = caps.Contains("abrir");

        if (pulso && !abrir)
        {
            Pad.Children.Add(MakeButton("● Pulsar", "#1565C0", "pulsar"));
        }
        else
        {
            Pad.Children.Add(MakeButton("▲ Subir", "#2E7D32", "abrir"));
            Pad.Children.Add(MakeButton("■ Stop", "#616161", "parar"));
            Pad.Children.Add(MakeButton("▼ Bajar", "#1565C0", "cerrar"));
        }

        // pos_cmd / tilt_cmd -> sliders de posicion/orientacion: proxima iteracion.
    }

    Button MakeButton(string text, string colorHex, string cmd)
    {
        var b = new Button
        {
            Text = text,
            HeightRequest = 72,
            FontSize = 20,
            TextColor = Colors.White,
            BackgroundColor = Color.FromArgb(colorHex)
        };
        b.Clicked += async (_, _) => await Send(cmd);
        return b;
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
}
