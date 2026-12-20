using MultiRfApp.Views;

namespace MultiRfApp;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Sub-vistas con navegacion push (apilan sobre el tab actual: flecha de volver + back Android).
        Routing.RegisterRoute("control", typeof(ControlPage));    // tocar un mando -> control
        Routing.RegisterRoute("ruleedit", typeof(RuleEditPage));  // Automatizaciones -> editor
        Routing.RegisterRoute("freq", typeof(FreqPage));          // Ajustes -> frecuencia

        // Items del menu hamburguesa (antes eran FlyoutItem = raices; ahora son push).
        Routing.RegisterRoute("add", typeof(AddPage));
        Routing.RegisterRoute("groups", typeof(GroupsPage));
        Routing.RegisterRoute("vars", typeof(VarsPage));
        Routing.RegisterRoute("settings", typeof(SettingsPage));
    }

    async void OnMenuAdd(object? sender, EventArgs e) => await Open("add");
    async void OnMenuGroups(object? sender, EventArgs e) => await Open("groups");
    async void OnMenuVars(object? sender, EventArgs e) => await Open("vars");
    async void OnMenuSettings(object? sender, EventArgs e) => await Open("settings");

    async Task Open(string route)
    {
        FlyoutIsPresented = false;   // cierra el hamburguesa al entrar
        await GoToAsync(route);
    }
}
