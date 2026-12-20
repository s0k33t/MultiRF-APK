using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Control diario de un mando. El PAD se decide por kind/proto (igual que renderControl de
/// la web del hub), NO por las caps: las caps describen el cover, pero quien manda el layout
/// es el kind. El COMANDO siempre es abrir/parar/cerrar (COVER_CMD = up:abrir, down:cerrar,
/// stop:parar), enviado por /api/covers/cmd con el uid del cover.
///   kind 0 -> Subir/Stop/Bajar · kind 1 -> Pulsar · kind 2/3/4 -> posicion/orientacion (+Stop)
///   si no 1/2/3/4 y proto Ditec(3)/Gol4(10) -> Boton 1 / Boton 2
/// Posicion/orientacion (sliders) y la programacion (por /tx local) quedan para despues.
/// </summary>
[QueryProperty(nameof(RemoteIdStr), "id")]
[QueryProperty(nameof(RemoteName), "name")]
[QueryProperty(nameof(KindStr), "kind")]
[QueryProperty(nameof(ProtoStr), "proto")]
public partial class ControlPage : ContentPage
{
    const int DITEC = 3, GOL4 = 10;

    readonly HubClient _hub;
    int _remoteId, _kind, _proto;
    long _coverUid;
    bool _isCover;

    public string RemoteIdStr { set { int.TryParse(value, out _remoteId); } }
    public string KindStr { set { int.TryParse(value, out _kind); } }
    public string ProtoStr { set { int.TryParse(value, out _proto); } }
    public string RemoteName { set { Title = Uri.UnescapeDataString(value ?? "Control"); } }

    public ControlPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        BuildPad();            // depende solo de kind/proto -> no necesita red
        await ResolveCover();  // el uid para poder enviar
    }

    void BuildPad()
    {
        Pad.Children.Clear();

        if (_kind == 2 || _kind == 3 || _kind == 4)
        {
            // POS/TILT/STACK: sliders de posicion (+orientacion en 3/4) -> proxima iteracion.
            Pad.Children.Add(MakeButton("■ Stop", "#616161", "parar"));
            Pad.Children.Add(new Label
            {
                Text = _kind == 2 ? "Posición: slider próximamente" : "Posición/orientación: sliders próximamente",
                FontSize = 13,
                TextColor = Colors.Gray,
                HorizontalOptions = LayoutOptions.Center
            });
        }
        else if (_kind == 1)
        {
            Pad.Children.Add(MakeButton("Pulsar", "#1565C0", "abrir"));
        }
        else if (_proto == DITEC || _proto == GOL4)
        {
            // Dos pulsadores sin direccion: cada boton es una credencial (lo decide la central).
            Pad.Children.Add(MakeButton("Botón 1", "#1565C0", "abrir"));
            Pad.Children.Add(MakeButton("Botón 2", "#1565C0", "cerrar"));
        }
        else
        {
            Pad.Children.Add(MakeButton("▲ Subir", "#2E7D32", "abrir"));
            Pad.Children.Add(MakeButton("■ Stop", "#616161", "parar"));
            Pad.Children.Add(MakeButton("▼ Bajar", "#1565C0", "cerrar"));
        }
    }

    async Task ResolveCover()
    {
        var head = $"kind {_kind} · {ProtoNames.Of(_proto)}";
        try
        {
            var covers = await _hub.GetCoversAsync();
            var c = covers?.Covers?.FirstOrDefault(x => x.Id == _remoteId);
            if (c is null)
            {
                _isCover = false;
                Status.Text = $"{head} — este mando no es cover (envío por /tx local, pendiente).";
            }
            else
            {
                _isCover = true;
                _coverUid = c.Uid;
                Status.Text = $"{head} · caps: {c.Caps}";
            }
        }
        catch (Exception ex)
        {
            Status.Text = $"{head} · sin conexión: {ex.Message}";
        }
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
        if (!_isCover) { Status.Text = "Sin cover: envío pendiente (/tx local)."; return; }
        try { Status.Text = await _hub.CoverCmdAsync(_coverUid, cmd); }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }
}
