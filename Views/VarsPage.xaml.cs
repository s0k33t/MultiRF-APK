using System.Globalization;
using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class VarsPage : ContentPage
{
    readonly HubClient _hub;

    public VarsPage(HubClient hub)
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
            var vars = await _hub.GetVarsAsync();
            List.ItemsSource = vars.Select(v => new VarVm(v)).ToList();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Sin conexión", $"No se pudo hablar con el hub.\n{ex.Message}", "OK");
        }
        finally { Refresh.IsRefreshing = false; }
    }

    async void OnRefresh(object? sender, EventArgs e) => await Load();

    static VarVm? Vm(object? sender) => (sender as BindableObject)?.BindingContext as VarVm;

    async void OnToggle(object? sender, ToggledEventArgs e)
    {
        if (Vm(sender) is not { } vm) return;
        if (e.Value == vm.BoolValue) return;   // set inicial del binding
        vm.BoolValue = e.Value;
        try { await _hub.SetVarValueAsync(vm.Id, e.Value ? 1 : 0); }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async void OnMenu(object? sender, EventArgs e)
    {
        if (Vm(sender) is not { } vm) return;

        // Los numericos pueden editar valor; los bool se cambian con el switch.
        var a = vm.IsNum
            ? await DisplayActionSheet(vm.Name, "Cancelar", null, "Editar valor", "Renombrar", "Borrar")
            : await DisplayActionSheet(vm.Name, "Cancelar", null, "Renombrar", "Borrar");

        if (a == "Editar valor")
        {
            var txt = await DisplayPromptAsync("Editar valor", "Nuevo valor:", keyboard: Keyboard.Numeric,
                                               initialValue: vm.Value.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(txt) &&
                double.TryParse(txt.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            {
                await _hub.SetVarValueAsync(vm.Id, val);
                await Load();
            }
        }
        else if (a == "Renombrar")
        {
            var nn = await DisplayPromptAsync("Renombrar variable", "Nuevo nombre:", initialValue: vm.Name);
            if (!string.IsNullOrWhiteSpace(nn)) { await _hub.RenameVarAsync(vm.Id, nn.Trim()); await Load(); }
        }
        else if (a == "Borrar")
        {
            if (await DisplayAlert("Borrar variable", $"¿Borrar \"{vm.Name}\"?", "Borrar", "Cancelar"))
            {
                await _hub.DeleteVarAsync(vm.Id);
                await Load();
            }
        }
    }

    async void OnCreate(object? sender, EventArgs e)
    {
        var nm = await DisplayPromptAsync("Nueva variable", "Nombre:");
        if (string.IsNullOrWhiteSpace(nm)) return;

        var t = await DisplayActionSheet("Tipo", "Cancelar", null, "On / Off", "Número");
        if (string.IsNullOrEmpty(t) || t == "Cancelar") return;
        int type = t == "Número" ? 1 : 0;

        bool persist = await DisplayAlert("Persistencia",
            "¿Debe sobrevivir al reinicio del hub?", "Persistente", "Volátil");

        await _hub.CreateVarAsync(nm.Trim(), type, persist ? 1 : 0);
        await Load();
    }
}
