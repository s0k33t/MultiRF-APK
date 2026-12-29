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

#if ANDROID
		// Switch RFNexus: pista granate al activar, gris visible al desactivar (antes, con el
		// off, track y bola blancos se fundían con el fondo claro). Bola siempre blanca.
		Microsoft.Maui.Handlers.SwitchHandler.Mapper.AppendToMapping("RfNexusSwitch", (handler, view) =>
		{
			bool dark = Application.Current?.RequestedTheme == AppTheme.Dark;
			var states = new int[][]
			{
				new int[] {  Android.Resource.Attribute.StateChecked },
				new int[] { -Android.Resource.Attribute.StateChecked },
			};
			var track = new Android.Content.Res.ColorStateList(states, new int[]
			{
				Microsoft.Maui.Graphics.Color.FromArgb("#B94054").ToInt(),
				Microsoft.Maui.Graphics.Color.FromArgb(dark ? "#5A5C6A" : "#C9C1BD").ToInt(),
			});
			var thumb = new Android.Content.Res.ColorStateList(states, new int[]
			{
				Microsoft.Maui.Graphics.Colors.White.ToInt(),
				Microsoft.Maui.Graphics.Colors.White.ToInt(),
			});
			if (handler.PlatformView is Android.Widget.Switch s) { s.TrackTintList = track; s.ThumbTintList = thumb; }
			else if (handler.PlatformView is AndroidX.AppCompat.Widget.SwitchCompat sc) { sc.TrackTintList = track; sc.ThumbTintList = thumb; }
		});
#endif

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
