using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class AddManualPage : ContentPage
{
    readonly HubClient _hub;

    public AddManualPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;

        ProtoPicker.ItemsSource = ProtoNames.All.ToList();
        KindPicker.ItemsSource = Kinds.Labels.ToList();
        BtnPicker.ItemsSource = new List<string> { "B1", "B2" };

        ProtoPicker.SelectedIndex = 0;   // RTS
        KindPicker.SelectedIndex = 0;    // genérico
        BtnPicker.SelectedIndex = 0;     // B1
        ApplyProtoExtras();
    }

    int Proto => ProtoPicker.SelectedIndex < 0 ? 0 : ProtoPicker.SelectedIndex;
    int Kind => KindPicker.SelectedIndex < 0 ? 0 : KindPicker.SelectedIndex;

    void OnProtoChanged(object? sender, EventArgs e) => ApplyProtoExtras();

    void ApplyProtoExtras()
    {
        BtnRow.IsVisible = Proto == ProtoNames.V2;     // V2 guarda el botón
        SeedRow.IsVisible = Proto == ProtoNames.BFT;   // BFT puede llevar seed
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
        if (Proto == ProtoNames.BFT)
        {
            var s = (SeedEntry.Text ?? "").Trim().ToLowerInvariant();
            s = new string(s.Where(c => "0123456789abcdef".Contains(c)).ToArray());
            if (!string.IsNullOrEmpty(s)) seed = s;
        }

        try
        {
            await _hub.AddRemoteAsync(name, Proto, Kind, serial, rolling: null, btn: btn, variant: null, seedHex: seed);
            await Shell.Current.GoToAsync("//mandos");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }
}
