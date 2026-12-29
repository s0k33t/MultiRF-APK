using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

[QueryProperty(nameof(ProtoKey), "proto")]
[QueryProperty(nameof(ProtoNumStr), "protonum")]
[QueryProperty(nameof(LabelStr), "label")]
public partial class CapturePage : ContentPage
{
    readonly HubClient _hub;
    int _proto;
    string _protoKey = "";
    bool _ran;
    List<int> _kindVals = new();   // kinds válidos del proto clonado (paralelo al picker)

    CloneResult? _res;        // resultado /clone (433)
    string? _ioSerial;        // io: serial capturado
    long _ioRolling;          // io: seq + 3

    public string ProtoKey { set { _protoKey = Uri.UnescapeDataString(value ?? ""); } }
    public string ProtoNumStr { set { int.TryParse(value, out _proto); } }
    public string LabelStr { set { Title = "Clonar " + Uri.UnescapeDataString(value ?? ""); } }

    public CapturePage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_ran) return;   // no relanzar la captura al volver de un diálogo
        _ran = true;
        await Run();
    }

    async Task Run()
    {
        if (_proto == 9) await RunIo();
        else if (_proto == 8) await RunBft();
        else if (_proto == 14) await RunDd();
        else await RunClone();
    }

    void SetBusy(string s) { Status.Text = s; Spin.IsRunning = true; Spin.IsVisible = true; Form.IsVisible = false; Actions.IsVisible = false; }
    void SetFail(string s) { Status.Text = s; Spin.IsRunning = false; Spin.IsVisible = false; Form.IsVisible = false; Actions.IsVisible = true; }
    void SetForm(string s, bool showKind, int kindDefault)
    {
        Status.Text = s;
        Spin.IsRunning = false; Spin.IsVisible = false;
        KindRow.IsVisible = showKind;
        if (showKind) { var ix = _kindVals.IndexOf(kindDefault); KindPicker.SelectedIndex = ix >= 0 ? ix : 0; }
        Form.IsVisible = true; Actions.IsVisible = false;
    }

    async Task RunClone()
    {
        SetBusy($"Escuchando… acerca el mando al hub y pulsa el botón que quieras copiar.");
        try
        {
            var r = await _hub.CloneAsync(_protoKey, 15);
            if (r is { Ok: true })
            {
                _res = r;
                var kinds = RemoteTypes.KindsFor(r.Proto);   // solo los kinds válidos de este proto
                _kindVals = kinds.Select(k => k.K).ToList();
                KindPicker.ItemsSource = kinds.Select(k => k.Name).ToList();
                SetForm($"Capturado: #{r.Serial}", true, r.Kind);
            }
            else SetFail(r?.Err ?? "Sin captura. Pulsa el mando dentro de la ventana.");
        }
        catch (Exception ex) { SetFail("Error: " + ex.Message); }
    }

    async Task RunBft()
    {
        SetBusy("BFT: pulsa el botón de PROGRAMACIÓN del mando y, dentro de la ventana, un botón normal (subir/bajar)…");
        try
        {
            var r = await _hub.BftCloneAsync(20);
            if (r is { Ok: true }) { _res = r; SetForm($"BFT capturado: #{r.Serial} · contador {r.Rolling}", false, 1); }
            else SetFail(r?.Err ?? "Sin captura. Pulsa PROG y luego un botón normal.");
        }
        catch (Exception ex) { SetFail("Error: " + ex.Message); }
    }

    async Task RunDd()
    {
        SetBusy("DD: acerca el mando Eurotronic/Dooya al hub y pulsa un botón…");
        try
        {
            var r = await _hub.DdCloneAsync(15);
            if (r is { Ok: true })
            {
                _res = r;
                var kinds = RemoteTypes.KindsFor(r.Proto);
                _kindVals = kinds.Select(k => k.K).ToList();
                KindPicker.ItemsSource = kinds.Select(k => k.Name).ToList();
                SetForm($"DD capturado: #{r.Serial} · variante {r.Variant} · seq {r.Rolling}", true, r.Kind);
            }
            else SetFail(r?.Err ?? "Sin captura. Pulsa un botón del mando DD dentro de la ventana.");
        }
        catch (Exception ex) { SetFail("Error: " + ex.Message); }
    }

    async Task RunIo()
    {
        SetBusy("Pon el motor en PROG y pulsa el botón PROG del mando io…");
        CloneResult? key = null;
        for (int i = 1; i <= 5 && key is null; i++)
        {
            Status.Text = $"Escuchando la clave… (intento {i}/5) — pulsa PROG";
            try { var r = await _hub.IoCloneAsync(8); if (r is { Ok: true }) key = r; } catch { }
        }
        if (key is null) { SetFail("No se captó la clave (0x30). Pulsa PROG durante la escucha."); return; }

        _ioSerial = key.Serial;
        SetBusy("Clave captada. Ahora pulsa un botón normal (subir/parar/bajar) para sincronizar el contador…");
        CloneResult? cnt = null;
        for (int i = 1; i <= 5 && cnt is null; i++)
        {
            Status.Text = $"Sincronizando contador… (intento {i}/5) — pulsa un botón";
            try { var r = await _hub.IoCounterAsync(8); if (r is { Ok: true }) cnt = r; } catch { }
        }
        if (cnt is null) { SetFail("No se captó el contador. Pulsa un botón durante la escucha."); return; }

        _ioRolling = cnt.Seq + 3;
        SetForm($"io capturado: #{_ioSerial} · contador {cnt.Seq}", false, 0);
    }

    async void OnRetry(object? sender, EventArgs e) => await Run();
    async void OnBack(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");

    async void OnSave(object? sender, EventArgs e)
    {
        var name = (NameEntry.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name)) { await DisplayAlert("Falta nombre", "Pon un nombre.", "OK"); return; }
        try
        {
            if (_proto == 9)
            {
                await _hub.AddRemoteAsync(name, 9, 0, _ioSerial ?? "", rolling: _ioRolling, btn: null, variant: 0, seedHex: null);
            }
            else if (_proto == ProtoNames.BFT && _res is { } rb)
            {
                // BFT: 1 botón, con seed capturado y contador ya descifrado.
                await _hub.AddRemoteAsync(name, ProtoNames.BFT, 1, rb.Serial ?? "", rolling: rb.Rolling, btn: null, variant: 0, seedHex: rb.Seed);
            }
            else if (_res is { } r)
            {
                int kind = (KindPicker.SelectedIndex >= 0 && KindPicker.SelectedIndex < _kindVals.Count)
                    ? _kindVals[KindPicker.SelectedIndex] : r.Kind;
                // Rolling salvo protos de código FIJO (Ditec, Came, AOK). Botón solo en V2.
                long? rolling = (r.Proto == ProtoNames.DITEC || r.Proto == ProtoNames.CAME || r.Proto == ProtoNames.AOK)
                    ? (long?)null : r.Rolling;
                int? btn = r.Proto == ProtoNames.V2 ? r.Button : (int?)null;
                string? seed = r.Proto == ProtoNames.DD ? r.Seed : null;   // DD: canal (one-hot) capturado
                await _hub.AddRemoteAsync(name, r.Proto, kind, r.Serial ?? "", rolling, btn, r.Variant, seed);
            }
            else return;
            await Shell.Current.GoToAsync("//mandos");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }
}
