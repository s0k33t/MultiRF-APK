using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui.Controls.Shapes;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>
/// Editor de reglas. Calca app-rules-edit.js del web: disparadores (var/sensor, hora,
/// astro, mando), condición (un grupo Y + ventana horaria), acciones THEN/ELSE,
/// días + simulación de presencia (solo con disparador horario) y prioridad
/// Normal/Alta/Alta·seguridad. Construye la query indexada y la manda a POST /api/rules.
/// Pantalla en C# puro: se reconstruye entera (Build) en los cambios estructurales;
/// los campos de valor escriben directo en el borrador por sus handlers.
/// </summary>
[QueryProperty(nameof(RuleId), "id")]
public class RuleEditPage : ContentPage
{
    // enums espejo de rules.h
    const int SRC_SIGNAL = 0, SRC_VAR = 1, SRC_CLOCK = 2, SRC_ASTRO = 3, SRC_REMOTE = 4;
    const int OP_GT = 0, OP_LT = 1, OP_TO_ON = 2, OP_TO_OFF = 3, OP_IS_ON = 4, OP_IS_OFF = 5, OP_AT = 6, OP_WINDOW = 7;
    const int ACT_REMOTE = 0, ACT_GROUP = 1, ACT_VAR = 2;
    const int BTN_ANY = 255;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static readonly Color CardBg = Color.FromArgb("#FFFFFF");
    static readonly Color RowBg = Color.FromArgb("#EEF1F5");
    static readonly Color Line = Color.FromArgb("#E3E7EC");
    static readonly Color Muted = Color.FromArgb("#6B7280");
    static readonly Color Text = Color.FromArgb("#1F2430");
    static readonly Color PageBg = Color.FromArgb("#F2F4F7");
    static readonly Color Accent = Color.FromArgb("#2563EB");
    static readonly Color Blue = Color.FromArgb("#2563EB");

    readonly HubClient _hub;

    // catálogos
    List<VarDto> _vars = new();
    List<SignalDto> _signals = new();
    List<RemoteDto> _remotes = new();
    List<GroupDto> _groups = new();
    int? _orto, _ocaso;   // minutos del día

    string? _idParam;
    bool _loaded, _building;
    Draft _d = new();

    readonly VerticalStackLayout _root;

    public string? RuleId { set => _idParam = value; }

    public RuleEditPage(HubClient hub)
    {
        _hub = hub;
        Title = "Regla";
        BackgroundColor = PageBg;
        _root = new VerticalStackLayout { Padding = 14, Spacing = 12 };
        Content = new ScrollView { Content = _root };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded) return;
        _loaded = true;

        try
        {
            var vars = _hub.GetVarsAsync();
            var sigs = _hub.GetSignalsAsync();
            var rems = _hub.GetRemotesAsync();
            var grps = _hub.GetGroupsAsync();
            var time = _hub.GetTimeAsync();
            await Task.WhenAll(vars, sigs, rems, grps, time);
            _vars = vars.Result; _signals = sigs.Result; _remotes = rems.Result; _groups = grps.Result;
            _orto = HhmmToMin(time.Result?.Orto); _ocaso = HhmmToMin(time.Result?.Ocaso);
        }
        catch (Exception ex)
        {
            await DisplayAlert("Sin conexión", $"No se pudieron cargar los catálogos.\n{ex.Message}", "OK");
        }

        if (int.TryParse(_idParam, out var id) && id > 0) await LoadRule(id);
        else NewRule();

