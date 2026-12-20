using Microsoft.Maui.Storage;

namespace MultiRfApp.Services;

/// <summary>
/// URL base del hub, persistida en Preferences. Editable desde Ajustes (pendiente).
/// Por defecto apunta al banco en :81 (API headless). Cuando se mueva a :80, cambiar aqui
/// o desde Ajustes. mDNS (multirf.local) se podra anadir mas adelante; de momento IP/host.
/// </summary>
public static class HubConfig
{
    const string Key = "hub_base";
    const string Default = "http://192.168.3.158:81";

    public static string BaseUrl
    {
        get => Preferences.Get(Key, Default);
        set => Preferences.Set(Key, value);
    }
}
