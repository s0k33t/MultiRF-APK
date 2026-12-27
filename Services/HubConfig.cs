using Microsoft.Maui.Storage;

namespace MultiRfApp.Services;

/// <summary>
/// Configuracion del hub, persistida en Preferences.
///  - BaseUrl: la API local del :81 (en casa, directo por HTTP).
///  - Mode + Remote*: el acceso REMOTO por MQTT contra hyperion (fuera de casa). El transporte
///    (HubHttpHandler) decide local vs remoto segun Mode; los metodos de HubClient no se enteran.
/// La clave del broker remoto NO va aqui: vive en SecureStorage ("remote_pass").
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

    /// <summary>"local" (solo HTTP), "remote" (solo MQTT), "auto" (intenta local y cae a remoto).</summary>
    public static string Mode
    {
        get => Preferences.Get("hub_mode", "local");
        set => Preferences.Set("hub_mode", value);
    }

    public static string RemoteHost
    {
        get => Preferences.Get("rem_host", "");
        set => Preferences.Set("rem_host", value);
    }

    public static int RemotePort
    {
        get => Preferences.Get("rem_port", 8883);
        set => Preferences.Set("rem_port", value);
    }

    public static string RemoteUser
    {
        get => Preferences.Get("rem_user", "");
        set => Preferences.Set("rem_user", value);
    }

    /// <summary>Identidad del hub = raiz de topics (multirf/&lt;hubid&gt;). La da el propio hub (hubid_txt).</summary>
    public static string RemoteHubId
    {
        get => Preferences.Get("rem_hubid", "");
        set => Preferences.Set("rem_hubid", value);
    }

    /// <summary>CA del servidor remoto (PEM) para verificar el broker (pinning). Vacío = validación
    /// por defecto del sistema (raíces públicas, p.ej. Let's Encrypt). No es secreto: la CA es pública.</summary>
    public static string RemoteCaPem
    {
        get => Preferences.Get("rem_ca", "");
        set => Preferences.Set("rem_ca", value);
    }
}
