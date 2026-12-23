using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Control diario de un mando. DOS cosas distintas:
///   - El LAYOUT del pad lo decide kind/proto (como renderControl de la web):
///       kind 0 -> Subir/Stop/Bajar · kind 1 -> un boton (pulso; Ditec/Gol4 tambien) · kind 2/3/4 -> posicion (+orientacion)
///   - El COMANDO que acepta el cover lo dicen sus CAPS: un cover con 'abrir' usa
///     abrir/parar/cerrar; uno de 'pulso' (p.ej. BFT 1 boton) usa 'pulsar'.
/// Envio por /api/covers/cmd con el uid. Sliders -> posicion/orientar (valor = % cerrada = 100 - % abierta).
/// </summary>
[QueryProperty(nameof(RemoteIdStr), "id")]
[QueryProperty(nameof(RemoteName), "name")]
[QueryProperty(nameof(KindStr), "kind")]
[QueryProperty(nameof(ProtoStr), "proto")]
[QueryProperty(nameof(GrpStr), "grp")]
public partial class ControlPage : ContentPage
{
    readonly HubClient _hub;
    int _remoteId, _kind, _proto;
    long _coverUid;
    bool _isCover;
    bool _isGroup;
    string _caps = "";
    int _pos = -1, _tilt = -1;
    bool _canReadPos;
    Slider? _posSlider, _tiltSlider;
    int _secs;   // item 1: tiempo de pulsación (0-10 s) que el hub aplica a abrir/cerrar/parar (installer; oculto para cliente)

    public string RemoteIdStr { set { int.TryParse(value, out _remoteId); } }
    public string KindStr { set { int.TryParse(value, out _kind); } }
    public string ProtoStr { set { int.TryParse(value, out _proto); } }
    public string GrpStr { set { _isGroup = value == "1"; } }
    public string RemoteName { set { Title = Uri.UnescapeDataString(value ?? "Control"); } }

    public ControlPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_isGroup) { Status.Text = "Grupo"; BuildPad(); return; }  // grupo: sin cover; up/stop/down por /api/groups/tx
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
                _pos = c.Pos; _tilt = c.Tilt;
                _canReadPos = _caps.Contains("pos_leer");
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

        if (_canReadPos)
        {
            var rp = new Button {
                Text = "Leer posición (radio)", HeightRequest = 56, FontSize = 16,
                TextColor = Colors.White, BackgroundColor = Color.FromArgb("#00796B"),
                Margin = new Thickness(0, 0, 0, 6)
            };
            rp.Clicked += async (_, _) => await ReadPos();
            Pad.Children.Add(rp);
        }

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
            if (openCmd == "abrir") AddPulseSlider();   // 'pulsar' es momentáneo: el hub ignora secs ahí
        }
        else
        {
            Pad.Children.Add(MakeButton("▲ Subir", "#2E7D32", "abrir"));
            Pad.Children.Add(MakeButton("■ Stop", "#616161", "parar"));
            Pad.Children.Add(MakeButton("▼ Bajar", "#1565C0", "cerrar"));
            AddPulseSlider();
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
        var posSlider = new Slider { Minimum = 0, Maximum = 100, Value = (_pos >= 0 ? 100 - _pos : 100) };
        _posSlider = posSlider;
        posSlider.ValueChanged += (_, e) => posLabel.Text = $"{(int)e.NewValue}% abierta";

        Slider? tiltSlider = null;
        Label? tiltLabel = null;
        if (_kind == 3 || _kind == 4)
        {
            tiltLabel = new Label { Text = "0% orientación", FontSize = 13, TextColor = Colors.Gray, HorizontalOptions = LayoutOptions.Center };
            tiltSlider = new Slider { Minimum = 0, Maximum = 100, Value = (_tilt >= 0 ? 100 - _tilt : 0) };
            _tiltSlider = tiltSlider;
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
        var stop = new Button
        {
            Text = "■ Stop",
            HeightRequest = 64,
            FontSize = 18,
            TextColor = Colors.White,
            BackgroundColor = Color.FromArgb("#616161"),
            Margin = new Thickness(0, 12, 0, 0)
        };
        stop.Clicked += async (_, _) => await Send("parar");
        Pad.Children.Add(stop);
    }

    async Task ReadPos()
    {
        Status.Text = "Leyendo posición…";
        try
        {
            var r = await _hub.RefreshCoverAsync(_coverUid);
            if (r is null) { Status.Text = "Sin respuesta del hub."; return; }
            if (!r.Ok) { Status.Text = $"No se pudo leer: {r.Msg}"; return; }
            _pos = r.Pos; _tilt = r.Tilt;
            if (_posSlider != null && r.Pos >= 0) _posSlider.Value = 100 - r.Pos;
            if (_tiltSlider != null && r.Tilt >= 0) _tiltSlider.Value = 100 - r.Tilt;
            Status.Text = $"Posición: {r.Pos}% cerrada"
                + (r.Tilt >= 0 ? $" · orientación {r.Tilt}%" : "")
                + (r.PosDudosa ? " (dudosa)" : "")
                + (r.LeidoHaceS >= 0 ? $" · hace {r.LeidoHaceS}s" : "");
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }

    // item 1: slider de tiempo de pulsación. El hub aplica el tiempo a abrir/cerrar/parar
    // (valor = segundos, 0-10). Solo donde hay botones que mantener; se ocultará para cliente.
    void AddPulseSlider()
    {
        var lbl = new Label { Text = "Tiempo de pulsación: 0 s", FontSize = 13, TextColor = Colors.Gray, Margin = new Thickness(0, 14, 0, 0) };
        var sl = new Slider { Minimum = 0, Maximum = 10, Value = 0 };
        sl.ValueChanged += (_, e) => { _secs = (int)e.NewValue; lbl.Text = $"Tiempo de pulsación: {_secs} s"; };
        Pad.Children.Add(lbl);
        Pad.Children.Add(sl);
        Pad.Children.Add(new Label { Text = "0 = pulsación corta. Más = mantiene la orden ese tiempo.", FontSize = 11, TextColor = Colors.Gray });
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
        if (_isGroup)
        {
            string g = cmd == "abrir" ? "up" : cmd == "cerrar" ? "down" : "stop";
            try { Status.Text = await _hub.GroupTxAsync(_remoteId, g); }
            catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
            return;
        }
        if (!_isCover) { Status.Text = "Sin cover: envío pendiente (/tx local)."; return; }
        try
        {
            bool timed = _secs > 0 && (cmd == "abrir" || cmd == "cerrar" || cmd == "parar");
            Status.Text = timed ? await _hub.CoverCmdAsync(_coverUid, cmd, _secs)
                                : await _hub.CoverCmdAsync(_coverUid, cmd);
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }

    async Task Send(string cmd, int valor)
    {
        if (!_isCover) { Status.Text = "Sin cover: envío pendiente (/tx local)."; return; }
        try { Status.Text = await _hub.CoverCmdAsync(_coverUid, cmd, valor); }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }
}
