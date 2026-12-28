using System.Linq;
using Microsoft.Maui.Storage;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

public partial class RemotesPage : ContentPage
{
    readonly HubClient _hub;
    string _sig = "";          // firma de lo pintado: no reconstruir si no cambio (no salta el scroll)
    string _appliedView = "";  // modo de vista ya aplicado al CollectionView

    public RemotesPage(HubClient hub)
    {
        InitializeComponent();
        _hub = hub;
    }

    static string RemotesView => Preferences.Get("remotes_view", "lista");

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        ApplyViewMode();   // por si cambio el ajuste de vista en Ajustes
        await Load();
    }

    /// <summary>Fija layout + plantilla del CUERPO (mandos) segun el ajuste. Los grupos (cabecera)
    /// van siempre en mosaico. Si el modo cambia, fuerza repintar (resetea la firma).</summary>
    void ApplyViewMode()
    {
        var view = RemotesView;
        if (view == _appliedView) return;
        _appliedView = view;
        if (view == "mosaico")
        {
            List.ItemsLayout = new GridItemsLayout(2, ItemsLayoutOrientation.Vertical)
            {
                VerticalItemSpacing = 8,
                HorizontalItemSpacing = 8,
            };
            List.ItemTemplate = (DataTemplate)Resources["TplRemoteTile"];
        }
        else
        {
            List.ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical);
            List.ItemTemplate = (DataTemplate)Resources["TplRemoteRow"];
        }
        _sig = "";   // cambio de plantilla -> hay que reasignar ItemsSource
    }

    async Task Load()
    {
        try
        {
            var remotesTask = _hub.GetRemotesAsync();
            var groupsTask = _hub.GetGroupsAsync();
            await Task.WhenAll(remotesTask, groupsTask);

            // Familia del grupo: de un boton (kind 1) si todos sus miembros (mandos) son kind 1.
            var kindById = remotesTask.Result.ToDictionary(r => r.Id, r => r.Kind);
            bool GrupoPulso(GroupDto g)
            {
                var ks = (g.Members ?? new()).Where(kindById.ContainsKey).Select(id => kindById[id]).ToList();
                return ks.Count > 0 && ks.All(k => k == 1);
            }

            var groups = groupsTask.Result.Select(g => new RemoteListItemVm(g, GrupoPulso(g))).ToList();
            var mandos = remotesTask.Result.Select(r => new RemoteListItemVm(r)).ToList();

            // Firma por modo + grupos + mandos. Si no cambio nada, no reasignes (no salta el scroll).
            var sig = _appliedView + "#"
                    + string.Join("|", groups.Select(v => $"g{v.Id}:{v.Name}")) + "#"
                    + string.Join("|", mandos.Select(v => $"r{v.Id}:{v.Name}:{v.IconSource}"));
            if (sig == _sig && List.ItemsSource != null) return;
            _sig = sig;

            BindableLayout.SetItemsSource(GroupsFlex, groups);
            GroupsHeader.IsVisible = groups.Count > 0;
            MandosTitle.IsVisible = mandos.Count > 0;
            List.ItemsSource = mandos;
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

    // Tap en un MANDO (cuerpo del CollectionView).
    async void OnSelect(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is RemoteListItemVm vm)
        {
            if (sender is CollectionView cv) cv.SelectedItem = null;   // permite re-tocar el mismo
            await Shell.Current.GoToAsync($"control?id={vm.Id}&name={Uri.EscapeDataString(vm.Name)}&kind={vm.Kind}&proto={vm.Proto}");
        }
    }

    // Tap en un GRUPO (baldosa de la cabecera).
    async void OnGroupTap(object? sender, TappedEventArgs e)
    {
        // Segun version de MAUI, sender puede ser el Border o el propio TapGestureRecognizer.
        var ctx = (sender as BindableObject)?.BindingContext
               ?? ((sender as GestureRecognizer)?.Parent as BindableObject)?.BindingContext;
        if (ctx is not RemoteListItemVm vm) return;
        await Shell.Current.GoToAsync($"control?id={vm.Id}&name={Uri.EscapeDataString(vm.Name)}&kind={vm.Kind}&proto=0&grp=1");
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
