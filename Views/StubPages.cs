namespace MultiRfApp.Views;

/* Stubs navegables en C# puro (sin XAML) para tener el esqueleto completo cuanto antes.
 * Se iran rellenando pantalla a pantalla. Cada una dice su endpoint de la API. */

public class DevicesPage : ContentPage { public DevicesPage() { Title = "Dispositivos"; Content = Stub.Body("Dispositivos", "GET /api/devices · /api/ble · /api/rf"); } }
public class RulesPage : ContentPage { public RulesPage() { Title = "Automatizaciones"; Content = Stub.Body("Automatizaciones", "GET /api/rules"); } }
public class AddPage : ContentPage { public AddPage() { Title = "Añadir mando"; Content = Stub.Body("Añadir mando", "GET /api/rfremotes · GET /api/new_serial · POST /api/remotes"); } }
public class GroupsPage : ContentPage { public GroupsPage() { Title = "Grupos"; Content = Stub.Body("Grupos", "GET /api/groups"); } }
public class VarsPage : ContentPage { public VarsPage() { Title = "Variables"; Content = Stub.Body("Variables", "GET /api/vars"); } }
public class SettingsPage : ContentPage { public SettingsPage() { Title = "Ajustes"; Content = Stub.Body("Ajustes", "/api/hub/time · /api/hub/freqcal · /api/reboot"); } }

public class ControlPage : ContentPage { public ControlPage() { Title = "Control"; Content = Stub.Body("Control del mando", "POST /api/covers/cmd (próximamente)"); } }
public class RuleEditPage : ContentPage { public RuleEditPage() { Title = "Regla"; Content = Stub.Body("Editor de regla", "POST /api/rules (próximamente)"); } }
public class FreqPage : ContentPage { public FreqPage() { Title = "Frecuencia"; Content = Stub.Body("Ajustes de frecuencia", "/api/hub/freqcal (próximamente)"); } }

static class Stub
{
    public static View Body(string title, string sub) => new VerticalStackLayout
    {
        Padding = 24,
        Spacing = 10,
        VerticalOptions = LayoutOptions.Center,
        Children =
        {
            new Label { Text = title, FontSize = 22, HorizontalOptions = LayoutOptions.Center },
            new Label { Text = sub, FontSize = 13, TextColor = Colors.Gray,
                        HorizontalOptions = LayoutOptions.Center, HorizontalTextAlignment = TextAlignment.Center }
        }
    };
}
