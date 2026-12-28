using Microsoft.Extensions.Logging;
using MultiRfApp.Services;
using MultiRfApp.Views;

namespace MultiRfApp;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		// Servicios
		builder.Services.AddSingleton<HubClient>();
		builder.Services.AddSingleton<HaMqttBrowser>();

		// Paginas con dependencias (las demas son parameterless y las crea el Shell)
		builder.Services.AddTransient<RemotesPage>();
		builder.Services.AddTransient<ControlPage>();
		builder.Services.AddTransient<RemoteSettingsPage>();
		builder.Services.AddTransient<SettingsPage>();
		builder.Services.AddTransient<DevicesPage>();
		builder.Services.AddTransient<RulesPage>();
		builder.Services.AddTransient<RuleEditPage>();
		builder.Services.AddTransient<GroupsPage>();
		builder.Services.AddTransient<GroupMembersPage>();
		builder.Services.AddTransient<VarsPage>();
		builder.Services.AddTransient<AddPage>();
		builder.Services.AddTransient<AddManualPage>();
		builder.Services.AddTransient<CapturePage>();
		builder.Services.AddTransient<BrowseMqttPage>();
		builder.Services.AddTransient<SettingsHubPage>();
		builder.Services.AddTransient<SettingsMqttPage>();
		builder.Services.AddTransient<SettingsDiagPage>();
		builder.Services.AddTransient<SettingsTimePage>();
		builder.Services.AddTransient<SettingsBlePage>();
		builder.Services.AddTransient<SettingsRemotePage>();
		builder.Services.AddTransient<SettingsThemePage>();
		builder.Services.AddTransient<DeviceIconPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
