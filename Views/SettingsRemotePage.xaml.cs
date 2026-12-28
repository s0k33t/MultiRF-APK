using Microsoft.Maui.Storage;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes › Acceso remoto: hyperion por MQTT+TLS (modo local/remoto/auto, host,
/// credenciales, hub_id y CA). Se guarda en HubConfig; la clave va a SecureStorage.
/// Nota: de momento es util como debug; acabara fuera del alcance del usuario final.</summary>
public partial class SettingsRemotePage : ContentPage
{
    public SettingsRemotePage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadRemote();
    }

    void LoadRemote()
    {
        RemHost.Text  = HubConfig.RemoteHost;
        RemPort.Text  = HubConfig.RemotePort.ToString();
        RemUser.Text  = HubConfig.RemoteUser;
        RemHubId.Text = HubConfig.RemoteHubId;
        RemCa.Text    = HubConfig.RemoteCaPem;
        RemPass.Text  = "";   // la clave no se muestra; vacio = no se toca
        RemMode.SelectedIndex = HubConfig.Mode switch { "remote" => 1, "auto" => 2, _ => 0 };
        RemStatus.Text = $"Modo actual: {HubConfig.Mode}.";
    }

    async void OnSaveRemote(object? sender, EventArgs e)
    {
        HubConfig.RemoteHost  = (RemHost.Text ?? "").Trim();
        HubConfig.RemotePort  = (int.TryParse((RemPort.Text ?? "").Trim(), out var p) && p > 0 && p < 65536) ? p : 8883;
        HubConfig.RemoteUser  = (RemUser.Text ?? "").Trim();
        HubConfig.RemoteHubId = (RemHubId.Text ?? "").Trim();
        HubConfig.RemoteCaPem = (RemCa.Text ?? "").Trim();
        HubConfig.Mode = RemMode.SelectedIndex switch { 1 => "remote", 2 => "auto", _ => "local" };

        var pass = RemPass.Text ?? "";
        if (pass.Length > 0)
            try { await SecureStorage.Default.SetAsync("remote_pass", pass); } catch { /* sin keystore */ }
        RemPass.Text = "";

        RemStatus.Text = $"Guardado. Modo: {HubConfig.Mode}.";
        await DisplayAlert("Acceso remoto", "Guardado. Se usa en la próxima petición.", "OK");
    }
}
