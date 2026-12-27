using System.Collections.Concurrent;
using System.Text.Json;
using MQTTnet;
using MQTTnet.Client;
using Microsoft.Maui.Storage;
using System.Security.Cryptography.X509Certificates;
using MultiRfApp.Models;

namespace MultiRfApp.Services;

/// <summary>
/// Transporte REMOTO: habla con el hub a traves de hyperion por MQTT+TLS, con el contrato de la
/// capa 2: publica en multirf/&lt;hubid&gt;/cmd un {reqid,method,path,query,body} y espera la
/// respuesta en multirf/&lt;hubid&gt;/res/&lt;reqid&gt;. Conexion persistente; cada peticion se
/// correla por reqid con un TaskCompletionSource.
///
/// Lo usa HubHttpHandler cuando el modo es remoto; los metodos de HubClient siguen hablando HTTP.
/// </summary>
public class MqttRemote
{
    readonly SemaphoreSlim _connLock = new(1, 1);
    readonly ConcurrentDictionary<string, TaskCompletionSource<(int code, string body)>> _pend = new();
    IMqttClient? _client;
    string _topicBase = "";

    static readonly TimeSpan ReqTimeout = TimeSpan.FromSeconds(20);
    static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    /// <summary>F3: evento push de un sensor (multirf/&lt;hubid&gt;/evt). El APK lo consume para
    /// refrescar la UI al vuelo sin sondear. Se dispara desde el hilo de MQTTnet.</summary>
    public event Action<SignalDto>? OnSignalEvent;
    /// <summary>F3: cambio de estado de una REGLA (id, activa).</summary>
    public event Action<int, bool>? OnRuleEvent;
    /// <summary>F3: cambio de posicion/orientacion de un COVER (uid, pos, tilt; % cierre, -1 = NA).</summary>
    public event Action<long, int, int>? OnCoverEvent;