        Build();
    }

    void NewRule()
    {
        _d = new Draft { Name = "Nueva regla", Days = 0x7F, Sec = 900 };
        Title = "Nueva regla";
    }

    async Task LoadRule(int id)
    {
        try
        {
            var rules = await _hub.GetRulesAsync();
            var r = rules.FirstOrDefault(x => x.Id == id);
            if (r == null) { NewRule(); return; }
            _d = new Draft
            {
                Id = r.Id,
                Name = r.Name,
                Activa = r.Activa != 0 ? 1 : 0,
                Prio = r.Prio > 0 ? 1 : 0,
                Seg = r.Seg != 0 ? 1 : 0,
                Drop = r.Drop != 0 ? 1 : 0,
                Days = (r.Days & 0x7F) == 0 ? 0x7F : (r.Days & 0x7F),
                Jitter = r.Jit,
                Pres = r.Jit > 0,
                Sec = r.Sec,
            };
            foreach (var t in r.Trig ?? new())
                _d.Trig.Add(new TrigRow { S = t.S, O = t.O,
                    R = t.S == SRC_SIGNAL ? ((t.R & 0xFF) | (t.A << 8)) : t.R,   // señal: R = dev_id|(métrica<<8)
                    Aux = t.A, Thr = t.Thr, Hyst = t.Hyst });
            if (r.Cond != null && r.Cond.Count > 0)
                foreach (var c in r.Cond[0])
                    _d.Cond.Add(new CondRow { S = c.S, O = c.O,
                        R = c.S == SRC_SIGNAL ? ((c.R & 0xFF) | ((c.N >> 1) << 8)) : c.R,   // señal: métrica en bits altos de N
                        Thr = c.Thr, Thr2 = c.Thr2 });
            foreach (var a in r.Then ?? new())
                _d.Then.Add(new ActRow { T = a.T, R = a.R, C = a.C, V = a.V });
            foreach (var a in r.Else ?? new())
                _d.Els.Add(new ActRow { T = a.T, R = a.R, C = a.C, V = a.V });
            Title = "Editar regla";
        }
        catch { NewRule(); }
    }

    // ============================ Build ============================
    void Build()
    {
        _building = true;
        _root.Children.Clear();

        AddCard("Nombre", null, v =>
        {
            var e = new Entry { Text = _d.Name, TextColor = Text };
            e.Unfocused += (s, ev) => _d.Name = string.IsNullOrWhiteSpace(e.Text) ? "Regla" : e.Text!.Trim();
            v.Add(e);
        });

        AddCard("Disparadores (cuándo)", "Qué inicia la regla. Varios = cualquiera dispara.", v =>
        {
            foreach (var t in _d.Trig) v.Add(TrigRowView(t));
            if (_d.Trig.Count < 2) v.Add(Ghost("+ añadir disparador", () => { AddTrig(); Build(); }));
        });

        if (HasTimeTrig())
        {
            AddCard("Días y presencia", "Qué días actúa la regla.", v =>
            {
                v.Add(DayChips());
                v.Add(SwitchRow("Simulación de presencia", _d.Pres, val =>
                {
                    _d.Pres = val;
                    if (_d.Pres && _d.Jitter < 1) _d.Jitter = 10;
                }, rebuild: true));
                v.Add(Sub("Añade un margen aleatorio a la hora para disimular el horario programado."));
                if (_d.Pres)
                {
                    v.Add(NumEntry(_d.Jitter, "minutos", true, d => _d.Jitter = Math.Max(0, (int)d)));
                    v.Add(Sub("± min de margen."));
                }
            });
        }

        AddCard("Si se cumple (condición)", "Filtro opcional: todo debe cumplirse. Vacío = actúa siempre.", v =>
        {
            foreach (var c in _d.Cond) v.Add(CondRowView(c));
            if (_d.Cond.Count < 3) v.Add(Ghost("+ añadir condición", () => { AddCond(); Build(); }));
        });

        AddCard("Entonces (acciones)", _d.Cond.Count > 0 ? "Qué hace al dispararse y cumplirse la condición." : "Qué hace al dispararse.", v =>
        {
            foreach (var a in _d.Then) v.Add(ActRowView(a, _d.Then));
            if (_d.Then.Count < 2) v.Add(Ghost("+ añadir acción", () => { AddAct(_d.Then); Build(); }));
        });

        if (_d.Cond.Count > 0)
        {
            AddCard("Si no se cumple", "Qué hacer cuando la condición NO se cumple (opcional).", v =>
            {
                foreach (var a in _d.Els) v.Add(ActRowView(a, _d.Els));
                if (_d.Els.Count < 2) v.Add(Ghost("+ añadir acción", () => { AddAct(_d.Els); Build(); }));
            });
        }

        AddCard("Ajustes", null, v =>
        {
            int prioVal = _d.Seg == 1 ? 2 : (_d.Prio > 0 ? 1 : 0);
            v.Add(new Label { Text = "Prioridad", TextColor = Text });
            v.Add(ValuePicker(new (int, string)[] { (0, "Normal"), (1, "Alta"), (2, "Alta · seguridad") }, prioVal, pv =>
            {
                _d.Prio = pv >= 1 ? 1 : 0;
                _d.Seg = pv == 2 ? 1 : 0;
                if (_d.Seg == 1 && _d.Sec <= 0) _d.Sec = 900;
                Build();
            }));
            if (_d.Prio > 0 && _d.Seg == 0)
                v.Add(Sub("Se cuela en la cola y sale antes por RF (urgente). No impide que otra la pise después."));
            if (_d.Seg == 1)
            {
                v.Add(Sub("Una regla de seguridad retiene sus mandos: mientras su disparador siga activo, ninguna regla normal podrá moverlos."));
                v.Add(new Label { Text = "Tiempo de seguridad (min)", TextColor = Text, Margin = new Thickness(0, 8, 0, 0) });
                v.Add(NumEntry(_d.Sec / 60.0, "minutos", true, d => _d.Sec = Math.Max(0, (int)d) * 60));
                v.Add(Sub("Al desaparecer la señal sigue reteniendo este tiempo (se reinicia si vuelve). 0 = soltar al desaparecer."));
            }
            v.Add(SwitchRow("Descartar si está retenido", _d.Drop == 1, val => _d.Drop = val ? 1 : 0, rebuild: false));
            v.Add(Sub("Si el mando está retenido por una seguridad: por defecto la orden espera en cola; actívalo para descartarla."));
            v.Add(SwitchRow("Regla activa", _d.Activa == 1, val => _d.Activa = val ? 1 : 0, rebuild: false));
        });

        var save = new Button { Text = "Guardar", BackgroundColor = Blue, TextColor = Colors.White, CornerRadius = 10 };
        save.Clicked += async (s, e) => await Save();
        _root.Add(save);
        if (_d.Id > 0)
        {
            var del = new Button { Text = "Eliminar regla", BackgroundColor = Color.FromArgb("#B91C1C"), TextColor = Colors.White, CornerRadius = 10 };
            del.Clicked += async (s, e) => await DeleteRule();
            _root.Add(del);
        }
        var cancel = new Button { Text = "Cancelar", BackgroundColor = Colors.Transparent, TextColor = Muted };
        cancel.Clicked += async (s, e) => await Shell.Current.GoToAsync("..");
        _root.Add(cancel);

        _building = false;
    }

    // ============================ filas ============================
    View TrigRowView(TrigRow t)
    {
        var box = new VerticalStackLayout { Spacing = 8 };
        var head = Cols2();
        head.Add(SrcCascade(new[] { SRC_SIGNAL, SRC_REMOTE, SRC_VAR, SRC_CLOCK, SRC_ASTRO }, t.S, t.R, (s, r) =>
        {
            var oldKind = TrigKind(t);
            t.S = s; t.R = r;
            if (TrigKind(t) != oldKind) ResetTrigForKind(t);
            Build();
        }));
        var x = XButton(() => { _d.Trig.Remove(t); Build(); }); Grid.SetColumn(x, 1); head.Add(x);
        box.Add(head);

        if (t.S == SRC_CLOCK)
        {
            box.Add(TimeEntry(t.Thr, m => t.Thr = m));
        }
        else if (t.S == SRC_ASTRO)
        {
            var ampm = NewPicker(); ampm.Items.Add("Al amanecer"); ampm.Items.Add("Al atardecer");
            ampm.SelectedIndex = t.Aux == 1 ? 1 : 0;
            var mag = NumEntry(Math.Abs(t.Thr), "minutos", true, _ => { });
            var dir = NewPicker(); dir.Items.Add("después"); dir.Items.Add("antes");
            dir.SelectedIndex = t.Thr < 0 ? 1 : 0;
            var live = new Label { TextColor = Accent, FontSize = 15, HorizontalOptions = LayoutOptions.End };

            Action recompute = () =>
            {
                double m = double.TryParse((mag.Text ?? "").Replace(',', '.'), NumberStyles.Float, Inv, out var mm) ? Math.Abs(mm) : 0;
                int off = dir.SelectedIndex == 1 ? -(int)m : (int)m;
                t.Thr = off;
                int? baseMin = ampm.SelectedIndex == 1 ? _ocaso : _orto;
                live.Text = baseMin == null ? "→ --:--" : "→ " + MinToHHMM(baseMin.Value + off);
            };
            ampm.SelectedIndexChanged += (s, e) => { if (_building) return; t.Aux = ampm.SelectedIndex; recompute(); };
            mag.TextChanged += (s, e) => { if (_building) return; recompute(); };
            dir.SelectedIndexChanged += (s, e) => { if (_building) return; recompute(); };

            box.Add(ampm);
            var g = Cols2Star(); g.Add(mag); Grid.SetColumn(dir, 1); g.Add(dir); box.Add(g);
            box.Add(live);
            recompute();
        }
        else if (t.S == SRC_REMOTE)
        {
            var btns = new (int, string)[] { (BTN_ANY, "cualquier botón"), (0, "Subir"), (1, "Parar"), (2, "Bajar"), (3, "Prog") };
            box.Add(ValuePicker(btns, t.Aux, a => t.Aux = a));
            box.Add(Sub("Dispara cuando el RX oye este mando. Requiere que el RX escuche su banda (pestaña Dispositivos)."));
        }
        else
        {
            int type = SrcTypeOf(t.S, t.R);
            var ops = type == 1
                ? new (int, string)[] { (OP_GT, "es mayor que (>)"), (OP_LT, "es menor que (<)") }
                : new (int, string)[] { (OP_TO_ON, "se enciende"), (OP_TO_OFF, "se apaga") };
            if (!ops.Any(o => o.Item1 == t.O)) t.O = ops[0].Item1;
            box.Add(ValuePicker(ops, t.O, o => t.O = o));
            if (type == 1)
            {
                var g = Cols2Star();
                var thr = NumEntry(t.Thr, "umbral", false, d => t.Thr = d);
                var hys = NumEntry(t.Hyst, "histéresis", false, d => t.Hyst = d);
                g.Add(thr); Grid.SetColumn(hys, 1); g.Add(hys);
                box.Add(g);
                box.Add(Sub("Izq. umbral (valor al que dispara) · dcha. histéresis (margen para no re-disparar si oscila; 0 = sin margen)."));
            }
        }
        return RowBox(box);
    }

    View CondRowView(CondRow c)
    {
        var box = new VerticalStackLayout { Spacing = 8 };
        var head = Cols2();
        head.Add(SrcCascade(new[] { SRC_SIGNAL, SRC_VAR, SRC_CLOCK }, c.S, c.R, (s, r) =>
        {
            bool wasClock = c.S == SRC_CLOCK;
            c.S = s; c.R = r;
            bool isClock = c.S == SRC_CLOCK;
            if (isClock && !wasClock) { c.O = OP_WINDOW; c.Thr = 1320; c.Thr2 = 360; }
            else if (!isClock && wasClock) { c.Thr = 0; c.Thr2 = 0; }
            Build();
        }));
        var x = XButton(() => { _d.Cond.Remove(c); Build(); }); Grid.SetColumn(x, 1); head.Add(x);
        box.Add(head);

        if (c.S == SRC_CLOCK)
        {
            c.O = OP_WINDOW;
            var win = new HorizontalStackLayout { Spacing = 8 };
            win.Add(new Label { Text = "de", TextColor = Muted, VerticalOptions = LayoutOptions.Center });
            win.Add(TimeEntry(c.Thr, m => c.Thr = m));
            win.Add(new Label { Text = "a", TextColor = Muted, VerticalOptions = LayoutOptions.Center });
            win.Add(TimeEntry(c.Thr2, m => c.Thr2 = m));
            box.Add(win);
            box.Add(Sub("Cierta si la hora está dentro. Si 'a' < 'de', cruza medianoche (p.ej. 22:00 → 06:00)."));
        }
        else
        {
            int type = SrcTypeOf(c.S, c.R);
            var ops = type == 1
                ? new (int, string)[] { (OP_GT, "es mayor que (>)"), (OP_LT, "es menor que (<)") }
                : new (int, string)[] { (OP_IS_ON, "está ON"), (OP_IS_OFF, "está OFF") };
            if (!ops.Any(o => o.Item1 == c.O)) c.O = ops[0].Item1;
            box.Add(ValuePicker(ops, c.O, o => c.O = o));
            if (type == 1)
            {
                box.Add(NumEntry(c.Thr, "valor", false, d => c.Thr = d));
                box.Add(Sub("Valor con el que se compara. Es un filtro de nivel (se cumple mientras dure), por eso no lleva histéresis."));
            }
        }
        return RowBox(box);
    }

    View ActRowView(ActRow a, List<ActRow> list)
    {
        var box = new VerticalStackLayout { Spacing = 8 };
        var head = Cols2();
        head.Add(TgtCascade(a.T, a.R, (tt, r) =>
        {
            a.T = tt; a.R = r;
            Build();   // reconstruye el 2º picker de la cascada y la forma (cmd <-> valor)
        }));
        var x = XButton(() => { list.Remove(a); Build(); }); Grid.SetColumn(x, 1); head.Add(x);
        box.Add(head);

        if (a.T == ACT_VAR)
            box.Add(NumEntry(a.V, "valor", false, d => a.V = d));
        else
            box.Add(ValuePicker(new (int, string)[] { (0, "Subir"), (1, "Parar"), (2, "Bajar") }, a.C, cc => a.C = cc));
        return RowBox(box);
    }

    View DayChips()
    {
        var row = new HorizontalStackLayout { Spacing = 6, Margin = new Thickness(0, 4, 0, 0) };
        string[] lbl = { "L", "M", "X", "J", "V", "S", "D" };
        for (int i = 0; i < 7; i++)
        {
            int bit = i;
            bool on = ((_d.Days >> i) & 1) != 0;
            var b = new Button
            {
                Text = lbl[i],
                WidthRequest = 42,
                HeightRequest = 42,
                CornerRadius = 9,
                Padding = 0,
                BackgroundColor = on ? Blue : RowBg,
                TextColor = on ? Colors.White : Muted,
            };
            b.Clicked += (s, e) => { if (_building) return; _d.Days ^= (1 << bit); Build(); };
            row.Add(b);
        }
        return row;
    }

    // ============================ add defaults ============================
    void AddTrig()
    {
        var f = FirstSrc();
        if (f != null) { int type = SrcTypeOf(f.Value.s, f.Value.r); _d.Trig.Add(new TrigRow { S = f.Value.s, R = f.Value.r, O = type == 1 ? OP_GT : OP_TO_ON }); }
        else _d.Trig.Add(new TrigRow { S = SRC_CLOCK, O = OP_AT, R = 0, Aux = 0, Thr = 480 });   // 08:00
    }
    void AddCond()
    {
        var f = FirstSrc();
        if (f != null) { int type = SrcTypeOf(f.Value.s, f.Value.r); _d.Cond.Add(new CondRow { S = f.Value.s, R = f.Value.r, O = type == 1 ? OP_GT : OP_IS_ON }); }
        else _d.Cond.Add(new CondRow { S = SRC_CLOCK, O = OP_WINDOW, R = 0, Thr = 1320, Thr2 = 360 });   // 22:00 -> 06:00
    }
    void AddAct(List<ActRow> list)
    {
        var f = FirstTgt();
        if (f == null) { _ = DisplayAlert("Aviso", "Crea un mando, grupo o variable primero.", "OK"); return; }
        list.Add(new ActRow { T = f.Value.t, R = f.Value.r, C = 2 });
    }

    (int s, int r)? FirstSrc()
    {
        if (_vars.Count > 0) return (SRC_VAR, _vars[0].Id);
        if (_signals.Count > 0) return (SRC_SIGNAL, _signals[0].RefKey);
        return null;
    }
    (int t, int r)? FirstTgt()
    {
        if (_remotes.Count > 0) return (ACT_REMOTE, _remotes[0].Id);
        if (_groups.Count > 0) return (ACT_GROUP, _groups[0].Id);
        if (_vars.Count > 0) return (ACT_VAR, _vars[0].Id);
        return null;
    }

    // ============================ guardar / borrar ============================
    async Task Save()
    {
        if (_d.Trig.Count == 0) { await DisplayAlert("Falta", "Añade al menos un disparador.", "OK"); return; }
        if (_d.Then.Count == 0) { await DisplayAlert("Falta", "Añade al menos una acción.", "OK"); return; }
        try
        {
            await _hub.SaveRuleAsync(BuildQuery());
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async Task DeleteRule()
    {
        if (!await DisplayAlert("Eliminar", "¿Eliminar esta regla?", "Eliminar", "Cancelar")) return;
        try
        {
            await _hub.DeleteRuleAsync(_d.Id);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    string BuildQuery()
    {
        var p = new List<string>
        {
            "name=" + Uri.EscapeDataString(_d.Name),
            "activa=" + (_d.Activa != 0 ? 1 : 0),
            "prio=" + _d.Prio,
            "seg=" + (_d.Seg != 0 ? 1 : 0),
            "drop=" + (_d.Drop != 0 ? 1 : 0),
            "sect=" + (_d.Seg != 0 ? _d.Sec : 0),
        };
        bool timed = HasTimeTrig();
        p.Add("days=" + (timed ? (_d.Days & 0x7F) : 0x7F));
        p.Add("jit=" + ((timed && _d.Pres) ? _d.Jitter : 0));

        p.Add("nt=" + _d.Trig.Count);
        for (int i = 0; i < _d.Trig.Count; i++)
        {
            var t = _d.Trig[i];
            bool isTime = t.S == SRC_CLOCK || t.S == SRC_ASTRO;
            p.Add($"t{i}s={t.S}");
            p.Add($"t{i}o={(isTime ? OP_AT : t.O)}");
            // SRC_SIGNAL: R lleva dev_id|(métrica<<8); el firmware quiere ref=dev_id y la métrica en aux.
            p.Add($"t{i}r={(t.S == SRC_SIGNAL ? (t.R & 0xFF) : t.R)}");
            p.Add($"t{i}a={(t.S == SRC_SIGNAL ? (t.R >> 8) : t.Aux)}");
            p.Add($"t{i}h={N(t.Thr)}");
            p.Add($"t{i}y={N(t.Hyst)}");
        }

        if (_d.Cond.Count > 0)
        {
            p.Add("ng=1");
            p.Add("g0n=" + _d.Cond.Count);
            for (int t = 0; t < _d.Cond.Count; t++)
            {
                var c = _d.Cond[t];
                p.Add($"c0_{t}s={c.S}");
                p.Add($"c0_{t}o={c.O}");
                // SRC_SIGNAL: R = dev_id|(métrica<<8); firmware quiere ref=dev_id y la métrica en bits altos de x (bit0 = NOT, aquí 0).
                p.Add($"c0_{t}r={(c.S == SRC_SIGNAL ? (c.R & 0xFF) : c.R)}");
                p.Add($"c0_{t}x={(c.S == SRC_SIGNAL ? ((c.R >> 8) << 1) : 0)}");
                p.Add($"c0_{t}t={N(c.Thr)}");
                p.Add($"c0_{t}u={N(c.Thr2)}");
            }
        }
        else p.Add("ng=0");

        p.Add("na=" + _d.Then.Count);
        for (int i = 0; i < _d.Then.Count; i++)
        {
            var a = _d.Then[i];
            p.Add($"a{i}t={a.T}"); p.Add($"a{i}r={a.R}"); p.Add($"a{i}c={a.C}"); p.Add($"a{i}v={N(a.V)}");
        }

        var els = _d.Cond.Count > 0 ? _d.Els : new List<ActRow>();
        p.Add("ne=" + els.Count);
        for (int i = 0; i < els.Count; i++)
        {
            var a = els[i];
            p.Add($"b{i}t={a.T}"); p.Add($"b{i}r={a.R}"); p.Add($"b{i}c={a.C}"); p.Add($"b{i}v={N(a.V)}");
        }

        return (_d.Id > 0 ? $"id={_d.Id}&" : "") + string.Join("&", p);
    }

    // ============================ catálogos de opciones ============================
    List<(string lbl, int s, int r)> TrigSrcOpts()
    {
        var o = new List<(string, int, int)>();
        foreach (var v in _vars) o.Add(($"Variable · {v.Name}", SRC_VAR, v.Id));
        foreach (var s in _signals) o.Add(($"Sensor · {s.Label}", SRC_SIGNAL, s.RefKey));
        foreach (var m in _remotes) o.Add(($"Mando · {m.Name}", SRC_REMOTE, m.Id));
        o.Add(("⏰ Hora del día", SRC_CLOCK, 0));
        o.Add(("☀ Amanecer / Atardecer", SRC_ASTRO, 0));
        return o;
    }
    List<(string lbl, int s, int r)> CondSrcOpts()
    {
        var o = new List<(string, int, int)>();
        foreach (var v in _vars) o.Add(($"Variable · {v.Name}", SRC_VAR, v.Id));
        foreach (var s in _signals) o.Add(($"Sensor · {s.Label}", SRC_SIGNAL, s.RefKey));
        o.Add(("⏰ Ventana horaria", SRC_CLOCK, 0));
        return o;
    }
    List<(string lbl, int s, int r)> TgtOpts()
    {
        var o = new List<(string, int, int)>();
        foreach (var m in _remotes) o.Add(($"Mando · {m.Name}", ACT_REMOTE, m.Id));
        foreach (var g in _groups) o.Add(($"Grupo · {g.Name}", ACT_GROUP, g.Id));
        foreach (var v in _vars) o.Add(($"Variable · {v.Name}", ACT_VAR, v.Id));
        return o;
    }

    int SrcTypeOf(int s, int r)
    {
        if (s == SRC_VAR) return _vars.FirstOrDefault(v => v.Id == r)?.Type ?? 0;
        if (s == SRC_SIGNAL) return _signals.FirstOrDefault(x => x.DevId == (r & 0xFF) && x.Metric == (r >> 8))?.Tipo ?? 0;
        return 0;
    }
    bool HasTimeTrig() => _d.Trig.Any(t => t.S == SRC_CLOCK || t.S == SRC_ASTRO);
    static string TrigKind(TrigRow t) => t.S == SRC_CLOCK ? "clock" : t.S == SRC_ASTRO ? "astro" : t.S == SRC_REMOTE ? "remote" : "var";
    void ResetTrigForKind(TrigRow t)
    {
        if (t.S == SRC_CLOCK) { t.O = OP_AT; t.Aux = 0; t.Thr = 480; t.Hyst = 0; }
        else if (t.S == SRC_ASTRO) { t.O = OP_AT; t.Aux = 0; t.Thr = 0; t.Hyst = 0; }
        else if (t.S == SRC_REMOTE) { t.O = 0; t.Aux = BTN_ANY; t.Thr = 0; t.Hyst = 0; }
        else { int type = SrcTypeOf(t.S, t.R); t.O = type == 1 ? OP_GT : OP_TO_ON; t.Thr = 0; t.Hyst = 0; }
    }

    // ============================ widgets base ============================
    void AddCard(string title, string? sub, Action<VerticalStackLayout> fill)
    {
        var v = new VerticalStackLayout { Spacing = 8 };
        v.Add(new Label { Text = title, FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Text });
        if (sub != null) v.Add(Sub(sub));
        fill(v);
        _root.Add(new Border { BackgroundColor = CardBg, StrokeThickness = 0, Padding = 14, StrokeShape = new RoundRectangle { CornerRadius = 12 }, Content = v });
    }

    static Label Sub(string t) => new() { Text = t, FontSize = 12, TextColor = Muted };

    Border RowBox(View content) => new()
    {
        BackgroundColor = RowBg,
        StrokeThickness = 0,
        Padding = 10,
        StrokeShape = new RoundRectangle { CornerRadius = 11 },
        Margin = new Thickness(0, 0, 0, 2),
        Content = content,
    };

    static Grid Cols2() => new()
    {
        ColumnSpacing = 8,
        ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Auto } },
    };
    static Grid Cols2Star() => new()
    {
        ColumnSpacing = 8,
        ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Star } },
    };

    static Picker NewPicker() => new() { TextColor = Text, TitleColor = Muted, BackgroundColor = Colors.Transparent };

    Button Ghost(string text, Action onClick)
    {
        var b = new Button { Text = text, BackgroundColor = Colors.Transparent, TextColor = Accent, BorderColor = Line, BorderWidth = 1, CornerRadius = 10 };
        b.Clicked += (s, e) => { if (_building) return; onClick(); };
        return b;
    }

    Button XButton(Action onClick)
    {
        var b = new Button { Text = "✕", BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#FF9A9D"), FontSize = 16, WidthRequest = 42, Padding = 0 };
        b.Clicked += (s, e) => { if (_building) return; onClick(); };
        return b;
    }

    Grid SwitchRow(string label, bool val, Action<bool> onToggle, bool rebuild)
    {
        var g = Cols2(); g.Margin = new Thickness(0, 6, 0, 0);
        g.Add(new Label { Text = label, TextColor = Text, VerticalOptions = LayoutOptions.Center });
        var sw = new Switch { IsToggled = val }; Grid.SetColumn(sw, 1);
        sw.Toggled += (s, e) => { if (_building) return; onToggle(e.Value); if (rebuild) Build(); };
        g.Add(sw);
        return g;
    }

    Entry NumEntry(double val, string ph, bool positiveInt, Action<double> onChanged)
    {
        var e = new Entry
        {
            Placeholder = ph,
            Text = positiveInt ? ((int)val).ToString(Inv) : N(val),
            Keyboard = positiveInt ? Keyboard.Numeric : Keyboard.Default,
            TextColor = Text,
        };
        e.Unfocused += (s, ev) =>
        {
            if (double.TryParse((e.Text ?? "").Replace(',', '.'), NumberStyles.Float, Inv, out var d)) onChanged(d);
        };
        return e;
    }

    TimePicker TimeEntry(double minutes, Action<int> onChanged)
    {
        var tp = new TimePicker { Time = MinToTime((int)minutes), TextColor = Text };
        tp.PropertyChanged += (s, e) =>
        {
            if (_building) return;
            if (e.PropertyName == TimePicker.TimeProperty.PropertyName) onChanged((int)tp.Time.GetValueOrDefault().TotalMinutes);
        };
        return tp;
    }

    Picker ValuePicker(IList<(int val, string lbl)> items, int cur, Action<int> onSel)
    {
        var p = NewPicker();
        foreach (var it in items) p.Items.Add(it.lbl);
        int idx = 0;
        for (int i = 0; i < items.Count; i++) if (items[i].val == cur) { idx = i; break; }
        p.SelectedIndex = idx;
        p.SelectedIndexChanged += (s, e) => { if (_building) return; if (p.SelectedIndex >= 0) onSel(items[p.SelectedIndex].val); };
        return p;
    }

    Picker SrcPicker(List<(string lbl, int s, int r)> opts, int curS, int curR, Action<int, int> onSel)
    {
        var p = NewPicker();
        foreach (var o in opts) p.Items.Add(o.lbl);
        int idx = opts.FindIndex(o => o.s == curS && o.r == curR);
        if (idx < 0) idx = 0;
        p.SelectedIndex = idx;
        p.SelectedIndexChanged += (s, e) => { if (_building) return; if (p.SelectedIndex >= 0) { var o = opts[p.SelectedIndex]; onSel(o.s, o.r); } };
        return p;
    }

    // Picker de fuente EN CASCADA: Tipo -> Elemento -> (Atributo, solo sensores multi-dato).
    // Sustituye a la lista plana (que crecía muchísimo). Llama a onSel(s, r) igual que SrcPicker;
    // para señales, r = RefKey (dev_id|metric<<8). Sin estado: se reconstruye desde (curS,curR).
    View SrcCascade(int[] cats, int curS, int curR, Action<int, int> onSel)
    {
        var box = new VerticalStackLayout { Spacing = 6 };

        string CatLabel(int s) => s switch
        {
            SRC_SIGNAL => "Sensor",
            SRC_REMOTE => "Mando",
            SRC_VAR    => "Variable",
            SRC_CLOCK  => "Hora del día",
            SRC_ASTRO  => "Amanecer / Atardecer",
            _          => "?",
        };

        // 1) TIPO: solo categorías con contenido (Hora/Astro siempre disponibles).
        var avail = cats.Where(s =>
            s == SRC_CLOCK || s == SRC_ASTRO ||
            (s == SRC_VAR    && _vars.Count    > 0) ||
            (s == SRC_SIGNAL && _signals.Count > 0) ||
            (s == SRC_REMOTE && _remotes.Count > 0)).ToList();
        if (avail.Count == 0) return box;

        int curCat = avail.Contains(curS) ? curS : avail[0];
        var pTipo = NewPicker();
        foreach (var s in avail) pTipo.Items.Add(CatLabel(s));
        pTipo.SelectedIndex = avail.IndexOf(curCat);
        pTipo.SelectedIndexChanged += (o, e) =>
        {
            if (_building || pTipo.SelectedIndex < 0) return;
            int ns = avail[pTipo.SelectedIndex];
            if (ns != curCat) onSel(ns, DefaultRefFor(ns));   // commit al 1er elemento de la categoría
        };
        box.Add(pTipo);

        // 2) ELEMENTO (+3 ATRIBUTO) según la categoría elegida.
        if (curCat == SRC_VAR)
        {
            var items = _vars.Select(v => (v.Id, v.Name)).ToList();
            box.Add(ValuePicker(items, curR, r => onSel(SRC_VAR, r)));
        }
        else if (curCat == SRC_REMOTE)
        {
            var items = _remotes.Select(m => (m.Id, m.Name)).ToList();
            box.Add(ValuePicker(items, curR, r => onSel(SRC_REMOTE, r)));
        }
        else if (curCat == SRC_SIGNAL)
        {
            int curDev = curR & 0xFF, curMetric = curR >> 8;
            var devs = _signals.Select(s => s.DevId).Distinct().ToList();
            if (!devs.Contains(curDev) && devs.Count > 0) { curDev = devs[0]; curMetric = 0; }
            var devItems = devs.Select(id => (id, _signals.First(s => s.DevId == id).Name)).ToList();
            box.Add(ValuePicker(devItems, curDev, id => onSel(SRC_SIGNAL, id & 0xFF)));   // cambiar de sensor -> métrica 0

            var mets = _signals.Where(s => s.DevId == curDev).Select(s => s.Metric).Distinct().OrderBy(m => m).ToList();
            if (mets.Count > 1)
            {
                string MetLabel(int m) => m == 1 ? "Humedad" : m == 2 ? "Batería"
                    : (_signals.FirstOrDefault(s => s.DevId == curDev && s.Metric == 0)?.Tipo == 0 ? "Estado" : "Temperatura");
                if (!mets.Contains(curMetric)) curMetric = mets[0];
                var metItems = mets.Select(m => (m, MetLabel(m))).ToList();
                box.Add(ValuePicker(metItems, curMetric, m => onSel(SRC_SIGNAL, (curDev & 0xFF) | (m << 8))));
            }
        }
        // SRC_CLOCK / SRC_ASTRO: sin 2º picker (la propia fila añade sus controles de hora/astro).

        return box;
    }

    // 1er elemento por defecto de una categoría (para cuando se cambia el Tipo).
    int DefaultRefFor(int s)
    {
        if (s == SRC_VAR)    return _vars.Count    > 0 ? _vars[0].Id      : 0;
        if (s == SRC_SIGNAL) return _signals.Count > 0 ? _signals[0].RefKey : 0;
        if (s == SRC_REMOTE) return _remotes.Count > 0 ? _remotes[0].Id   : 0;
        return 0;   // CLOCK / ASTRO
    }

    // Cascada para el DESTINO de una acción: Tipo (Mando/Grupo/Variable) -> Cuál.
    View TgtCascade(int curT, int curR, Action<int, int> onSel)
    {
        var box = new VerticalStackLayout { Spacing = 6 };
        string CatLabel(int t) => t switch { ACT_REMOTE => "Mando", ACT_GROUP => "Grupo", ACT_VAR => "Variable", _ => "?" };

        var cats = new[] { ACT_REMOTE, ACT_GROUP, ACT_VAR };
        var avail = cats.Where(t =>
            (t == ACT_REMOTE && _remotes.Count > 0) ||
            (t == ACT_GROUP  && _groups.Count  > 0) ||
            (t == ACT_VAR    && _vars.Count    > 0)).ToList();
        if (avail.Count == 0) return box;

        int curCat = avail.Contains(curT) ? curT : avail[0];
        var pTipo = NewPicker();
        foreach (var t in avail) pTipo.Items.Add(CatLabel(t));
        pTipo.SelectedIndex = avail.IndexOf(curCat);
        pTipo.SelectedIndexChanged += (o, e) =>
        {
            if (_building || pTipo.SelectedIndex < 0) return;
            int nt = avail[pTipo.SelectedIndex];
            if (nt != curCat) onSel(nt, DefaultTgtRefFor(nt));
        };
        box.Add(pTipo);

        if (curCat == ACT_REMOTE)     box.Add(ValuePicker(_remotes.Select(m => (m.Id, m.Name)).ToList(), curR, r => onSel(ACT_REMOTE, r)));
        else if (curCat == ACT_GROUP) box.Add(ValuePicker(_groups.Select(g => (g.Id, g.Name)).ToList(),  curR, r => onSel(ACT_GROUP, r)));
        else if (curCat == ACT_VAR)   box.Add(ValuePicker(_vars.Select(v => (v.Id, v.Name)).ToList(),    curR, r => onSel(ACT_VAR, r)));
        return box;
    }

    int DefaultTgtRefFor(int t)
    {
        if (t == ACT_REMOTE) return _remotes.Count > 0 ? _remotes[0].Id : 0;
        if (t == ACT_GROUP)  return _groups.Count  > 0 ? _groups[0].Id  : 0;
        if (t == ACT_VAR)    return _vars.Count    > 0 ? _vars[0].Id    : 0;
        return 0;
    }

    // ============================ util ============================
    static TimeSpan MinToTime(int m) { m = ((m % 1440) + 1440) % 1440; return TimeSpan.FromMinutes(m); }
    static string MinToHHMM(int m) { m = ((m % 1440) + 1440) % 1440; return $"{m / 60:D2}:{m % 60:D2}"; }
    static int? HhmmToMin(string? s)
    {
        if (string.IsNullOrEmpty(s) || !s.Contains(':')) return null;
        var p = s.Split(':');
        if (p.Length < 2) return null;
        return (int.TryParse(p[0], out var h) && int.TryParse(p[1], out var mi)) ? h * 60 + mi : null;
    }
    static string N(double d) => d.ToString(Inv);

    // ============================ borrador ============================
    class Draft
    {
        public int Id;
        public string Name = "Nueva regla";
        public int Activa = 1, Prio, Seg, Drop, Days = 0x7F, Jitter, Sec = 900;
        public bool Pres;
        public List<TrigRow> Trig = new();
        public List<CondRow> Cond = new();
        public List<ActRow> Then = new();
        public List<ActRow> Els = new();
    }
    class TrigRow { public int S, O, R, Aux; public double Thr, Hyst; }
    class CondRow { public int S, O, R; public double Thr, Thr2; }
    class ActRow { public int T, R, C; public double V; }
}
