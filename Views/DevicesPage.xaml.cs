using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class DevicesPage : ContentPage
{
    readonly HubClient _hub;

    public DevicesPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    async Task Load()
    {
        try
        {
            var devs = await _hub.GetDevicesAsync();
            List.ItemsSource = devs.Select(d => new DeviceVm(d)).ToList();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Sin conexión", $"No se pudo hablar con el hub.\n{ex.Message}", "OK");
        }
        finally
        {
            Refresh.IsRefreshing = false;
        }
    }

    async void OnRefresh(object? sender, EventArgs e) => await Load();
}
