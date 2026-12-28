using System.ComponentModel;
using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes AVANZADOS por mando (icono de tarjeta + contador rolling + enlace:
/// repeticiones/potencia/offset). Pensado para el dueño; se ocultará en la versión recortada.</summary>
[QueryProperty(nameof(RemoteIdStr), "id")]
[QueryProperty(nameof(RemoteName), "name")]
public partial class RemoteSettingsPage : ContentPage
{
    readonly HubClient _hub;
    int _id;
    List<IconOptionVm>? _options;

    public string RemoteIdStr { set { int.TryParse(value, out _id); } }
    public string RemoteName { set { Title = Uri.UnescapeDataString(value ?? "Ajustes del mando"); } }

    public RemoteSettingsPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            var r = (await _hub.GetRemotesAsync()).FirstOrDefault(x => x.Id == _id);
            if (r is null) { Head.Text = "Mando no encontrado."; return; }
            Head.Text = $"{(string.IsNullOrWhiteSpace(r.Name) ? $"Mando {r.Id}" : r.Name)} · {ProtoNames.Of(r.Proto)} · {r.Serial}";
            ERolling.Text = r.Rolling.ToString();
            EReps.Text = r.Reps.ToString();
            ETx.Text = r.Txpower.ToString();
            EFoff.Text = r.Foff.ToString();

            // Cuadricula de iconos: cada opcion con su icono (variante de tema) y el actual marcado.
            var cur = RemoteIcons.GetOverride(_id);
            _options = RemoteIcons.Options.Select(o => new IconOptionVm
            {
                Key = o.Key,
                Label = o.Label,
                Icon = RemoteIcons.DisplayPng(o.Key, r.Kind),
                IsSelected = o.Key == cur,
            }).ToList();
            BindableLayout.SetItemsSource(IconFlex, _options);
        }
        catch (Exception ex) { Head.Text = $"Sin conexión: {ex.Message}"; }
    }

    // Tap en una baldosa de icono: guarda el override al instante y mueve la marca de seleccionado.
    void OnPickIcon(object? sender, TappedEventArgs e)
    {
        var ctx = (sender as BindableObject)?.BindingContext
               ?? ((sender as GestureRecognizer)?.Parent as BindableObject)?.BindingContext;
        if (ctx is not IconOptionVm picked || _options is null) return;
        RemoteIcons.SetOverride(_id, picked.Key);
        foreach (var o in _options) o.IsSelected = (o == picked);
    }

    async void OnSave(object? sender, EventArgs e)
    {
        try
        {
            Status.Text = "Guardando…";
            if (long.TryParse(ERolling.Text, out var roll))
                await _hub.SetRollingAsync(_id, roll);

            int? reps = int.TryParse(EReps.Text, out var rp) ? rp : (int?)null;
            int? tx = int.TryParse(ETx.Text, out var tv) ? tv : (int?)null;
            int? foff = int.TryParse(EFoff.Text, out var fv) ? fv : (int?)null;
            await _hub.SetLinkAsync(_id, reps, tx, foff);

            Status.Text = "Guardado.";
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }
}

/// <summary>Opcion del selector de icono (cuadricula). INotifyPropertyChanged para refrescar la
/// marca de "seleccionado" al tocar otra sin reconstruir la lista.</summary>
public class IconOptionVm : INotifyPropertyChanged
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string Icon { get; init; } = "";

    bool _selected;
    public bool IsSelected
    {
        get => _selected;
        set { if (_selected == value) return; _selected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
