using System.Linq;
using MultiRfApp.Models;

namespace MultiRfApp.Views;

/// <summary>Landing de "Añadir mando" (como la web): elegir marca para clonar on-demand, o
/// alta manual. El listado PASIVO (detectados) vive en Dispositivos › Detectados cerca.</summary>
public partial class AddPage : ContentPage
{
    public AddPage()
    {
        InitializeComponent();
        Brands.ItemsSource = CloneBrands.All;
    }

    async void OnBrand(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not CloneBrand b) return;
        Brands.SelectedItem = null;   // permite volver a elegir la misma marca
        await Shell.Current.GoToAsync($"capture?proto={b.Key}&protonum={b.Proto}&label={Uri.EscapeDataString(b.Label)}");
    }

    async void OnManual(object? sender, EventArgs e) => await Shell.Current.GoToAsync("addmanual");
}
