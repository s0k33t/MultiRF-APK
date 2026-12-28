using Android.App;
using Android.Content.PM;
using Android.OS;

namespace MultiRfApp;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnResume()
    {
        base.OnResume();
        // La ventana ya existe aqui: aplica el color de barras segun el tema efectivo.
        (Microsoft.Maui.Controls.Application.Current as App)?.UpdateNativeBars();
    }
}
