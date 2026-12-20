using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Control diario de un mando. DOS cosas distintas:
///   - El LAYOUT del pad lo decide kind/proto (como renderControl de la web):
///       kind 0 -> Subir/Stop/Bajar · kind 1 -> un boton · kind 2/3/4 -> posicion (+orientacion)
///       · si no 1/2/3/4 y proto Ditec(3)/Gol4(10) -> Boton 1 / Boton 2
///   - El COMANDO que acepta el cover lo dicen sus CAPS: un cover con 'abrir' usa
///     abrir/parar/cerrar; uno de 'pulso' (p.ej. BFT 1 boton) usa 'pulsar'.
/// Envio por /api/covers/cmd con el uid. Sliders -> posicion/orientar (valor = % cerrada = 100 - % abierta).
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
    string _caps = "";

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
        await ResolveCover();  // primero el cover -> uid + caps
        BuildPad();            // el pad usa kind/proto (layout) y caps (comando)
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
                _caps = c.Caps ?? "";
                Status.Text = $"{head} · caps: {_caps}";
            }
        }
        catch (Exception ex)
        {
            Status.Text = $"{head} · sin conexión: {ex.Message}";
        }
    }

    void BuildPad()
    {
        Pad.Children.Clear();

        // El comando de "abrir/accionar" depende de la capacidad del cover:
        // con 'abrir' -> "abrir"; si no (p.ej. 'pulso') -> "pulsar".
        string openCmd = _caps.Contains("abrir") ? "abrir" : "pulsar";

        if (_kind == 2 || _kind == 3 || _kind == 4)
        {
            BuildSliders();
        }
        else if (_kind == 1)
        {
            Pad.Children.Add(MakeButton("Pulsar", "#1565C0", openCmd));
        }
        else if (_proto == DITEC || _proto == GOL4)
        {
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

    // kinds 2/3/4: slider de posición (y orientación en 3/4). El slider va en % ABIERTA y el
    // contrato en % CERRADA -> se manda 100 - valor. La orden sale al SOLTAR (DragCompleted),
    // no en vivo. kind 3 (orientable): mover altura resetea la orientación y orientar baja la
    // posición a ~5%. kind 4 (apilable): posición y orientación son independientes.
    void BuildSliders()
    {
        bool stack = _kind == 4;

        var posLabel = new Label { Text = "100% abierta", FontSize = 13, TextColor = Colors.Gray, HorizontalOptions = LayoutOptions.Center };
        var posSlider = new Slider { Minimum = 0, Maximum = 100, Value = 100 };
        posSlider.ValueChanged += (_, e) => posLabel.Text = $"{(int)e.NewValue}% abierta";

        Slider? tiltSlider = null;
        Label? tiltLabel = null;
        if (_kind == 3 || _kind == 4)
        {
            tiltLabel = new Label { Text = "0% orientación", FontSize = 13, TextColor = Colors.Gray, HorizontalOptions = LayoutOptions.Center };
            tiltSlider = new Slider { Minimum = 0, Maximum = 100, Value = 0 };
            tiltSlider.ValueChanged += (_, e) => tiltLabel!.Text = $"{(int)e.NewValue}% orientación";
            tiltSlider.DragCompleted += async (_, _) =>
            {
                await Send("orientar", 100 - (int)tiltSlider.Value);
                if (!stack) posSlider.Value = 5;   // orientar baja la persiana a ~5% (solo orientable)
            };
        }

        posSlider.DragCompleted += async (_, _) =>
        {
            await Send("posicion", 100 - (int)posSlider.Value);
            if (!stack && tiltSlider != null) tiltSlider.Value = 0;   // mover altura deshace la orientación
        };

        Pad.Children.Add(new Label { Text = "Posición (% abierta)", FontSize = 12, TextColor = Colors.Gray });
        Pad.Children.Add(posSlider);
        Pad.Children.Add(posLabel);
        if (tiltSlider != null)
        {
            Pad.Children.Add(new Label { Text = "Orientación (% abierta)", FontSize = 12, TextColor = Colors.Gray, Margin = new Thickness(0, 10, 0, 0) });
            Pad.Children.Add(tiltSlider);
            Pad.Children.Add(tiltLabel);
        }
        Pad.Children.Add(new Button
        {
            Text = "■ Stop",
            HeightRequest = 64,
            FontSize = 18,
            TextColor = Colors.White,
            BackgroundColor = Color.FromArgb("#616161"),
            Margin = new Thickness(0, 12, 0, 0)
        }.Tap(async b => { b.Clicked += async (_, _) => await Send("parar"); await Task.CompletedTask; }));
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

    async Task Send(string cmd, int valor)
    {
        if (!_isCover) { Status.Text = "Sin cover: envío pendiente (/tx local)."; return; }
        try { Status.Text = await _hub.CoverCmdAsync(_coverUid, cmd, valor); }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }
}
