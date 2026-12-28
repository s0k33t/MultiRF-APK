using System.Linq;
using MultiRfApp.Models;

namespace MultiRfApp.Services;

/// <summary>Alta de un mando detectado por RX (clonado pasivo). Lo comparten la pantalla
/// Añadir y Dispositivos ("Detectados cerca") para no duplicar la lógica.</summary>
public static class RemoteAdd
{
    public static async Task<bool> SaveAsync(Page page, HubClient hub, RfRemoteVm vm)
    {
        if (!vm.Ready) return false;

        // KeeLoq con MK compartida (p.ej. Allmatic/Apil/Beninca): el RX no puede saber cual es,
        // asi que al guardar dejamos que el usuario elija la marca real (solo cambia el badge).
        int chosenVariant = vm.Variant;
        if (vm.Proto == ProtoNames.KEELOQ)
        {
            var brands = BrandCatalog.KeeloqGroupBrands(vm.Variant);
            if (brands.Count > 1)
            {
                var pick = await page.DisplayActionSheet("¿Qué marca es?", "Cancelar", null,
                    brands.Select(b => b.Name).ToArray());
                if (string.IsNullOrEmpty(pick) || pick == "Cancelar") return false;
                var hit = brands.FirstOrDefault(b => b.Name == pick);
                if (hit.Name != null) chosenVariant = hit.Variant;
            }
        }

        var name = await page.DisplayPromptAsync("Guardar mando", "Nombre:", maxLength: 23);
        if (string.IsNullOrWhiteSpace(name)) return false;

        // V2 y BFT van forzados a "un botón" (el firmware lo impone igualmente).
        int kind;
        if (vm.Proto == ProtoNames.V2 || vm.Proto == ProtoNames.BFT)
            kind = 1;
        else
        {
            kind = await AskKind(page);
            if (kind < 0) return false;
        }

        // Rolling: se manda salvo en protos de código FIJO (Ditec, Came, AOK).
        long? rolling = (vm.Proto == ProtoNames.DITEC || vm.Proto == ProtoNames.CAME || vm.Proto == ProtoNames.AOK)
            ? (long?)null : vm.Rolling;
        int? btn = vm.Proto == ProtoNames.V2 ? vm.Button : (int?)null;
        int? variant = chosenVariant;                                // marca elegida (o la detectada)
        string? seed = (vm.Proto == ProtoNames.BFT && vm.SeedHex != "0") ? vm.SeedHex : null;

        try
        {
            await hub.AddRemoteAsync(name.Trim(), vm.Proto, kind, vm.SerialHex, rolling, btn, variant, seed);
            return true;
        }
        catch (Exception ex)
        {
            await page.DisplayAlert("Error", ex.Message, "OK");
            return false;
        }
    }

    static async Task<int> AskKind(Page page)
    {
        var pick = await page.DisplayActionSheet("Tipo de mando", "Cancelar", null, Kinds.Labels.ToArray());
        if (string.IsNullOrEmpty(pick) || pick == "Cancelar") return -1;
        var found = Kinds.All.FirstOrDefault(x => x.Label == pick);
        return found.Label == null ? 0 : found.K;
    }
}
