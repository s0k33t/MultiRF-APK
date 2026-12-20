using MultiRfApp.Views;

namespace MultiRfApp;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Sub-vistas (navegacion push, fuera de tabs/flyout): mismas jerarquias que la web.
        Routing.RegisterRoute("control", typeof(ControlPage));    // tocar un mando -> control
        Routing.RegisterRoute("ruleedit", typeof(RuleEditPage));  // Automatizaciones -> editor
        Routing.RegisterRoute("freq", typeof(FreqPage));          // Ajustes -> frecuencia
    }
}
