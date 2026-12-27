using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class RulesPage : ContentPage
{
    readonly HubClient _hub;

    public RulesPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _hub.OnRemoteRule -= OnPushRule;   // F3: toggle de regla al vuelo (idempotente)
        _hub.OnRemoteRule += OnPushRule;
        await Load();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _hub.OnRemoteRule -= OnPushRule;
    }

    // F3: el hub empujo un cambio de estado de regla -> mueve el switch EN SITIO (sin recargar).
    void OnPushRule(int id, bool activa)
    {
        Dispatcher.Dispatch(() =>
        {
            if (List.ItemsSource is IEnumerable<RuleVm> vms)
                foreach (var vm in vms)
                    if (vm.Id == id) { vm.IsActive = activa; break; }
        });
    }

    async Task Load()
    {
        try
        {
            var rules = await _hub.GetRulesAsync();
            List.ItemsSource = rules.Select(r => new RuleVm(r)).ToList();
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

    async void OnToggle(object? sender, ToggledEventArgs e)
    {
        if (sender is Switch sw && sw.BindingContext is RuleVm vm)
        {
            if (e.Value == vm.IsActive) return;   // set inicial del binding, no es accion del usuario
            vm.IsActive = e.Value;
            try { await _hub.SetRuleActiveAsync(vm.Id, e.Value); }
            catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
        }
    }

    async void OnRelease(object? sender, EventArgs e)
    {
        if (sender is Button b && b.BindingContext is RuleVm vm)
        {
            try
            {
                await _hub.ReleaseRuleAsync(vm.Id);
                await Load();   // refresca el estado de enclavamiento
            }
            catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
        }
    }

    // Tap en la tarjeta -> editar esa regla.
    async void OnEdit(object? sender, EventArgs e)
    {
        if (sender is Element el && el.BindingContext is RuleVm vm)
            await Shell.Current.GoToAsync($"ruleedit?id={vm.Id}");
    }

    // FAB -> crear una regla nueva.
    async void OnAdd(object? sender, EventArgs e)
        => await Shell.Current.GoToAsync("ruleedit");
}
