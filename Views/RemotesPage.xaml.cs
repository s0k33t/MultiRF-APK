using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class RemotesPage : ContentPage
{
    readonly HubClient _hub;
    string _sig = "";   // firma de la lista pintada: no reconstruir si no cambio (no salta el scroll)

    public RemotesPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Load();
    }

    async Task Load()
    {
        try
        {
            // Mandos y grupos en la MISMA lista: los grupos primero (badge "Grupo"), luego los
            // mandos. Asi se controla un grupo desde aqui sin ir a la pestaña de Grupos.
            var remotesTask = _hub.GetRemotesAsync();
            var groupsTask = _hub.GetGroupsAsync();
            await Task.WhenAll(remotesTask, groupsTask);

            var items = new List<RemoteListItemVm>();
            // Familia del grupo: de un boton (kind 1) si todos sus miembros (mandos) son kind 1.
            var kindById = remotesTask.Result.ToDictionary(r => r.Id, r => r.Kind);
            bool GrupoPulso(GroupDto g)
            {
                var ks = (g.Members ?? new()).Where(kindById.ContainsKey).Select(id => kindById[id]).ToList();
                return ks.Count > 0 && ks.All(k => k == 1);
            }
            items.AddRange(groupsTask.Result.Select(g => new RemoteListItemVm(g, GrupoPulso(g))));
            items.AddRange(remotesTask.Result.Select(r => new RemoteListItemVm(r)));

            // Si la lista es identica a la pintada (p.ej. al volver de Control), NO reasignes
            // ItemsSource: reconstruirla tira el scroll arriba. Firma por tipo+id+nombre.
            var sig = string.Join("|", items.Select(v => $"{(v.IsGroup ? "g" : "r")}{v.Id}:{v.Name}"));
            if (sig == _sig && List.ItemsSource != null) return;
            _sig = sig;
            List.ItemsSource = items;
        }
        catch (Exception ex)
        {
            await DisplayAlert("Sin conexión", $"No se pudo hablar con el hub.\n{ex.Message}", "OK");
        }
        finally
        {
            Refresh.IsRefreshing = false;
        }
    }

    async void OnRefresh(object? sender, EventArgs e) => await Load();

    // FAB -> crear un mando nuevo (landing "Anadir mando").
    async void OnAdd(object? sender, EventArgs e) => await Shell.Current.GoToAsync("add");

    async void OnSelect(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is RemoteListItemVm vm)
        {
            if (sender is CollectionView cv) cv.SelectedItem = null;   // permite re-tocar el mismo
            if (vm.IsGroup)
                await Shell.Current.GoToAsync($"control?id={vm.Id}&name={Uri.EscapeDataString(vm.Name)}&kind={vm.Kind}&proto=0&grp=1");
            else
                await Shell.Current.GoToAsync($"control?id={vm.Id}&name={Uri.EscapeDataString(vm.Name)}&kind={vm.Kind}&proto={vm.Proto}");
        }
    }

    async void OnMenu(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not RemoteListItemVm vm) return;
        if (vm.IsGroup) return;   // los grupos se gestionan en su pestaña; aqui solo se controlan
        var a = await DisplayActionSheet(vm.Name, "Cancelar", null, "Ajustes avanzados", "Renombrar", "Borrar");
        if (a == "Ajustes avanzados")
        {
            await Shell.Current.GoToAsync($"remotesettings?id={vm.Id}&name={Uri.EscapeDataString(vm.Name)}");
        }
        else if (a == "Renombrar")
        {
            var nn = await DisplayPromptAsync("Renombrar mando", "Nuevo nombre:", initialValue: vm.Name, maxLength: 23);
            if (!string.IsNullOrWhiteSpace(nn)) { await _hub.RenameRemoteAsync(vm.Id, nn.Trim()); await Load(); }
        }
        else if (a == "Borrar")
        {
            if (await DisplayAlert("Borrar mando",
                    $"¿Borrar \"{vm.Name}\"? Solo lo quita del hub; no desenrola el mando del motor.",
                    "Borrar", "Cancelar"))
            {
                await _hub.DeleteRemoteAsync(vm.Id);
                await Load();
            }
        }
    }
}
