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
            var saved = await _hub.GetDevicesAsync();
            var ble = await _hub.GetBleAsync();
            var rf = await _hub.GetRfAsync();

            var savedAddrs = saved.Select(d => d.Addr).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var savedVms = saved.Select(DeviceVm.FromDevice).ToList();
            var detected = ble.Where(b => !savedAddrs.Contains(b.Mac)).Select(DeviceVm.FromBle)
                .Concat(rf.Where(r => !savedAddrs.Contains(r.Addr)).Select(DeviceVm.FromRf))
                .ToList();

            var groups = new List<DeviceGroup>();
            if (savedVms.Count > 0) groups.Add(new DeviceGroup("Guardados", savedVms));
            if (detected.Count > 0) groups.Add(new DeviceGroup("Detectados (sin guardar)", detected));

            List.ItemsSource = groups;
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
