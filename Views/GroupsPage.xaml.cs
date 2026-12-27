using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class GroupsPage : ContentPage
{
    readonly HubClient _hub;

    public GroupsPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();   // tambien refresca al volver del editor de miembros
    }

    async Task Load()
    {
        try
        {
            var groupsTask = _hub.GetGroupsAsync();
            var remotesTask = _hub.GetRemotesAsync();
            await Task.WhenAll(groupsTask, remotesTask);

            var names = remotesTask.Result.ToDictionary(
                r => r.Id,
                r => string.IsNullOrWhiteSpace(r.Name) ? $"Mando {r.Id}" : r.Name);

            // Familia del grupo: de un boton (kind 1) si todos sus miembros lo son.
            var kinds = remotesTask.Result.ToDictionary(r => r.Id, r => r.Kind);
            bool Pulso(GroupDto g)
            {
                var ks = (g.Members ?? new()).Where(kinds.ContainsKey).Select(id => kinds[id]).ToList();
                return ks.Count > 0 && ks.All(k => k == 1);
            }

            List.ItemsSource = groupsTask.Result.Select(g => new GroupVm(g, names, Pulso(g))).ToList();
        }
        catch (Exception ex)
        {
            await DisplayAlert("Sin conexión", $"No se pudo hablar con el hub.\n{ex.Message}", "OK");
        }
        finally { Refresh.IsRefreshing = false; }
    }

    async void OnRefresh(object? sender, EventArgs e) => await Load();

    static GroupVm? Vm(object? sender) => (sender as BindableObject)?.BindingContext as GroupVm;

    async void OnUp(object? sender, EventArgs e) { if (Vm(sender) is { } g) await Fire(g.Id, "up"); }
    async void OnStop(object? sender, EventArgs e) { if (Vm(sender) is { } g) await Fire(g.Id, "stop"); }
    async void OnDown(object? sender, EventArgs e) { if (Vm(sender) is { } g) await Fire(g.Id, "down"); }
    async void OnPulse(object? sender, EventArgs e) { if (Vm(sender) is { } g) await Fire(g.Id, "pulse"); }

    async Task Fire(int id, string cmd)
    {
        try { await _hub.GroupTxAsync(id, cmd); }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }

    async void OnMenu(object? sender, EventArgs e)
    {
        if (Vm(sender) is not { } g) return;
        var a = await DisplayActionSheet(g.Name, "Cancelar", null, "Miembros", "Renombrar", "Borrar");
        if (a == "Miembros")
        {
            await Shell.Current.GoToAsync($"groupmembers?id={g.Id}&members={g.MemberCsv}");
        }
        else if (a == "Renombrar")
        {
            var nn = await DisplayPromptAsync("Renombrar grupo", "Nuevo nombre:", initialValue: g.Name);
            if (!string.IsNullOrWhiteSpace(nn)) { await _hub.RenameGroupAsync(g.Id, nn.Trim()); await Load(); }
        }
        else if (a == "Borrar")
        {
            if (await DisplayAlert("Borrar grupo", $"¿Borrar \"{g.Name}\"? No afecta a los mandos.", "Borrar", "Cancelar"))
            {
                await _hub.DeleteGroupAsync(g.Id);
                await Load();
            }
        }
    }

    async void OnCreate(object? sender, EventArgs e)
    {
        var nm = await DisplayPromptAsync("Nuevo grupo", "Nombre:");
        if (!string.IsNullOrWhiteSpace(nm)) { await _hub.CreateGroupAsync(nm.Trim()); await Load(); }
    }
}
