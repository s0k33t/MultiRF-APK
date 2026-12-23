using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

/// <summary>Ajustes AVANZADOS por mando (contador rolling + enlace: repeticiones/potencia/offset).
/// Pensado para el dueño; se ocultará en la versión recortada para clientes finales.</summary>
[QueryProperty(nameof(RemoteIdStr), "id")]
[QueryProperty(nameof(RemoteName), "name")]
public partial class RemoteSettingsPage : ContentPage
{
    readonly HubClient _hub;
    int _id;

    public string RemoteIdStr { set { int.TryParse(value, out _id); } }
    public string RemoteName { set { Title = Uri.UnescapeDataString(value ?? "Ajustes del mando"); } }

    public RemoteSettingsPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            var r = (await _hub.GetRemotesAsync()).FirstOrDefault(x => x.Id == _id);
            if (r is null) { Head.Text = "Mando no encontrado."; return; }
            Head.Text = $"{(string.IsNullOrWhiteSpace(r.Name) ? $"Mando {r.Id}" : r.Name)} · {ProtoNames.Of(r.Proto)} · {r.Serial}";
            ERolling.Text = r.Rolling.ToString();
            EReps.Text = r.Reps.ToString();
            ETx.Text = r.Txpower.ToString();
            EFoff.Text = r.Foff.ToString();
        }
        catch (Exception ex) { Head.Text = $"Sin conexión: {ex.Message}"; }
    }

    async void OnSave(object? sender, EventArgs e)
    {
        try
        {
            Status.Text = "Guardando…";
            if (long.TryParse(ERolling.Text, out var roll))
                await _hub.SetRollingAsync(_id, roll);

            int? reps = int.TryParse(EReps.Text, out var rp) ? rp : (int?)null;
            int? tx = int.TryParse(ETx.Text, out var tv) ? tv : (int?)null;
            int? foff = int.TryParse(EFoff.Text, out var fv) ? fv : (int?)null;
            await _hub.SetLinkAsync(_id, reps, tx, foff);

            Status.Text = "Guardado.";
        }
        catch (Exception ex) { Status.Text = $"Error: {ex.Message}"; }
    }
}
