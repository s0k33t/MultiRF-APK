using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class RemotesPage : ContentPage
{
    readonly HubClient _hub;

    public RemotesPage(HubClient hub)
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
            var remotes = await _hub.GetRemotesAsync();
            List.ItemsSource = remotes.Select(r => new RemoteVm(r)).ToList();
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

    async void OnSelect(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is RemoteVm vm)
        {
            if (sender is CollectionView cv) cv.SelectedItem = null;   // permite re-tocar el mismo
            await Shell.Current.GoToAsync($"control?id={vm.Id}&name={Uri.EscapeDataString(vm.Name)}&kind={vm.Kind}&proto={vm.Proto}");
        }
    }
}
