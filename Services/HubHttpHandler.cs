using System.Net;
using System.Text;

namespace MultiRfApp.Services;

/// <summary>
/// Costura de transporte del HubClient. Segun HubConfig.Mode:
///   - "local":  reenvia por HTTP al :81 (InnerHandler = socket real).
///   - "remote": traduce (metodo + path + query) a un comando MQTT via MqttRemote y arma un
///               HttpResponseMessage con el code/body de la respuesta.
///   - "auto":   intenta local y, si la conexion falla, cae a remoto.
/// Asi los ~40 metodos de HubClient siguen hablando HTTP sin enterarse. Solo las rutas /api/
/// van por remoto (misma allowlist que el hub); el resto (/clone, /ota...) es local.
/// </summary>
public class HubHttpHandler : DelegatingHandler
{
    readonly MqttRemote _remote;
    public HubHttpHandler(MqttRemote remote) { _remote = remote; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        var mode = HubConfig.Mode;

        if (mode == "remote")
            return await Remote(req, ct);

        if (mode == "auto")
        {
            try { return await base.SendAsync(req, ct); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
            {
                return await Remote(req, ct);   // local no responde -> remoto
            }
        }

        return await base.SendAsync(req, ct);   // local
    }

    async Task<HttpResponseMessage> Remote(HttpRequestMessage req, CancellationToken ct)
    {
        var path   = req.RequestUri?.AbsolutePath ?? "";
        var query  = (req.RequestUri?.Query ?? "").TrimStart('?');
        var method = req.Method.Method;   // GET / POST / DELETE
        string body = req.Content != null ? await req.Content.ReadAsStringAsync(ct) : "";

        // Solo la API /api/ viaja por MQTT (igual que la allowlist del hub). El resto (/clone,
        // /ota, capturas) es de instalacion local y no tiene sentido remoto.
        if (!path.StartsWith("/api/", StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("{\"err\":\"ruta solo disponible en local\"}",
                                            Encoding.UTF8, "application/json")
            };

        var (code, resBody) = await _remote.RequestAsync(method, path, query, body, ct);
        var resp = new HttpResponseMessage((HttpStatusCode)code)
        {
            Content = new StringContent(resBody ?? "", Encoding.UTF8, "application/json")
        };
        return resp;
    }
}
