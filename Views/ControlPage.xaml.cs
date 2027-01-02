using System.Linq;
using Microsoft.Maui.Controls.Shapes;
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
    string _serialHex = "";   // io: serial hex del mando (los /api/io/* van por serial, no por id)
    bool _advShown;   // "Opciones avanzadas": etiqueta una sola vez
    Label? _ddStatus;   // DD: línea de estado del motor (Sincronizar); se repinta tras cada lectura
    Label? _posLabel;   // kind 0 con posición (pos_leer): posición en grande encima de Subir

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
        _hub.OnRemoteCover -= OnPushCover;   // F3: posicion de cover al vuelo (idempotente)
        _hub.OnRemoteCover += OnPushCover;
        if (_isGroup) { Status.Text = ""; BuildPad(); return; }  // grupo: sin cover; up/stop/down por /api/groups/tx
        await ResolveCover();  // primero el cover -> uid + caps
        BuildPad();            // el pad usa kind/proto (layout) y caps (comando)
        // DD con motor asociado: la posición real se lee al ABRIR. Al mover con botones o
        // slider el hub asume a dónde va (se la damos nosotros), así que no hace falta más.
        if (_proto == 14 && _canReadPos) await ReadPos();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _hub.OnRemoteCover -= OnPushCover;
    }

    // F3: el hub leyo una posicion real y la empujo -> actualiza los sliders si es ESTE cover.
    // DragCompleted es quien envia, no fijar Value, asi que esto no manda ningun comando.
    void OnPushCover(long uid, int pos, int tilt)
    {
        if (!_isCover || uid != _coverUid) return;
        Dispatcher.Dispatch(() =>
        {
            _pos = pos; _tilt = tilt;
            PaintPosLabel();
            if (_posSlider  != null && pos  >= 0) _posSlider.Value  = 100 - pos;    // slider en % abierta
            if (_tiltSlider != null && tilt >= 0) _tiltSlider.Value = 100 - tilt;
        });
    }

    async Task ResolveCover()
    {
        try
        {
            var covers = await _hub.GetCoversAsync();
            var c = covers?.Covers?.FirstOrDefault(x => x.Id == _remoteId);
            if (c is null)
            {
                _isCover = false;
                Status.Text = "Este mando aún no está disponible para control.";
            }
            else
            {
                _isCover = true;
                _coverUid = c.Uid;
                _caps = c.Caps ?? "";
                _pos = c.Pos; _tilt = c.Tilt;
                _canReadPos = _caps.Contains("pos_leer");
                if (_proto == 9)   // io: necesito el serial para /api/io/*
                {
                    var rs = await _hub.GetRemotesAsync();
                    _serialHex = rs.FirstOrDefault(x => x.Id == _remoteId)?.Serial ?? "";
                }
                Status.Text = "";   // sin volcado técnico en uso cotidiano
            }
        }
        catch (Exception ex)
        {
            Status.Text = $"Sin conexión con el hub: {ex.Message}";
        }
    }

    void BuildPad()
    {
        Pad.Children.Clear();
        _advShown = false;
        _posLabel = null;

        // Cabecera + control en la MISMA tarjeta (separados por una línea fina).
        var card = new VerticalStackLayout { Spacing = 12 };
        card.Children.Add(BuildHeaderRow());
        card.Children.Add(Separator());

        // El comando de "abrir/accionar" depende de la capacidad del cover:
        // con 'abrir' -> "abrir"; si no (p.ej. 'pulso') -> "pulsar".
        string openCmd = _caps.Contains("abrir") ? "abrir" : "pulsar";

        if (_kind == 2 || _kind == 3 || _kind == 4)
        {
            card.Children.Add(BuildSlidersBody());
            Pad.Children.Add(Card(card));
            AddStopAndRead();
        }
        else if (_kind == 1)
        {
            card.Children.Add(MakeButton("Pulsar", BtnRole.Primary, openCmd));
            Pad.Children.Add(Card(card));
            if (openCmd == "abrir") AddPulseSlider();   // 'pulsar' es momentáneo: el hub ignora secs ahí
        }
        else
        {
            var box = new VerticalStackLayout { Spacing = 10 };
            if (_canReadPos)   // motor con posición: a la vista, sin abrir Programación
            {
                _posLabel = new Label
                {
                    FontSize = 28, FontAttributes = FontAttributes.Bold, TextColor = Res("AppAccent", "#B94054"),
                    HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 2, 0, 2)
                };
                box.Children.Add(_posLabel);
                PaintPosLabel();
            }
            box.Children.Add(MakeButton("Subir", BtnRole.Soft, "abrir", "ic_chevron_up"));
            box.Children.Add(MakeButton("■  Parar", BtnRole.Stop, "parar"));
            box.Children.Add(MakeButton("Bajar", BtnRole.Soft, "cerrar", "ic_chevron_down"));
            card.Children.Add(box);
            Pad.Children.Add(Card(card));
            AddPulseSlider();
        }

        BuildProg();
        if (_proto == 9 && !string.IsNullOrEmpty(_serialHex)) BuildIoSync();
    }

    // ───── Cabecera descriptiva del tipo de mando (icono + título + marca). ─────
    Grid BuildHeaderRow()
    {
        var (title, subtitle) = HeaderText();
        var iconBase = _isGroup ? "ic_grupo" : RemoteIcons.BaseFor(_remoteId, _kind);
        var iconPng = ProtoPalette.IsDark() ? iconBase + "_dark.png" : iconBase + ".png";

        var square = new Border
        {
            WidthRequest = 44, HeightRequest = 44, StrokeThickness = 0,
            BackgroundColor = Mix(Res("AppAccent", "#B94054"), Res("AppCardBg", "#FFFCFA"), 0.84),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            VerticalOptions = LayoutOptions.Center,
            Content = new Image { Source = iconPng, WidthRequest = 24, HeightRequest = 24, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center }
        };

        var texts = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        texts.Children.Add(new Label { Text = title, FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Res("AppText", "#1F2430") });
        texts.Children.Add(new Label { Text = subtitle, FontSize = 12, TextColor = Res("AppMuted", "#686470") });

        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12
        };
        grid.Add(square, 0, 0);
        grid.Add(texts, 1, 0);
        if (!_isGroup)
        {
            var badge = BrandBadge();
            if (badge != null) grid.Add(badge, 2, 0);
        }
        return grid;
    }

    (string title, string subtitle) HeaderText()
    {
        if (_isGroup) return ("Control de grupo", "Varios mandos a la vez");
        if (_kind == 1) return ("Control por pulso", "Mando de garaje");
        if (_kind == 2 || _kind == 3 || _kind == 4) return ("Control por posición", "Apertura y orientación");
        return ("Control manual", "Subir, parar y bajar");
    }

    Border? BrandBadge()
    {
        var name = ProtoNames.Of(_proto);
        if (string.IsNullOrWhiteSpace(name)) return null;
        return new Border
        {
            Padding = new Thickness(9, 3), StrokeThickness = 0,
            BackgroundColor = ProtoPalette.BgOf(_proto),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(9) },
            VerticalOptions = LayoutOptions.Start,
            Content = new Label { Text = name, FontSize = 11, FontAttributes = FontAttributes.Bold, TextColor = ProtoPalette.TextOf(_proto) }
        };
    }

    // kinds 2/3/4: Posición y Orientación en el cuerpo de la tarjeta. El slider va en % ABIERTA
    // y el contrato en % CERRADA -> se manda 100 - valor. La orden sale al SOLTAR (DragCompleted).
    // kind 3 (orientable): mover altura resetea la orientación y orientar baja la posición a ~5%.
    // kind 4 (apilable): posición y orientación son independientes.
    View BuildSlidersBody()
    {
        bool stack = _kind == 4;
        var accent = Res("AppAccent", "#B94054");
        var track = Res("AppRowBg", "#F2EDEB");
        var body = new VerticalStackLayout { Spacing = 6 };

        // Posición
        var posHead = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        posHead.Add(new Label { Text = "Posición", FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Res("AppText", "#1F2430"), VerticalOptions = LayoutOptions.Center }, 0, 0);
        var posPct = new Label { Text = $"{(_pos >= 0 ? 100 - _pos : 100)} %", FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = accent, HorizontalOptions = LayoutOptions.End };
        posHead.Add(posPct, 1, 0);

        var posSlider = new Slider { Minimum = 0, Maximum = 100, Value = (_pos >= 0 ? 100 - _pos : 100), MinimumTrackColor = accent, ThumbColor = accent, MaximumTrackColor = track };
        _posSlider = posSlider;
        posSlider.ValueChanged += (_, e) => posPct.Text = $"{(int)e.NewValue} %";

        var posEnds = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        posEnds.Add(new Label { Text = "Cerrada", FontSize = 11, TextColor = Res("AppMuted", "#686470") }, 0, 0);
        posEnds.Add(new Label { Text = "Abierta", FontSize = 11, TextColor = Res("AppMuted", "#686470"), HorizontalOptions = LayoutOptions.End }, 1, 0);

        body.Children.Add(posHead);
        body.Children.Add(posSlider);
        body.Children.Add(posEnds);

        Slider? tiltSlider = null;
        if (_kind == 3 || _kind == 4)
        {
            var tHead = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, Margin = new Thickness(0, 14, 0, 0) };
            tHead.Add(new Label { Text = "Orientación", FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Res("AppText", "#1F2430"), VerticalOptions = LayoutOptions.Center }, 0, 0);
            var tPct = new Label { Text = $"{(_tilt >= 0 ? 100 - _tilt : 0)} %", FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = accent, HorizontalOptions = LayoutOptions.End };
            tHead.Add(tPct, 1, 0);

            tiltSlider = new Slider { Minimum = 0, Maximum = 100, Value = (_tilt >= 0 ? 100 - _tilt : 0), MinimumTrackColor = accent, ThumbColor = accent, MaximumTrackColor = track };
            _tiltSlider = tiltSlider;
            tiltSlider.ValueChanged += (_, e) => tPct.Text = $"{(int)e.NewValue} %";
            tiltSlider.DragCompleted += async (_, _) =>
            {
                await Send("orientar", 100 - (int)tiltSlider.Value);
                if (!stack) posSlider.Value = 5;   // orientar baja la persiana a ~5% (solo orientable)
            };

            var tEnds = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
            tEnds.Add(new Label { Text = "0 %", FontSize = 11, TextColor = Res("AppMuted", "#686470") }, 0, 0);
            tEnds.Add(new Label { Text = "100 %", FontSize = 11, TextColor = Res("AppMuted", "#686470"), HorizontalOptions = LayoutOptions.End }, 1, 0);

            body.Children.Add(tHead);
            body.Children.Add(tiltSlider);
            body.Children.Add(tEnds);
        }

        posSlider.DragCompleted += async (_, _) =>
        {
            await Send("posicion", 100 - (int)posSlider.Value);
            if (!stack && tiltSlider != null) tiltSlider.Value = 0;   // mover altura deshace la orientación
        };

        return body;
    }

    // Parar (oscuro) y, debajo, Leer posición (radio) si el cover lo soporta. Van FUERA de la
    // tarjeta para quedar siempre a mano aunque la persiana tenga dos sliders.
    void AddStopAndRead()
    {
        var (sbg, sfg) = RoleColors(BtnRole.Stop);
        var stop = new Button { Text = "■  Parar", HeightRequest = 60, FontSize = 18, FontAttributes = FontAttributes.Bold, CornerRadius = 14, BackgroundColor = sbg, TextColor = sfg, Margin = new Thickness(0, 12, 0, 0) };
        stop.Clicked += async (_, _) => { FlashButton(stop, sbg, sfg); await Send("parar"); };
        Pad.Children.Add(stop);

        if (_canReadPos)
        {
            var rp = GhostButton("Leer posición (radio)");
            rp.Clicked += async (_, _) => await ReadPos();
            Pad.Children.Add(rp);
        }
    }

    Border Separator() => new Border
    {
        HeightRequest = 1, BackgroundColor = Res("AppCardBorder", "#ECE4E0"),
        StrokeThickness = 0, Margin = new Thickness(0, 2, 0, 2)
    };

    async Task ReadPos()
    {
        try
        {
            var r = await _hub.RefreshCoverAsync(_coverUid);
            if (r is null) { Status.Text = "Sin respuesta del hub."; return; }
            if (!r.Ok) { Status.Text = $"No se pudo leer: {r.Msg}"; return; }
            _pos = r.Pos; _tilt = r.Tilt;
            PaintPosLabel();
            if (_posSlider != null && r.Pos >= 0) _posSlider.Value = 100 - r.Pos;
            if (_tiltSlider != null && r.Tilt >= 0) _tiltSlider.Value = 100 - r.Tilt;
            Status.Text = "";   // el valor queda reflejado en los sliders
            if (_proto == 14 && _ddStatus != null) await RefreshDdAct(_ddStatus);   // flags recién leídos
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }

    // item 1: tiempo de pulsación. El hub aplica el tiempo a abrir/cerrar/parar (0-10 s).
    // Solo donde hay botones que mantener; se ocultará para cliente.
    void AddPulseSlider()
    {
        var accent = Res("AppAccent", "#B94054");
        var card = new VerticalStackLayout { Spacing = 6 };
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        head.Add(new Label { Text = "Tiempo de pulsación", FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Res("AppText", "#1F2430"), VerticalOptions = LayoutOptions.Center }, 0, 0);
        var val = new Label { Text = "0 s", FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = accent, HorizontalOptions = LayoutOptions.End };
        head.Add(val, 1, 0);
        var sl = new Slider { Minimum = 0, Maximum = 10, Value = 0, MinimumTrackColor = accent, ThumbColor = accent, MaximumTrackColor = Res("AppRowBg", "#F2EDEB") };
        sl.ValueChanged += (_, e) => { _secs = (int)e.NewValue; val.Text = $"{_secs} s"; };
        card.Children.Add(head);
        card.Children.Add(sl);
        card.Children.Add(new Label { Text = "0 s = pulsación corta · más tiempo = orden mantenida", FontSize = 11, TextColor = Res("AppMuted", "#686470") });
        Pad.Children.Add(Card(card));
    }

    // ───── Programación por protocolo (instalador; como la web, por mando guardado). ─────
    // Va por /api/remotes/tx (no por el contrato). Se ocultará en la versión de cliente.
    void BuildProg()
    {
        var box = new VerticalStackLayout { IsVisible = false, Spacing = 2, Margin = new Thickness(0, 10, 0, 0) };
        string hint = "";
        switch (_proto)
        {
            case 0:  // Somfy RTS
                AddProgBtn(box, "Programar", "updown", rep: 20);
                AddProgBtn(box, "Final alto", "stopdown");
                AddProgBtn(box, "Final bajo", "stopup");
                AddProgBtn(box, "Grabar", "prog");
                AddProgBtn(box, "Borrar motor", "prog", rep: 100, danger: true,
                    confirm: "¿Borrar el motor? Elimina los mandos guardados en el motor.");
                hint = "Pon el motor en aprendizaje antes de grabar.";
                break;
            case 1:  // Nice FloR-S
                AddProgBtn(box, "■+▼", "stopdown", timed: true);
                AddProgBtn(box, "■+▲", "prog", timed: true);
                AddProgBtn(box, "▲+▼", "updown", timed: true);
                foreach (var m in FlorsMacros) AddMacroBtn(box, m);
                hint = "Combos: manténlos con el slider de tiempo. Cada macro mantiene botones y el motor confirma con movimientos.";
                break;
            case 2:  // Enjoy
                foreach (var m in EnjoyMacros) AddMacroBtn(box, m);
                hint = "Cada paso son pulsaciones de PROG (P3). Entra el motor en aprendizaje (corriente o botón rojo) antes de enrolar.";
                break;
            case 5:  // Came
            case 6:  // AOK
                AddProgBtn(box, "PROG", "prog", timed: true);
                hint = "Pon el motor en aprendizaje y pulsa PROG para que aprenda este mando.";
                break;
            case 7:  // Cherubini
                AddProgBtn(box, "STOP largo (60x)", "stop", rep: 60);
                AddProgBtn(box, "■+▲", "stopup", timed: true);
                AddProgBtn(box, "■+▼", "stopdown", timed: true);
                AddProgBtn(box, "▲+▼", "updown", timed: true);
                hint = "Enrolar mando = ■+▲ mantenido con el motor en aprendizaje. STOP largo = 60 tramas (imita el mando mantenido ~6 s).";
                break;
            case 8:  // BFT
                AddProgBtn(box, "Programar", "prog", rep: 10);
                hint = "Pon el cuadro en aprendizaje y pulsa Programar.";
                break;
            case 14:  // DD (Eurotronic KIK): Sincronizar (motor bidireccional) + P2 suelto
                AddDdSync(box);
                AddDdCal(box);
                AddProgBtn(box, "PROG (P2)", "prog");
                foreach (var m in DdMacros) AddDdMacroBtn(box, m);
                hint = "PROG emite un P2 de este mando, como el botón del mando real. Las macros necesitan el mando asociado (Asociar BiDi): el motor confirma cada paso con un meneo.";
                break;
            case 9:  // Somfy io (868): emparejado 1W. Va por /api/remotes/tx -> io_prog_saved_api.
                if (_kind == 1)  // Keygo (garaje/cancela): una sola secuencia
                {
                    AddProgBtn(box, "Prog", "prog_corto");
                    hint = "Pon el motor en aprendizaje (pulsación corta de su botón PROG, LED fijo) y pulsa Prog. Tarda ~2 s.";
                }
                else if (_kind == 2 || _kind == 3 || _kind == 4)
                {
                    AddProgBtn(box, "Prog", "prog_corto");
                    AddProgBtn(box, "Prog largo", "prog_largo");
                    AddProgBtn(box, "■ Stop largo · guarda MY", "stop_largo");
                    hint = "Prog: graba este mando (motor en aprendizaje). Prog largo: el motor acepta el próximo mando. Stop largo: guarda la posición actual como MY (llévala antes con el slider).";
                }
                else  // persiana io normal (kind 0)
                {
                    AddProgBtn(box, "Prog", "prog_corto");
                    AddProgBtn(box, "Prog largo", "prog_largo");
                    AddProgBtn(box, "■ Stop largo · guarda MY", "stop_largo");
                    AddProgBtn(box, "▲+▼", "updown");
                    AddProgBtn(box, "▲+▼ largo", "updown_largo");
                    AddProgBtn(box, "■+▲", "stopup");
                    AddProgBtn(box, "■+▼", "stopdown");
                    hint = "Prog/Prog largo: grabar mando. Stop largo: guarda MY. ▲+▼: emparejar como 1er mando de un motor virgen. ▲+▼ largo: modificar finales de carrera. ■+▲ / ■+▼: guardar final superior / inferior.";
                }
                break;
            default:
                return;  // proto sin panel de programación (Ditec/V2/Gol4/HCS101/MIK/DC/DD)
        }
        if (hint.Length > 0)
            box.Children.Add(new Label { Text = hint, FontSize = 11, TextColor = Res("AppMuted", "#686470"), Margin = new Thickness(0, 4, 0, 0) });

        EnsureAdvancedHeader();
        var toggle = AdvancedToggle("Programación", box);
        Pad.Children.Add(toggle);
        Pad.Children.Add(box);
    }

    void AddProgBtn(Layout parent, string text, string cmd, int? rep = null, bool timed = false, bool danger = false, string? confirm = null)
    {
        var (sbg, sfg) = RoleColors(BtnRole.Soft);
        var b = new Button
        {
            Text = text, HeightRequest = 52, FontSize = 15, CornerRadius = 12,
            TextColor = danger ? Colors.White : sfg,
            BackgroundColor = danger ? Color.FromArgb("#B00020") : sbg,
            Margin = new Thickness(0, 0, 0, 6)
        };
        b.Clicked += async (_, _) => await ProgTx(cmd, rep, timed, confirm);
        parent.Children.Add(b);
    }

    async Task ProgTx(string cmd, int? rep, bool timed, string? confirm)
    {
        if (confirm != null && !await DisplayAlert("Confirmar", confirm, "Sí", "No")) return;
        try
        {
            // Como la web: con el slider >0 manda por tiempo; si no, por repeticiones.
            int? secs = (timed && _secs > 0) ? _secs : (int?)null;
            int? r    = (timed && _secs > 0) ? (int?)null : rep;
            Status.Text = await _hub.TxAsync(_remoteId, cmd, rep: r, secs: secs);
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }

    void AddMacroBtn(Layout parent, ProgMacro m)
    {
        bool dgr = m.Confirm != null;
        var (sbg, sfg) = RoleColors(BtnRole.Soft);
        var b = new Button
        {
            Text = m.Label + (m.Note != null ? " · " + m.Note : ""),
            HeightRequest = 52, FontSize = 14, CornerRadius = 12,
            TextColor = dgr ? Colors.White : sfg,
            BackgroundColor = dgr ? Color.FromArgb("#B00020") : sbg,
            Margin = new Thickness(0, 0, 0, 6)
        };
        b.Clicked += async (_, _) => await RunMacro(m);
        parent.Children.Add(b);
    }

    // Como runMacro de la web: opt 'hold' = una pulsación mantenida n s; si no, n pulsaciones
    // discretas (rolling+1 cada una), 'holdlast' mantiene la última ~4 s. El hub retiene la
    // respuesta HTTP durante cada emisión, así que el await ya pacea los pasos.
    async Task RunMacro(ProgMacro m)
    {
        if (m.Confirm != null && !await DisplayAlert("Confirmar", m.Confirm, "Sí", "No")) return;
        Status.Text = $"Programando: {m.Label}…";
        try
        {
            foreach (var s in m.Steps)
            {
                if (s.Opt == "hold")
                {
                    await _hub.TxAsync(_remoteId, s.Cmd, secs: s.N);
                    await Task.Delay(700);
                }
                else
                {
                    for (int i = 0; i < s.N; i++)
                    {
                        bool holdLast = s.Opt == "holdlast" && i == s.N - 1;
                        if (holdLast) await _hub.TxAsync(_remoteId, s.Cmd, secs: 4);
                        else          await _hub.TxAsync(_remoteId, s.Cmd, rep: 2);
                        await Task.Delay(holdLast ? 250 : 160);
                    }
                }
            }
            Status.Text = $"OK: {m.Label}";
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }

    // ───── DD (Eurotronic KIK): macros del manual. Cada paso = toque (HoldS 0) o pulsación
    // MANTENIDA HoldS segundos, y luego WaitMs de pausa. Combos: updown = ▲+▼, stopup = ▲+■,
    // stopdown = ▼+■. El hub retiene la respuesta mientras emite, así que el await ya pacea. ─────
    record DdStep(string Cmd, int HoldS = 0, int WaitMs = 0);
    record DdMacro(string Label, DdStep[] Steps, string? Confirm = null);

    static readonly DdMacro[] DdMacros =
    {
        new("Cambio de dirección", new DdStep[]{ new("updown", 6) }),
        new("Memorizar bajada", new DdStep[]{ new("stopdown", 3) }),
        new("Memorizar subida", new DdStep[]{ new("stopup", 3) }),
        new("Movimiento por impulsos", new DdStep[]{ new("prog", 0, 2000), new("up", 0, 2000), new("down", 4) }),
        new("Eliminar finales de carrera", new DdStep[]{ new("prog", 0, 2000), new("down", 0, 2000), new("prog") },
            Confirm: "¿Eliminar los finales de carrera del motor? Habrá que volver a calibrar."),
        new("Eliminar mandos", new DdStep[]{ new("prog", 0, 2000), new("stop", 0, 2000), new("prog") },
            Confirm: "¿Eliminar TODOS los mandos del motor? Habrá que volver a asociar."),
        new("Reset de fábrica", new DdStep[]{ new("prog", 9) },
            Confirm: "¿RESET DE FÁBRICA? Borra mandos, finales de carrera y ajustes del motor."),
    };

    void AddDdMacroBtn(Layout parent, DdMacro m)
    {
        bool dgr = m.Confirm != null;
        var (sbg, sfg) = RoleColors(BtnRole.Soft);
        var b = new Button
        {
            Text = m.Label, HeightRequest = 52, FontSize = 14, CornerRadius = 12,
            TextColor = dgr ? Colors.White : sfg,
            BackgroundColor = dgr ? Color.FromArgb("#B00020") : sbg,
            Margin = new Thickness(0, 0, 0, 6)
        };
        b.Clicked += async (_, _) =>
        {
            if (m.Confirm != null && !await DisplayAlert("Confirmar", m.Confirm, "Sí", "No")) return;
            b.IsEnabled = false;
            try
            {
                for (int i = 0; i < m.Steps.Length; i++)
                {
                    var s = m.Steps[i];
                    Status.Text = $"{m.Label}: paso {i + 1}/{m.Steps.Length}…";
                    await _hub.TxAsync(_remoteId, s.Cmd, secs: s.HoldS > 0 ? s.HoldS : (int?)null);
                    if (s.WaitMs > 0) await Task.Delay(s.WaitMs);
                }
                Status.Text = $"OK: {m.Label}";
            }
            catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
            finally { b.IsEnabled = true; }
        };
        parent.Children.Add(b);
    }

    record ProgStep(string Cmd, int N, string? Opt = null);
    record ProgMacro(string Label, ProgStep[] Steps, string? Note = null, string? Confirm = null);

    // ENJOY_MACROS (secuencias del manual: pulsaciones de PROG P3).
    static readonly ProgMacro[] EnjoyMacros =
    {
        new("Enrolar mando nuevo", new ProgStep[]{ new("prog", 1), new("stop", 1) }, Note: "motor en aprendizaje"),
        new("PROG suelto (×1)", new ProgStep[]{ new("prog", 1) }),
        new("Fin de carrera ALTO", new ProgStep[]{ new("prog", 1), new("up", 1), new("stop", 1) }),
        new("Fin de carrera BAJO", new ProgStep[]{ new("prog", 1), new("down", 1), new("stop", 1) }),
        new("Cancelar FC alto", new ProgStep[]{ new("prog", 3), new("up", 1), new("stop", 1) }),
        new("Cancelar FC bajo", new ProgStep[]{ new("prog", 3), new("down", 1), new("stop", 1) }),
        new("Invertir giro", new ProgStep[]{ new("prog", 6), new("down", 1), new("stop", 1) }),
        new("Confort: memorizar", new ProgStep[]{ new("stop", 4) }),
        new("Obstáculos ON", new ProgStep[]{ new("prog", 5), new("up", 1), new("stop", 1) }),
        new("Obstáculos OFF", new ProgStep[]{ new("prog", 5), new("down", 1), new("stop", 1) }),
        new("Tilt ON", new ProgStep[]{ new("prog", 2), new("up", 1), new("stop", 1) }),
        new("Tilt OFF", new ProgStep[]{ new("prog", 2), new("down", 1), new("stop", 1) }),
        new("Borrar ESTE mando", new ProgStep[]{ new("prog", 6), new("up", 1), new("stop", 1) }, Confirm: "¿Borrar este mando del motor?"),
        new("RESET total motor", new ProgStep[]{ new("prog", 7, "holdlast"), new("stop", 1) }, Confirm: "¿RESET TOTAL? Borra TODOS los mandos del motor."),
    };

    // FLORS_MACROS (Nice Era Mat A: cada paso = pulsación MANTENIDA hasta que el motor se mueve).
    static readonly ProgMacro[] FlorsMacros =
    {
        new("Memorizar 1er emisor", new ProgStep[]{ new("stop", 6, "hold") }, Note: "corta y da corriente antes"),
        new("Grabar FC alto", new ProgStep[]{ new("stop", 6, "hold"), new("stop", 8, "hold"), new("up", 6, "hold"), new("stop", 6, "hold") }, Note: "pon la persiana en la posición antes"),
        new("Grabar FC bajo", new ProgStep[]{ new("stop", 6, "hold"), new("stop", 8, "hold"), new("down", 6, "hold"), new("stop", 6, "hold") }, Note: "pon la persiana en la posición antes"),
        new("Borrar mandos", new ProgStep[]{ new("stop", 6, "hold"), new("up", 8, "hold"), new("stop", 8, "hold"), new("down", 8, "hold") }, Note: "luego espera sin pulsar (~5 mov)", Confirm: "¿Borrar TODOS los mandos del motor?"),
        new("Borrar finales de carrera", new ProgStep[]{ new("stop", 6, "hold"), new("up", 8, "hold"), new("stop", 8, "hold"), new("down", 8, "hold"), new("stop", 9, "hold") }, Confirm: "¿Borrar los DOS finales de carrera del motor?"),
        new("Borrado total", new ProgStep[]{ new("stop", 6, "hold"), new("up", 8, "hold"), new("stop", 8, "hold"), new("down", 8, "hold"), new("updown", 9, "hold") }, Confirm: "¿BORRADO TOTAL? Borra mandos Y finales de carrera del motor."),
    };

    // ───── io: Sincronización de posición (asociar el actuador al mando). Va por SERIAL. ─────
    void BuildIoSync()
    {
        var box = new VerticalStackLayout { IsVisible = false, Spacing = 8, Margin = new Thickness(0, 10, 0, 0) };
        var status = new Label { Text = "…", FontSize = 12, TextColor = Res("AppMuted", "#686470") };

        bool loading = true;   // evita disparar el POST mientras cargamos el valor inicial
        var leerSwitch = new Switch();
        leerSwitch.Toggled += async (_, e) =>
        {
            if (loading) return;
            try { await _hub.IoActLeerAsync(_serialHex, e.Value); }
            catch (Exception ex) { status.Text = $"Error: {ex.Message}"; }
        };
        var leerRow = new HorizontalStackLayout { Spacing = 10 };
        leerRow.Children.Add(leerSwitch);
        leerRow.Children.Add(new Label { Text = "Leer posición al abrir", FontSize = 14, VerticalOptions = LayoutOptions.Center });

        var sync = new Button {
            Text = "Sincronizar (asociar persiana)", HeightRequest = 52, FontSize = 15,
            CornerRadius = 12, TextColor = Colors.White, BackgroundColor = Res("AppAccent", "#B94054")
        };
        sync.Clicked += async (_, _) =>
        {
            // Un motor que ha tenido un maestro 2W (TaHoma/Connexoon u otro hub Somfy) no
            // responde a nuestro discover sin autenticar: ni aunque se desenrole del TaHoma
            // -> solo tras un RESET de fábrica del motor vuelve a descubrirse. Leerlo sin
            // resetear exigiría que el hub se identifique como el TaHoma (2W autenticado),
            // aún no implementado. Preguntamos antes para no lanzar un discover de 30 s que
            // no puede funcionar.
            bool tahoma = await DisplayAlert("Antes de sincronizar",
                "¿Este motor está o estuvo asociado a un TaHoma / Connexoon (u otro hub Somfy)?",
                "Sí", "No");
            if (tahoma)
            {
                await DisplayAlert("Todavía no disponible",
                    "Un motor que ha estado en un TaHoma no responde a la sincronización hasta " +
                    "que se le hace un reset de fábrica. Leer su posición sin resetearlo requiere " +
                    "que el hub se identifique como el TaHoma (2W autenticado), que todavía no " +
                    "está implementado.",
                    "Entendido");
                return;
            }

            bool ok = await DisplayAlert("Sincronizar",
                "Para asociar la persiana hay que ponerla en programación: se moverá sola unos segundos. ¿Continuar?",
                "Sí", "No");
            if (!ok) return;
            sync.IsEnabled = false;
            status.Text = "Sincronizando… (hasta ~30 s)";
            try
            {
                var r = await _hub.IoDescubrirAsync(_serialHex);
                if (r is null)                               status.Text = "Sin respuesta del hub.";
                else if (!r.Ok)                              status.Text = $"No se pudo: {r.Err}";
                else if (!string.IsNullOrEmpty(r.GuardadoDst)) status.Text = $"Asociada: actuador {r.GuardadoDst}.";
                else if (r.Encontrados > 1)                  status.Text = $"Varios actuadores ({r.Encontrados}): {r.Aviso}";
                else                                         status.Text = "No se encontró la persiana. Prueba otra vez con el motor cerca.";
            }
            catch (Exception ex) { status.Text = $"Error: {ex.Message}"; }
            finally { sync.IsEnabled = true; await RefreshIoAct(status, leerSwitch, v => loading = v); }
        };

        box.Children.Add(leerRow);
        box.Children.Add(sync);
        box.Children.Add(status);

        EnsureAdvancedHeader();
        var toggle = AdvancedToggle("Sincronización de posición", box);
        Pad.Children.Add(toggle);
        Pad.Children.Add(box);

        _ = RefreshIoAct(status, leerSwitch, v => loading = v);
    }

    async Task RefreshIoAct(Label status, Switch leerSwitch, Action<bool> setLoading)
    {
        setLoading(true);
        try
        {
            var a = await _hub.IoActAsync(_serialHex);
            if (a is not null)
            {
                leerSwitch.IsToggled = a.Leer;
                status.Text = a.Tiene
                    ? $"Persiana asociada: {a.Dst}"
                        + (a.Leido && a.Posicion >= 0 ? $" · última {100 - a.Posicion}% abierta" + (a.HaceS >= 0 ? $" (hace {a.HaceS}s)" : "") : "")
                    : "Sin persiana asociada. Pulsa Sincronizar para buscarla.";
            }
        }
        catch (Exception ex) { status.Text = $"Error: {ex.Message}"; }
        finally { setLoading(false); }
    }

    // ───── DD (Eurotronic KIK): Sincronizar = asociar el motor al hub (posición, calibrar). ─────
    // El motor se pone en programación con P2 + P2 desde un mando YA emparejado y el hub manda el
    // último P2: el motor contesta con su ID y el hub lo guarda (ddact). Las instrucciones van ANTES
    // del botón y no hay diálogo después: la ventana del motor se cierra pronto (el hub reintenta
    // ~5 s para no depender del instante exacto).
    void AddDdSync(Layout parent)
    {
        var steps = new Label
        {
            Text = "1. Pulsa P2 dos veces en un mando ya emparejado (el motor se mueve cada vez).\n" +
                   "2. Enseguida, pulsa Asociar BiDi y espera (unos 10 s: el motor se moverá varias veces).",
            FontSize = 13, TextColor = Res("AppText", "#1F2430"), Margin = new Thickness(0, 0, 0, 4)
        };
        var status = new Label { Text = "…", FontSize = 12, TextColor = Res("AppMuted", "#686470"), Margin = new Thickness(0, 0, 0, 8) };
        var sync = new Button
        {
            Text = "Asociar BiDi", HeightRequest = 52, FontSize = 15,
            CornerRadius = 12, TextColor = Colors.White, BackgroundColor = Res("AppAccent", "#B94054"),
            Margin = new Thickness(0, 0, 0, 6)
        };
        sync.Clicked += async (_, _) =>
        {
            sync.IsEnabled = false;
            status.Text = "Asociando…";
            try
            {
                var r = await _hub.DdSincronizarAsync(_remoteId);
                if (r is null)  status.Text = "Sin respuesta del hub.";
                else if (!r.Ok) status.Text = string.IsNullOrEmpty(r.Err) ? "No se pudo asociar." : $"No se pudo: {r.Err}.";
                else
                {
                    status.Text = $"Motor asociado: {r.Motor}"
                        + (r.Leido ? $" · {100 - r.Posicion}% abierta" + (r.Calibrado ? " · calibrado" : " · necesita calibrar límites") : "");
                    if (r.Leido) { _pos = r.Posicion; if (_posSlider != null) _posSlider.Value = 100 - r.Posicion; }
                }
            }
            catch (Exception ex) { status.Text = $"Error: {ex.Message}"; }
            finally { sync.IsEnabled = true; }
        };

        parent.Children.Add(steps);
        parent.Children.Add(sync);
        parent.Children.Add(status);
        _ddStatus = status;
        _ = RefreshDdAct(status);
    }

    // ───── DD: Calibrar límites. El motor confirma la orden y hace solo arriba-abajo-arriba, lo que
    // tarde según la persiana. No se sigue: el resultado se ve en la lectura al volver a entrar. ─────
    void AddDdCal(Layout parent)
    {
        var status = new Label { Text = "", FontSize = 12, TextColor = Res("AppMuted", "#686470"), Margin = new Thickness(0, 0, 0, 8) };
        var (sbg, sfg) = RoleColors(BtnRole.Soft);
        var cal = new Button
        {
            Text = "Calibrar límites", HeightRequest = 52, FontSize = 15, CornerRadius = 12,
            TextColor = sfg, BackgroundColor = sbg, Margin = new Thickness(0, 0, 0, 6)
        };
        cal.Clicked += async (_, _) =>
        {
            bool ok = await DisplayAlert("Calibrar límites",
                "El motor hará solo un recorrido completo: sube, baja y vuelve a subir. " +
                "No lo pares ni lo muevas con el mando mientras tanto. ¿Calibrar?", "Sí", "No");
            if (!ok) return;
            cal.IsEnabled = false;
            status.Text = "Enviando la orden…";
            try
            {
                var r = await _hub.DdCalibrarAsync(_remoteId);
                status.Text = r is null ? "Sin respuesta del hub."
                            : r.Ok      ? "Calibrando…"
                            :             $"No se pudo: {r.Err}.";
            }
            catch (Exception ex) { status.Text = $"Error: {ex.Message}"; }
            cal.IsEnabled = true;
        };
        parent.Children.Add(cal);
        parent.Children.Add(status);
    }

    async Task RefreshDdAct(Label status)
    {
        try
        {
            var a = await _hub.DdActAsync(_remoteId);
            if (a is null || !a.Ok) { status.Text = a?.Err ?? ""; return; }
            status.Text = a.Tiene
                ? $"Motor asociado: {a.Motor}"
                    + (a.Leido ? $" · última {100 - a.Posicion}% abierta" + (a.HaceS >= 0 ? $" (hace {a.HaceS}s)" : "")
                               + (a.Calibrado ? " · calibrado" : " · necesita calibrar límites") : "")
                : "Sin motor asociado: pulsa Asociar BiDi para poder leer la posición y calibrar.";
        }
        catch (Exception ex) { status.Text = $"Error: {ex.Message}"; }
    }

    // ───── Helpers visuales RFNexus ─────
    enum BtnRole { Primary, Soft, Stop }

    Button MakeButton(string text, BtnRole role, string cmd, string? chevron = null)
    {
        var (bg, fg) = RoleColors(role);
        var b = new Button
        {
            Text = text,
            HeightRequest = role == BtnRole.Primary ? 84 : role == BtnRole.Soft ? 60 : 64,
            FontSize = role == BtnRole.Primary ? 20 : 18,
            FontAttributes = FontAttributes.Bold,
            CornerRadius = 14,
            BackgroundColor = bg,
            TextColor = fg
        };
        if (chevron != null)
            b.SetAppTheme(Button.ImageSourceProperty, (ImageSource)(chevron + ".png"), (ImageSource)(chevron + "_dark.png"));
        b.Clicked += async (_, _) => { FlashButton(b, bg, fg); await Send(cmd); };
        return b;
    }

    (Color bg, Color fg) RoleColors(BtnRole r)
    {
        var accent = Res("AppAccent", "#B94054");
        switch (r)
        {
            case BtnRole.Primary:
                return (accent, Colors.White);
            case BtnRole.Stop:
                return (ProtoPalette.IsDark() ? Color.FromArgb("#3C4152") : Color.FromArgb("#2A2E3A"), Colors.White);
            default: // Soft
                return (Mix(accent, Res("AppCardBg", "#FFFCFA"), 0.86), Res("AppTabActive", "#B94054"));
        }
    }

    Button GhostButton(string text) => new Button
    {
        Text = text, HeightRequest = 52, FontSize = 15, FontAttributes = FontAttributes.Bold,
        CornerRadius = 14, BackgroundColor = Res("AppCardBg", "#FFFCFA"), TextColor = Res("AppTabActive", "#B94054"),
        BorderColor = Res("AppCardBorder", "#ECE4E0"), BorderWidth = 1, Margin = new Thickness(0, 10, 0, 0)
    };

    Border Card(View content) => new Border
    {
        Padding = 14, StrokeThickness = 1, Stroke = Res("AppCardBorder", "#ECE4E0"),
        BackgroundColor = Res("AppCardBg", "#FFFCFA"),
        StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) },
        Content = content
    };

    void EnsureAdvancedHeader()
    {
        if (_advShown) return;
        _advShown = true;
        Pad.Children.Add(new Label { Text = "Opciones avanzadas", FontSize = 12, FontAttributes = FontAttributes.Bold, TextColor = Res("AppMuted", "#686470"), Margin = new Thickness(2, 16, 0, 0) });
    }

    Button AdvancedToggle(string label, VerticalStackLayout box)
    {
        var toggle = new Button
        {
            Text = label + "  ⌄", HeightRequest = 50, FontSize = 15, FontAttributes = FontAttributes.Bold,
            CornerRadius = 12, BackgroundColor = Res("AppCardBg", "#FFFCFA"), TextColor = Res("AppText", "#1F2430"),
            BorderColor = Res("AppCardBorder", "#ECE4E0"), BorderWidth = 1
        };
        toggle.Clicked += (_, _) =>
        {
            box.IsVisible = !box.IsVisible;
            toggle.Text = box.IsVisible ? label + "  ⌃" : label + "  ⌄";
        };
        return toggle;
    }

    async void FlashButton(Button b, Color baseBg, Color baseFg)
    {
        var accent = Res("AppAccent", "#B94054");
        b.BackgroundColor = accent;
        b.TextColor = Colors.White;
        await Task.Delay(150);
        b.BackgroundColor = baseBg;
        b.TextColor = baseFg;
    }

    static Color Res(string key, string fallback) =>
        Application.Current?.Resources.TryGetValue(key, out var v) == true && v is Color c ? c : Color.FromArgb(fallback);

    static Color Mix(Color a, Color b, double t) => new Color(
        (float)(a.Red   + (b.Red   - a.Red)   * t),
        (float)(a.Green + (b.Green - a.Green) * t),
        (float)(a.Blue  + (b.Blue  - a.Blue)  * t));

    async Task Send(string cmd)
    {
        if (_isGroup)
        {
            string g = cmd == "abrir" ? "up" : cmd == "cerrar" ? "down" : cmd == "pulsar" ? "pulse" : "stop";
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
            // La orden va encolada: se vuelve a mirar el estado del cover (sin radio) cuando el hub
            // ya la ha emitido. Tras un stop, más tarde: el hub lee la posición real al motor.
            if (_posLabel != null) _ = RefreshPosAfter(cmd == "parar" ? 2500 : 800);
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }

    void PaintPosLabel()
    {
        if (_posLabel == null) return;
        _posLabel.Text = _pos >= 0 ? $"{100 - _pos}% abierta" : "Posición desconocida";
    }

    async Task RefreshPosAfter(int ms)
    {
        try
        {
            await Task.Delay(ms);
            var covers = await _hub.GetCoversAsync();
            var c = covers?.Covers?.FirstOrDefault(x => x.Id == _remoteId);
            if (c is null || c.Pos < 0) return;
            _pos = c.Pos;
            PaintPosLabel();
        }
        catch { }   // es solo un refresco de la etiqueta; el push F3 la corrige igual
    }

    async Task Send(string cmd, int valor)
    {
        if (!_isCover) { Status.Text = "Sin cover: envío pendiente (/tx local)."; return; }
        try { Status.Text = await _hub.CoverCmdAsync(_coverUid, cmd, valor); }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }
}
