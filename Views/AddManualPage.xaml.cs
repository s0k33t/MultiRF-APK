using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class AddManualPage : ContentPage
{
    readonly HubClient _hub;
    List<int> _kindVals = new();    // valores de kind permitidos para el proto actual (paralelo al picker)
    List<int> _protoVals = new();   // proto interno de cada entrada del catálogo (paralelo a ProtoPicker)
    List<int> _variantVals = new(); // indice de marca KeeLoq (rsv2) de cada entrada; -1 = no aplica
    static readonly int[] DdVariantVals = { 1, 2, 4, 6, 9 };   // variantes OEM DD (DOOYA 2014X625)

    public AddManualPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;

        // El cliente elige MARCA · MODELO; nosotros resolvemos el proto interno por detrás.
        _protoVals = BrandCatalog.Items.Select(i => i.Proto).ToList();
        _variantVals = BrandCatalog.Items.Select(i => i.Variant).ToList();
        ProtoPicker.ItemsSource = BrandCatalog.Items.Select(i => i.Display).ToList();
        BtnPicker.ItemsSource = new List<string> { "B1", "B2" };
        BtnPicker.SelectedIndex = 0;

        DdVariantPicker.ItemsSource = new List<string> { "Dooya (1)", "OEM 2", "OEM 4", "OEM 6", "OEM 9" };
        DdVariantPicker.SelectedIndex = 0;   // variante OEM por defecto = 1 (Dooya)
        DdChannelPicker.ItemsSource = new List<string> { "1", "2", "3", "4", "5", "6" };
        DdChannelPicker.SelectedIndex = 0;   // canal 1

        ProtoPicker.SelectedIndex = 0;   // dispara OnProtoChanged -> rellena kinds
        ApplyProto();
    }

    int Proto
    {
        get
        {
            var i = ProtoPicker.SelectedIndex;
            return (i >= 0 && i < _protoVals.Count) ? _protoVals[i] : 0;
        }
    }

    int Kind
    {
        get
        {
            var i = KindPicker.SelectedIndex;
            return (i >= 0 && i < _kindVals.Count) ? _kindVals[i] : 0;
        }
    }

    // Indice de marca KeeLoq (rsv2) de la fila elegida; null si el proto no es KeeLoq.
    int? Variant
    {
        get
        {
            var i = ProtoPicker.SelectedIndex;
            int v = (i >= 0 && i < _variantVals.Count) ? _variantVals[i] : -1;
            return v >= 0 ? v : (int?)null;
        }
    }

    void OnProtoChanged(object? sender, EventArgs e) => ApplyProto();

    // Rellena el picker de tipo SOLO con los kinds válidos del proto elegido, y muestra/oculta
    // los extras (botón en V2, seed en BFT). Evita asignar kinds que no le pertenecen al proto.
    void ApplyProto()
    {
        var kinds = RemoteTypes.KindsFor(Proto);
        _kindVals = kinds.Select(k => k.K).ToList();
        KindPicker.ItemsSource = kinds.Select(k => k.Name).ToList();
        KindPicker.SelectedIndex = 0;

        BtnRow.IsVisible = Proto == ProtoNames.V2;     // V2 guarda el botón
        SeedRow.IsVisible = Proto == ProtoNames.BFT;   // BFT puede llevar seed
        bool dd = Proto == ProtoNames.DD;              // DD: variante OEM + canal editables
        DdVariantRow.IsVisible = dd;
        DdChannelRow.IsVisible = dd;
    }

    async void OnSuggest(object? sender, EventArgs e)
    {
        try
        {
            var s = await _hub.SuggestSerialAsync(Proto);
            if (!string.IsNullOrEmpty(s)) SerialEntry.Text = s;
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async void OnSave(object? sender, EventArgs e)
    {
        var name = (NameEntry.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name)) { await DisplayAlert("Falta nombre", "Pon un nombre.", "OK"); return; }

        var serial = (SerialEntry.Text ?? "").Trim().ToLowerInvariant();
        serial = new string(serial.Where(c => "0123456789abcdef".Contains(c)).ToArray());
        if (string.IsNullOrEmpty(serial)) { await DisplayAlert("Falta serial", "Pon un serial hex o pulsa «Sugerir».", "OK"); return; }

        int? btn = Proto == ProtoNames.V2 ? (BtnPicker.SelectedIndex + 1) : (int?)null;   // B1->1, B2->2
        string? seed = null;
        int? variant = Variant;                        // KeeLoq: variante (marca) de la fila del catálogo
        if (Proto == ProtoNames.BFT)
        {
            var s = (SeedEntry.Text ?? "").Trim().ToLowerInvariant();
            s = new string(s.Where(c => "0123456789abcdef".Contains(c)).ToArray());
            if (!string.IsNullOrEmpty(s)) seed = s;
        }
        if (Proto == ProtoNames.DD)
        {
            int vi = DdVariantPicker.SelectedIndex;
            variant = (vi >= 0 && vi < DdVariantVals.Length) ? DdVariantVals[vi] : 1;   // def 1 (Dooya)
            int ch = DdChannelPicker.SelectedIndex + 1;                                 // canal 1-based
            if (ch < 1) ch = 1;
            seed = (1 << (ch - 1)).ToString("x");                                       // máscara one-hot (hex)
        }

        try
        {
            await _hub.AddRemoteAsync(name, Proto, Kind, serial, rolling: null, btn: btn, variant: variant, seedHex: seed);
            await Shell.Current.GoToAsync("//mandos");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }
}
