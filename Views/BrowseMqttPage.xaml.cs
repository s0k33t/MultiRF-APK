using System.Linq;
using Microsoft.Maui.Storage;   // SecureStorage (clave del broker)
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class BrowseMqttPage : ContentPage
{
    readonly HubClient _hub;
    readonly HaMqttBrowser _browser;
    List<MqttCatalogEntry> _all = new();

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
            _all = items;
            Apply();
            Status.Text = items.Count == 0
                ? "No se encontraron sensores por MQTT discovery. ¿Tienes DiscoveryStream Alt / Zigbee2MQTT publicando?"
                : $"{items.Count} sensores en el broker. Toca uno para añadirlo al hub.";
        }
        catch (Exception ex)
        {
            Status.Text = "Error: " + ex.Message;
        }
    }

    void OnSearch(object? sender, TextChangedEventArgs e) => Apply();

    void Apply()
    {
        var q = Search?.Text?.Trim() ?? "";
        IEnumerable<MqttCatalogEntry> view = _all;
        if (q.Length > 0)
            view = _all.Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || x.StateTopic.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || x.DeviceName.Contains(q, StringComparison.OrdinalIgnoreCase));
        // Agrupado por aparato (Opcion A): cabecera = device del config, entidades debajo.
        // Los que no traen device van a "Otros", al final.
        var groups = view
            .GroupBy(x => string.IsNullOrWhiteSpace(x.DeviceName) ? "Otros" : x.DeviceName)
            .OrderBy(g => g.Key == "Otros" ? 1 : 0)
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new MqttDeviceGroup(g.Key, g.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)))
            .ToList();
        List.ItemsSource = groups;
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

        if (it.Added)
        {
            var otra = await DisplayAlert("Ya añadido",
                $"\"{it.Name}\" ya está dado de alta en el hub.\n¿Añadirlo otra vez?", "Añadir igual", "Cancelar");
            if (!otra) return;
        }

        var name = await DisplayPromptAsync("Añadir sensor", "Nombre:", initialValue: it.Name, maxLength: 23);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            await _hub.AddMqttSensorAsync(it.StateTopic, name.Trim(), it.Dclass,
                                          string.IsNullOrEmpty(it.Key) ? null : it.Key,
                                          string.IsNullOrEmpty(it.Unit) ? null : it.Unit);
            it.Added = true;
            Apply();
            await DisplayAlert("MQTT", $"\"{name.Trim()}\" añadido.\nTopic: {it.StateTopic}", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.Message, "OK");
        }
    }
}

/// <summary>Grupo de entidades MQTT por aparato (cabecera del CollectionView agrupado).</summary>
public class MqttDeviceGroup : List<MultiRfApp.Services.MqttCatalogEntry>
{
    public string Name { get; }
    public MqttDeviceGroup(string name, IEnumerable<MultiRfApp.Services.MqttCatalogEntry> items)
        : base(items.ToList()) => Name = name;
}
