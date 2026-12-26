using System.Linq;
using Microsoft.Maui.Storage;   // SecureStorage (clave del broker)
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class BrowseMqttPage : ContentPage
{
    readonly HubClient _hub;
    readonly HaMqttBrowser _browser;

    public BrowseMqttPage(HubClient hub, HaMqttBrowser browser)
    {
        InitializeComponent();
        _hub = hub;
        _browser = browser;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    async Task Load()
    {
        Status.Text = "Conectando al broker y leyendo el catalogo…";
        List.ItemsSource = null;
        try
        {
            var pass = await SecureStorage.Default.GetAsync("mqtt_pass") ?? "";
            var items = await _browser.BrowseAsync(pass);
            List.ItemsSource = items;
            Status.Text = items.Count == 0
                ? "No se encontraron sensores por MQTT discovery. ¿Tienes DiscoveryStream Alt / Zigbee2MQTT publicando?"
                : $"{items.Count} sensores en el broker. Toca uno para añadirlo al hub.";
        }
        catch (Exception ex)
        {
            Status.Text = "Error: " + ex.Message;
        }
    }

    async void OnRefresh(object? sender, EventArgs e)
    {
        await Load();
        Refresh.IsRefreshing = false;
    }

    async void OnPick(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not MqttCatalogEntry it) return;
        if (sender is CollectionView cv) cv.SelectedItem = null;   // no dejar la fila marcada

        var name = await DisplayPromptAsync("Añadir sensor", "Nombre:", initialValue: it.Name, maxLength: 23);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            await _hub.AddMqttSensorAsync(it.StateTopic, name.Trim(), it.Dclass,
                                          string.IsNullOrEmpty(it.Key) ? null : it.Key);
            await DisplayAlert("MQTT", $"\"{name.Trim()}\" añadido.\nTopic: {it.StateTopic}", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }
}
