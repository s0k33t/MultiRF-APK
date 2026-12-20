using System.Linq;
using MultiRfApp.Models;
using MultiRfApp.Services;

namespace MultiRfApp.Views;

[QueryProperty(nameof(GroupId), "id")]
[QueryProperty(nameof(MembersCsv), "members")]
public partial class GroupMembersPage : ContentPage
{
    readonly HubClient _hub;
    List<MemberPick> _picks = new();

    public string GroupId { get; set; } = "";
    public string MembersCsv { get; set; } = "";

    public GroupMembersPage(HubClient hub)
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
            var remotes = await _hub.GetRemotesAsync();
            var sel = (MembersCsv ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => int.TryParse(x, out var n) ? n : -1)
                .ToHashSet();

            _picks = remotes.Select(r => new MemberPick(r, sel.Contains(r.Id))).ToList();
            List.ItemsSource = _picks;
            ApplyFamilyLock();   // si ya hay miembros (editar), fija la familia y desactiva los incompatibles
        }
        catch (Exception ex)
        {
            await DisplayAlert("Sin conexión", $"No se pudo cargar los mandos.\n{ex.Message}", "OK");
        }
    }

    // El primer mando seleccionado fija la familia (movimiento 0/2/3/4 vs un botón).
    // Mientras haya alguno elegido, los de otra familia quedan deshabilitados (atenuados).
    void OnPick(object? sender, ToggledEventArgs e) => ApplyFamilyLock();

    void ApplyFamilyLock()
    {
        int? active = _picks.FirstOrDefault(p => p.Selected)?.Family;
        foreach (var p in _picks)
            p.Enabled = active is null || p.Family == active;
    }

    async void OnSave(object? sender, EventArgs e)
    {
        if (!int.TryParse(GroupId, out var gid)) { await DisplayAlert("Error", "Grupo inválido.", "OK"); return; }
        var ids = _picks.Where(p => p.Selected).Select(p => p.Id);
        try
        {
            await _hub.SetGroupMembersAsync(gid, ids);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex) { await DisplayAlert("Error", ex.Message, "OK"); }
    }
}
