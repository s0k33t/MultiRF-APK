using System.Linq;
using MultiRfApp.Models;

namespace MultiRfApp.Views;

/// <summary>Selector de icono de un sensor (cuadrícula). Guarda un override local por su clave
/// estable (Preferences); si es "auto" usa el tipo detectado. Reutiliza IconOptionVm.</summary>
[QueryProperty(nameof(DeviceKey), "key")]
[QueryProperty(nameof(DeviceName), "name")]
[QueryProperty(nameof(AutoIcon), "autoicon")]
public partial class DeviceIconPage : ContentPage
{
    string _key = "";
    string _autoBase = "ic_sensor";
    List<IconOptionVm>? _options;

    public string DeviceKey { set { _key = Uri.UnescapeDataString(value ?? ""); } }
    public string DeviceName { set { Title = Uri.UnescapeDataString(value ?? "Icono del sensor"); } }
    public string AutoIcon { set { if (!string.IsNullOrWhiteSpace(value)) _autoBase = value; } }

    public DeviceIconPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Head.Text = Title;
        var cur = DeviceIcons.GetOverride(_key);
        _options = DeviceIcons.Options.Select(o => new IconOptionVm
        {
            Key = o.Key,
            Label = o.Label,
            Icon = Png(o.Key == "auto" ? _autoBase : o.Key),
            IsSelected = o.Key == cur,
        }).ToList();
        BindableLayout.SetItemsSource(IconFlex, _options);
    }

    static string Png(string baseKey) => ProtoPalette.IsDark() ? baseKey + "_dark.png" : baseKey + ".png";

    void OnPickIcon(object? sender, TappedEventArgs e)
    {
        var ctx = (sender as BindableObject)?.BindingContext
               ?? ((sender as GestureRecognizer)?.Parent as BindableObject)?.BindingContext;
        if (ctx is not IconOptionVm picked || _options is null) return;
        DeviceIcons.SetOverride(_key, picked.Key);
        foreach (var o in _options) o.IsSelected = (o == picked);
    }
}
