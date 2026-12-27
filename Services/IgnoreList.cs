using Microsoft.Maui.Storage;

namespace MultiRfApp.Services;

/// <summary>
/// Lista de "ignorados" (local, por movil): detectados RF que NO son del cliente — mandos o
/// sensores del vecino (433 u 868) que no queremos ver en bucle en Dispositivos. Se guarda en
/// Preferences. La clave es el `Key` estable del DeviceVm (sensor "r.."/"b..", mando
/// "m&lt;proto&gt;:&lt;serial&gt;"), asi no hay que inventar otro identificador. Cada entrada lleva
/// una etiqueta legible para poder quitarla sin ver claves crudas. Es reversible: el usuario puede
/// sacar algo del ignore si lo marco por error.
/// </summary>
public static class IgnoreList
{
    const string K = "ignored_rf";

    static List<(string key, string label)> Load()
    {
        var raw = Preferences.Get(K, "");
        var list = new List<(string, string)>();
        foreach (var line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var t = line.Split('\t');
            list.Add((t[0], t.Length > 1 ? t[1] : t[0]));
        }
        return list;
    }

    static void Save(List<(string key, string label)> list)
        => Preferences.Set(K, string.Join("\n", list.Select(e => $"{e.key}\t{e.label}")));

    public static bool Has(string key) => Load().Any(e => e.key == key);

    public static void Add(string key, string label)
    {
        var list = Load();
        if (list.Any(e => e.key == key)) return;
        list.Add((key, label));
        Save(list);
    }

    public static void Remove(string key)
    {
        var list = Load();
        list.RemoveAll(e => e.key == key);
        Save(list);
    }

    public static List<(string key, string label)> Entries() => Load();
}