    async Task EnsureConnectedAsync(CancellationToken ct)
    {
        if (_client is { IsConnected: true }) return;
        await _connLock.WaitAsync(ct);
        try
        {
            if (_client is { IsConnected: true }) return;

            var host  = HubConfig.RemoteHost;
            var port  = HubConfig.RemotePort;
            var user  = HubConfig.RemoteUser;
            var hubid = HubConfig.RemoteHubId;
            var pass  = await SecureStorage.Default.GetAsync("remote_pass") ?? "";
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(hubid))
                throw new InvalidOperationException("Acceso remoto sin configurar (Ajustes).");

            _topicBase = $"multirf/{hubid}";

            if (_client is null)
            {
                _client = new MqttFactory().CreateMqttClient();
                _client.ApplicationMessageReceivedAsync += OnMessage;
            }

            var opts = new MqttClientOptionsBuilder()
                .WithClientId($"apk-{hubid}-{Guid.NewGuid().ToString("N").Substring(0, 6)}")  // distinto del hub
                .WithTcpServer(host, port)
                .WithCredentials(user, pass)
                .WithCleanSession(true)
                .WithTlsOptions(o =>
                {
                    o.UseTls(true);
                    var caPem = HubConfig.RemoteCaPem;
                    if (!string.IsNullOrWhiteSpace(caPem))
                        o.WithCertificateValidationHandler(ctx => ValidarContraCa(ctx, caPem));
                    // sin CA: validacion por defecto del sistema (raices publicas, p.ej. Let's Encrypt)
                })
                .Build();

            await _client.ConnectAsync(opts, ct);
            await _client.SubscribeAsync(new MqttClientSubscribeOptionsBuilder()
                .WithTopicFilter($"{_topicBase}/res/#")
                .WithTopicFilter($"{_topicBase}/evt").Build(), ct);   // F3: eventos push de sensores
        }
        finally { _connLock.Release(); }
    }

    Task OnMessage(MqttApplicationMessageReceivedEventArgs e)
    {
        try
        {
            var topic   = e.ApplicationMessage.Topic ?? "";
            var payload = e.ApplicationMessage.ConvertPayloadToString() ?? "";

            // F3: evento push. "kind" distingue sensor / regla / cover. Hoy el APK consume sig;
            // rule/cover se publican ya (visibles en el broker), su consumidor va en el siguiente paso.
            if (topic.EndsWith("/evt", StringComparison.Ordinal))
            {
                using var ed = JsonDocument.Parse(payload);
                var root = ed.RootElement;
                var kind = root.TryGetProperty("kind", out var k) ? k.GetString() : "sig";
                if (kind is null or "sig")
                {
                    var sig = JsonSerializer.Deserialize<SignalDto>(payload, J);
                    if (sig is not null) OnSignalEvent?.Invoke(sig);
                }
                else if (kind == "rule")
                {
                    int id = root.TryGetProperty("id", out var ri) ? ri.GetInt32() : -1;
                    bool act = root.TryGetProperty("activa", out var ra) && ra.GetBoolean();
                    if (id >= 0) OnRuleEvent?.Invoke(id, act);
                }
                else if (kind == "cover")
                {
                    long uid = root.TryGetProperty("uid", out var cu) ? cu.GetInt64() : 0;
                    int pos  = root.TryGetProperty("pos", out var cp) ? cp.GetInt32() : -1;
                    int tilt = root.TryGetProperty("tilt", out var ct) ? ct.GetInt32() : -1;
                    if (uid != 0) OnCoverEvent?.Invoke(uid, pos, tilt);
                }
                return Task.CompletedTask;
            }

            // res/<reqid>: respuesta a un comando -> desbloquea su RequestAsync.
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            var reqid = root.TryGetProperty("reqid", out var r) ? r.GetString() ?? "" : "";
            var code  = root.TryGetProperty("code", out var c) ? c.GetInt32() : 500;
            // body llega como JSON crudo (objeto/array) o como string; GetRawText lo devuelve tal cual.
            var body  = root.TryGetProperty("body", out var b) ? b.GetRawText() : "";
            if (body == "null") body = "";
            if (reqid.Length > 0 && _pend.TryRemove(reqid, out var tcs))
                tcs.TrySetResult((code, body));
        }
        catch { /* mensaje que no parsea: se ignora */ }
        return Task.CompletedTask;
    }

    // Pinning: el cert del servidor debe encadenar a la CA configurada. Sin CA no se instala este
    // handler y rige la validacion por defecto del sistema (raices publicas). Aqui comprobamos la
    // cadena contra NUESTRA CA (no el hostname: el broker de pruebas se alcanza por IP).
    static bool ValidarContraCa(MqttClientCertificateValidationEventArgs ctx, string caPem)
    {
        try
        {
            if (ctx.Certificate is null) return false;
            using var ca   = X509Certificate2.CreateFromPem(caPem);
            using var leaf = new X509Certificate2(ctx.Certificate);
            var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.CustomTrustStore.Add(ca);
            if (ctx.Chain is not null)
                foreach (var el in ctx.Chain.ChainElements)
                    chain.ChainPolicy.ExtraStore.Add(el.Certificate);
            return chain.Build(leaf);
        }
        catch { return false; }
    }

    /// <summary>Envia un comando y espera la respuesta. Lanza en timeout o si no hay config.</summary>
    public async Task<(int code, string body)> RequestAsync(
        string method, string path, string query, string body, CancellationToken ct)
    {
        await EnsureConnectedAsync(ct);

        var reqid = Guid.NewGuid().ToString("N").Substring(0, 8);
        var tcs = new TaskCompletionSource<(int, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pend[reqid] = tcs;

        var cmd = JsonSerializer.Serialize(new { reqid, method, path, query, body });
        try
        {
            await _client!.PublishAsync(new MqttApplicationMessageBuilder()
                .WithTopic($"{_topicBase}/cmd").WithPayload(cmd).Build(), ct);

            using var to = CancellationTokenSource.CreateLinkedTokenSource(ct);
            to.CancelAfter(ReqTimeout);
            await using (to.Token.Register(() =>
                tcs.TrySetException(new TimeoutException("el hub no respondio (remoto)"))))
            {
                return await tcs.Task;
            }
        }
        finally { _pend.TryRemove(reqid, out _); }
    }
}
