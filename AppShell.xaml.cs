using System.Linq;
using MultiRfApp.Views;

namespace MultiRfApp;

public partial class AppShell : Shell
{
    bool _navigating;

    public AppShell()
    {
        InitializeComponent();

        // Sub-vistas con navegacion push (apilan sobre el tab actual: flecha de volver + back Android).
        Routing.RegisterRoute("control", typeof(ControlPage));    // tocar un mando -> control
        Routing.RegisterRoute("remotesettings", typeof(RemoteSettingsPage)); // Mandos ⋯ -> ajustes avanzados
        Routing.RegisterRoute("ruleedit", typeof(RuleEditPage));  // Automatizaciones -> editor
        Routing.RegisterRoute("freq", typeof(FreqPage));          // Ajustes -> frecuencia

        // Items del menu hamburguesa (antes eran FlyoutItem = raices; ahora son push).
        Routing.RegisterRoute("add", typeof(AddPage));
        Routing.RegisterRoute("groups", typeof(GroupsPage));
        Routing.RegisterRoute("vars", typeof(VarsPage));
        Routing.RegisterRoute("settings", typeof(SettingsPage));
        Routing.RegisterRoute("sethub", typeof(SettingsHubPage));       // Ajustes -> Hub + Sistema + OTA
        Routing.RegisterRoute("setmqtt", typeof(SettingsMqttPage));     // Ajustes -> MQTT
        Routing.RegisterRoute("setdiag", typeof(SettingsDiagPage));     // Ajustes -> Diagnostico + freqcal
        Routing.RegisterRoute("settime", typeof(SettingsTimePage));     // Ajustes -> Hora y ubicacion
        Routing.RegisterRoute("setble", typeof(SettingsBlePage));       // Ajustes -> Bluetooth
        Routing.RegisterRoute("setremote", typeof(SettingsRemotePage)); // Ajustes -> Acceso remoto
        Routing.RegisterRoute("settema", typeof(SettingsThemePage));    // Ajustes -> Tema (claro/oscuro/auto)
        Routing.RegisterRoute("groupmembers", typeof(GroupMembersPage));   // Grupos -> editor de miembros
        Routing.RegisterRoute("addmanual", typeof(AddManualPage));         // Añadir -> alta manual
        Routing.RegisterRoute("capture", typeof(CapturePage));             // Añadir -> clonar por marca
        Routing.RegisterRoute("browsemqtt", typeof(BrowseMqttPage));        // Dispositivos -> explorar sensores MQTT de HA
        Routing.RegisterRoute("deviceicon", typeof(DeviceIconPage));        // Dispositivos ⋯ -> icono del sensor
    }

    async void OnMenuAdd(object? sender, EventArgs e) => await Open("add");
    async void OnMenuGroups(object? sender, EventArgs e) => await Open("groups");
    async void OnMenuVars(object? sender, EventArgs e) => await Open("vars");
    async void OnMenuSettings(object? sender, EventArgs e) => await Open("settings");

    async Task Open(string route)
    {
        if (_navigating) return;      // doble toque rapido
        _navigating = true;
        try
        {
            FlyoutIsPresented = false;    // cierra el hamburguesa al entrar

            // Si ya estas en esa pantalla, no la reabras (evita 3 "Ajustes" apilados).
            var last = CurrentState.Location?.OriginalString?.TrimEnd('/').Split('/').LastOrDefault();
            if (last == route) return;

            // Si venias de otra pantalla del menu, vuelve a la raiz del tab antes de apilar la nueva.
            while (Navigation.NavigationStack.Count > 1)
                await GoToAsync("..");

            await GoToAsync(route);
        }
        finally { _navigating = false; }
    }

    // Las paginas del menu hamburguesa (Anadir/Grupos/Variables/Ajustes) se apilan (push) sobre el
    // tab activo. Si cambiabas de tab y volvias, esa pagina seguia "pegada" al tab. Al cambiar de
    // tab devolvemos el tab que queda activo a su raiz, para que no arrastre lo abierto desde el menu.
    protected override void OnNavigated(ShellNavigatedEventArgs args)
    {
        base.OnNavigated(args);
        if (args.Source != ShellNavigationSource.ShellSectionChanged
            && args.Source != ShellNavigationSource.ShellItemChanged)
            return;
        var nav = Navigation;
        var stack = nav?.NavigationStack;
        if (stack is null || stack.Count <= 1) return;
        // Solo las paginas abiertas desde el menu hamburguesa se resetean al cambiar de tab; los
        // drill-downs (Control, editor de automatizacion, ajustes avanzados) se mantienen. Open()
        // vacia el tab antes de apilar una pagina de menu, asi que la de menu es la 1a apilada.
        var firstPushed = stack[1];
        if (firstPushed is AddPage or GroupsPage or VarsPage or SettingsPage)
            Dispatcher.Dispatch(async () => { try { await nav.PopToRootAsync(false); } catch { /* best-effort */ } });
    }
}
