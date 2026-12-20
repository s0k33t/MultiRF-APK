using Microsoft.Extensions.DependencyInjection;

namespace MultiRfApp;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Light;   // look consistente: no seguir el modo oscuro del sistema
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}