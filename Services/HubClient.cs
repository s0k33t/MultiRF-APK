using System.Net.Http.Json;
using System.Text.Json;
using MultiRfApp.Models;

namespace MultiRfApp.Services;

/// <summary>
/// Cliente HTTP de la API del hub (ver docs/api/PLAN.md del repo del firmware).
/// Un metodo por endpoint. La URL base sale de HubConfig. Se registra como singleton.
/// Los POST de la API toman los parametros por query string (asi los parsea el hub).
/// </summary>
public class HubClient
{
    static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    // Transporte: el handler rutea local (HTTP al :81) o remoto (MQTT cmd/res a hyperion) segun
    // HubConfig.Mode. Los ~40 metodos de abajo no se enteran: siguen hablando HTTP.
    readonly MqttRemote _remote = new();
    readonly HttpClient _http;
    readonly HttpClient _cap;   // capturas/clonado (timeout largo)
    readonly HttpClient _ota;   // subir el .bin por WiFi (timeout muy largo)

    public HubClient()
    {
        _http = new HttpClient(new HubHttpHandler(_remote) { InnerHandler = new HttpClientHandler() }, true) { Timeout = TimeSpan.FromSeconds(8) };
        _cap  = new HttpClient(new HubHttpHandler(_remote) { InnerHandler = new HttpClientHandler() }, true) { Timeout = TimeSpan.FromSeconds(40) };
        _ota  = new HttpClient(new HubHttpHandler(_remote) { InnerHandler = new HttpClientHandler() }, true) { Timeout = TimeSpan.FromSeconds(180) };
    }

    /// <summary>F3: evento push de un sensor por el canal remoto (reenvia el de MqttRemote). Las
    /// paginas se suscriben via HubClient (singleton) sin conocer el transporte.</summary>
    public event Action<SignalDto>? OnRemoteSignal
    {
        add    => _remote.OnSignalEvent += value;
        remove => _remote.OnSignalEvent -= value;
    }

    /// <summary>F3: cambio de estado de una regla (id, activa) por el canal remoto.</summary>
    public event Action<int, bool>? OnRemoteRule
    {
        add    => _remote.OnRuleEvent += value;
        remove => _remote.OnRuleEvent -= value;
    }

    /// <summary>F3: cambio de posicion/orientacion de un cover (uid, pos, tilt) por el canal remoto.</summary>
    public event Action<long, int, int>? OnRemoteCover
    {
        add    => _remote.OnCoverEvent += value;
        remove => _remote.OnCoverEvent -= value;
    }

    static string Base => HubConfig.BaseUrl.TrimEnd('/');

    // ---- Mandos ----
    public async Task<List<RemoteDto>> GetRemotesAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RemoteDto>>($"{Base}/api/remotes", J, ct) ?? new();

    public async Task<string> RenameRemoteAsync(int id, string name, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/remotes/rename?id={id}&name={Uri.EscapeDataString(name)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> DeleteRemoteAsync(int id, CancellationToken ct = default)
    {
        using var resp = await _http.DeleteAsync($"{Base}/api/remotes?id={id}", ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Covers (control) ----
    public async Task<CoversResponse?> GetCoversAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<CoversResponse>($"{Base}/api/covers", J, ct);

    /// <summary>POST /api/covers/cmd?uid=&cmd=[&valor=]. cmd: abrir|cerrar|parar|pulsar|posicion|orientar.</summary>
    public async Task<string> CoverCmdAsync(long uid, string cmd, int? valor = null, CancellationToken ct = default)
    {
        var url = $"{Base}/api/covers/cmd?uid={uid}&cmd={Uri.EscapeDataString(cmd)}";
        if (valor.HasValue) url += $"&valor={valor.Value}";
        using var resp = await _http.PostAsync(url, null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Ajustes por mando (contador rolling + enlace) ----
    /// <summary>POST /api/remotes/rolling?id=&rolling= -> fija el contador rolling del mando.</summary>
    public async Task<string> SetRollingAsync(int id, long rolling, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/remotes/rolling?id={id}&rolling={rolling}", null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new Exception(body.Length > 0 ? body : $"HTTP {(int)resp.StatusCode}");
        return body;
    }

    /// <summary>POST /api/remotes/link?id=[&reps=][&txpower=][&foff=] -> ajustes de enlace por mando.</summary>
    public async Task<string> SetLinkAsync(int id, int? reps = null, int? txpower = null, int? foff = null, CancellationToken ct = default)
    {
        var url = $"{Base}/api/remotes/link?id={id}";
        if (reps.HasValue) url += $"&reps={reps.Value}";
        if (txpower.HasValue) url += $"&txpower={txpower.Value}";
        if (foff.HasValue) url += $"&foff={foff.Value}";
        using var resp = await _http.PostAsync(url, null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new Exception(body.Length > 0 ? body : $"HTTP {(int)resp.StatusCode}");
        return body;
    }

    /// <summary>POST /api/remotes/tx?id=&cmd=[&rep=][&secs=] -> emite una trama de PROGRAMACIÓN
    /// (PROG, combos, learn) de un mando guardado. Directo (no encola); instalador. El uso
    /// diario va por CoverCmdAsync. Timeout largo: los combos con muchas reps tardan.</summary>
    public async Task<string> TxAsync(int id, string cmd, int? rep = null, int? secs = null, CancellationToken ct = default)
    {
        var url = $"{Base}/api/remotes/tx?id={id}&cmd={Uri.EscapeDataString(cmd)}";
        if (rep.HasValue)  url += $"&rep={rep.Value}";
        if (secs.HasValue) url += $"&secs={secs.Value}";
        using var resp = await _cap.PostAsync(url, null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new Exception(body.Length > 0 ? body : $"HTTP {(int)resp.StatusCode}");
        return body;
    }

    /// <summary>POST /api/covers/refrescar?uid= -> pregunta la posicion real por radio (io; bloquea ~6 s).</summary>
    public async Task<CoverRefreshDto?> RefreshCoverAsync(long uid, CancellationToken ct = default)
    {
        using var resp = await _cap.PostAsync($"{Base}/api/covers/refrescar?uid={uid}", null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<CoverRefreshDto>(body, J);
    }

    // ---- io: actuador asociado + descubrimiento (posición) ----
    /// <summary>GET /api/io/act?src=<hex> -> actuador io asociado + última lectura.</summary>
    public async Task<IoActDto?> IoActAsync(string serialHex, CancellationToken ct = default)
        => await _http.GetFromJsonAsync<IoActDto>($"{Base}/api/io/act?src={Uri.EscapeDataString(serialHex)}", J, ct);

    /// <summary>POST /api/io/act/leer?src=&leer=0|1 -> preferencia "leer posición al abrir".</summary>
    public async Task<string> IoActLeerAsync(string serialHex, bool leer, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/io/act/leer?src={Uri.EscapeDataString(serialHex)}&leer={(leer ? 1 : 0)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    /// <summary>POST /api/io/descubrir?src= -> abre programación, descubre y asocia el actuador. Bloquea ~30 s (cliente _cap).</summary>
    public async Task<IoDescubrirDto?> IoDescubrirAsync(string serialHex, CancellationToken ct = default)
    {
        using var resp = await _cap.PostAsync($"{Base}/api/io/descubrir?src={Uri.EscapeDataString(serialHex)}", null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<IoDescubrirDto>(body, J);
    }

    // ---- DD (Eurotronic KIK): motor asociado al mando (posición, calibrar) ----
    /// <summary>GET /api/dd/act?id= -> motor DD asociado + última lectura (sin emitir).</summary>
    public async Task<DdActDto?> DdActAsync(int remoteId, CancellationToken ct = default)
    {
        using var resp = await _http.GetAsync($"{Base}/api/dd/act?id={remoteId}", ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<DdActDto>(body, J);
    }

    /// <summary>POST /api/dd/sincronizar?id= -> último P2 (motor ya en programación). Bloquea hasta ~7 s (cliente _cap).</summary>
    public async Task<DdSyncDto?> DdSincronizarAsync(int remoteId, CancellationToken ct = default)
    {
        using var resp = await _cap.PostAsync($"{Base}/api/dd/sincronizar?id={remoteId}", null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<DdSyncDto>(body, J);
    }

    /// <summary>POST /api/dd/calibrar?id= -> manda la orden de calibrar límites; vuelve enseguida (hasta ~5 s si el motor tarda en confirmar).</summary>
    public async Task<DdCalDto?> DdCalibrarAsync(int remoteId, CancellationToken ct = default)
    {
        using var resp = await _cap.PostAsync($"{Base}/api/dd/calibrar?id={remoteId}", null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<DdCalDto>(body, J);
    }

    /// <summary>GET /api/dd/calibrar?id= -> progreso de la calibración (sin radio, instantáneo).</summary>
    public async Task<DdCalDto?> DdCalEstadoAsync(int remoteId, CancellationToken ct = default)
    {
        using var resp = await _http.GetAsync($"{Base}/api/dd/calibrar?id={remoteId}", ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<DdCalDto>(body, J);
    }

    // ---- Dispositivos (sensores de entrada) ----
    public async Task<List<DeviceDto>> GetDevicesAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<DeviceDto>>($"{Base}/api/devices", J, ct) ?? new();

    public async Task<List<BleDto>> GetBleAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<BleDto>>($"{Base}/api/ble", J, ct) ?? new();

    public async Task<List<RfDto>> GetRfAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RfDto>>($"{Base}/api/rf", J, ct) ?? new();

    /// <summary>POST /api/devices?addr=&name=&source=&dclass= -> guarda un sensor detectado.</summary>
    public async Task<string> AddDeviceAsync(string addr, string name, int source, int dclass, CancellationToken ct = default)
    {
        var url = $"{Base}/api/devices?addr={Uri.EscapeDataString(addr)}&name={Uri.EscapeDataString(name)}" +
                  $"&source={source}&dclass={dclass}";
        using var resp = await _http.PostAsync(url, null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    /// <summary>POST /api/devices/mqtt?topic=&name=&dclass=[&key=] -> sensor externo por MQTT (B).
    /// key = campo JSON a leer del payload; vacio = el payload entero es el valor.</summary>
    public async Task<string> AddMqttSensorAsync(string topic, string name, int dclass, string? key, string? unit = null, CancellationToken ct = default)
    {
        var url = $"{Base}/api/devices/mqtt?topic={Uri.EscapeDataString(topic)}&name={Uri.EscapeDataString(name)}&dclass={dclass}";
        if (!string.IsNullOrEmpty(key))  url += $"&key={Uri.EscapeDataString(key)}";
        if (!string.IsNullOrEmpty(unit)) url += $"&unit={Uri.EscapeDataString(unit)}";   // %/ppm/lx... para mostrar la lectura
        using var resp = await _http.PostAsync(url, null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> RenameDeviceAsync(int id, string name, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/devices/rename?id={id}&name={Uri.EscapeDataString(name)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> DeleteDeviceAsync(int id, CancellationToken ct = default)
    {
        using var resp = await _http.DeleteAsync($"{Base}/api/devices?id={id}", ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Reglas (automatizaciones) ----
    public async Task<List<RuleDto>> GetRulesAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RuleDto>>($"{Base}/api/rules", J, ct) ?? new();

    /// <summary>Crea (sin id en query) o reemplaza (con id=) una regla. query = params indexados.</summary>
    public async Task<string> SaveRuleAsync(string query, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/rules?{query}", null, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new Exception(body.Length > 0 ? body : $"HTTP {(int)resp.StatusCode}");
        return body;
    }

    public async Task<string> DeleteRuleAsync(int id, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Delete, $"{Base}/api/rules?id={id}");
        using var resp = await _http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new Exception(body.Length > 0 ? body : $"HTTP {(int)resp.StatusCode}");
        return body;
    }

    /// <summary>GET /api/hub/ble -> perfil de sensores del hub (true=escanea BLE, false=solo MQTT).</summary>
    public async Task<bool> GetBleEnabledAsync(CancellationToken ct = default)
    {
        try { var r = await _http.GetFromJsonAsync<BleCfgDto>($"{Base}/api/hub/ble", J, ct); return r?.On ?? true; }
        catch { return true; }
    }

    /// <summary>POST /api/hub/ble?on= -> guarda el perfil y REINICIA el hub (la conexion se corta).</summary>
    public async Task SetBleEnabledAsync(bool on, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/hub/ble?on={(on ? 1 : 0)}", null, ct);
    }

    /// <summary>Sensores guardados (vista normalizada) para poblar los desplegables del editor.</summary>
    public async Task<List<SignalDto>> GetSignalsAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<SignalDto>>($"{Base}/api/signals", J, ct) ?? new();

    public async Task<string> SetRuleActiveAsync(int id, bool on, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/rules/active?id={id}&activa={(on ? 1 : 0)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> ReleaseRuleAsync(int id, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/rules/release?id={id}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Grupos ----
    public async Task<List<GroupDto>> GetGroupsAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<GroupDto>>($"{Base}/api/groups", J, ct) ?? new();

    public async Task<string> CreateGroupAsync(string name, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/groups?name={Uri.EscapeDataString(name)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> RenameGroupAsync(int id, string name, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/groups/rename?id={id}&name={Uri.EscapeDataString(name)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> DeleteGroupAsync(int id, CancellationToken ct = default)
    {
        using var resp = await _http.DeleteAsync($"{Base}/api/groups?id={id}", ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> SetGroupMembersAsync(int id, IEnumerable<int> memberIds, CancellationToken ct = default)
    {
        var csv = string.Join(",", memberIds);
        using var resp = await _http.PostAsync($"{Base}/api/groups/members?id={id}&members={csv}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    /// <summary>POST /api/groups/tx?id=&cmd= (up|stop|down). Emite el cmd a todos los miembros.</summary>
    public async Task<string> GroupTxAsync(int id, string cmd, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/groups/tx?id={id}&cmd={Uri.EscapeDataString(cmd)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Variables ----
    public async Task<List<VarDto>> GetVarsAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<VarDto>>($"{Base}/api/vars", J, ct) ?? new();

    public async Task<string> CreateVarAsync(string name, int type = 0, int persist = 0, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync(
            $"{Base}/api/vars?name={Uri.EscapeDataString(name)}&type={type}&persist={persist}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> RenameVarAsync(int id, string name, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/vars/rename?id={id}&name={Uri.EscapeDataString(name)}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> DeleteVarAsync(int id, CancellationToken ct = default)
    {
        using var resp = await _http.DeleteAsync($"{Base}/api/vars?id={id}", ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    /// <summary>POST /api/vars/value?id=&value= (float; bool usa 0/1). Cultura invariante.</summary>
    public async Task<string> SetVarValueAsync(int id, double value, CancellationToken ct = default)
    {
        var v = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        using var resp = await _http.PostAsync($"{Base}/api/vars/value?id={id}&value={v}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Alta de mandos (clonado pasivo + manual) ----
    public async Task<List<RfRemoteDto>> GetRfRemotesAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RfRemoteDto>>($"{Base}/api/rfremotes", J, ct) ?? new();

    public async Task<string> ClearRfRemotesAsync(CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/rfremotes/clear", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    /// <summary>GET /api/new_serial?proto= -> serial hex sugerido (null si falla).</summary>
    public async Task<string?> SuggestSerialAsync(int proto, CancellationToken ct = default)
    {
        var r = await _http.GetFromJsonAsync<NewSerialDto>($"{Base}/api/new_serial?proto={proto}", J, ct);
        return r?.Serial;
    }

    /// <summary>POST /api/remotes. serial en hex. rolling/btn/variant/seed solo si aplican.</summary>
    public async Task<string> AddRemoteAsync(string name, int proto, int kind, string serialHex,
        long? rolling = null, int? btn = null, int? variant = null, string? seedHex = null,
        CancellationToken ct = default)
    {
        var url = $"{Base}/api/remotes?name={Uri.EscapeDataString(name)}&proto={proto}&kind={kind}" +
                  $"&serial={Uri.EscapeDataString(serialHex)}";
        if (rolling.HasValue) url += $"&rolling={rolling.Value}";
        if (btn.HasValue) url += $"&btn={btn.Value}";
        if (variant.HasValue) url += $"&variant={variant.Value}";
        if (!string.IsNullOrEmpty(seedHex)) url += $"&seed={Uri.EscapeDataString(seedHex)}";
        using var resp = await _http.PostAsync(url, null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Clonado on-demand (captura RF; bloquea hasta 't' s). _cap/_ota se crean en el ctor. ----

    public async Task<CloneResult?> CloneAsync(string protoKey, int t, CancellationToken ct = default)
        => await _cap.GetFromJsonAsync<CloneResult>($"{Base}/clone?proto={Uri.EscapeDataString(protoKey)}&t={t}", J, ct);

    public async Task<CloneResult?> BftCloneAsync(int t, CancellationToken ct = default)
        => await _cap.GetFromJsonAsync<CloneResult>($"{Base}/bftclone?t={t}", J, ct);

    public async Task<CloneResult?> DdCloneAsync(int t, CancellationToken ct = default)
        => await _cap.GetFromJsonAsync<CloneResult>($"{Base}/ddclone?t={t}", J, ct);

    public async Task<CloneResult?> IoCloneAsync(int t, CancellationToken ct = default)
        => await _cap.GetFromJsonAsync<CloneResult>($"{Base}/ioclone?t={t}", J, ct);

    public async Task<CloneResult?> IoCounterAsync(int t, CancellationToken ct = default)
        => await _cap.GetFromJsonAsync<CloneResult>($"{Base}/iocounter?t={t}", J, ct);

    /// <summary>OTA: sube el .bin como body crudo. fs=false -> /ota (firmware), fs=true -> /ota_fs (web). El hub reinicia al terminar.</summary>
    public async Task<string> OtaAsync(Stream bin, bool fs, CancellationToken ct = default)
    {
        using var ms = new MemoryStream();
        await bin.CopyToAsync(ms, ct);
        using var content = new ByteArrayContent(ms.ToArray());
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        using var resp = await _ota.PostAsync($"{Base}/{(fs ? "ota_fs" : "ota")}", content, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode) throw new Exception(body.Length > 0 ? body : $"HTTP {(int)resp.StatusCode}");
        return body;
    }

    // ---- Radios (banda RX) ----
    public async Task<List<RadioDto>> GetRadiosAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RadioDto>>($"{Base}/api/radios", J, ct) ?? new();

    /// <summary>POST /api/radios/band?hz=&radio= -> fija la banda RX. radio 0 = 433 (conmuta
    /// 433920000|433420000), radio 1 = 868 io (no-op: escucha continua).</summary>
    public async Task<string> SetRxBandAsync(long hz, int radio = 0, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/radios/band?hz={hz}&radio={radio}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Ajustes del hub (hora, frecuencia, reinicio) ----
    public async Task<TimeDto?> GetTimeAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<TimeDto>($"{Base}/api/hub/time", J, ct);

    public async Task<string> SetTimeAsync(string tz, double lat, double lon, CancellationToken ct = default)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var url = $"{Base}/api/hub/time?lat={lat.ToString(inv)}&lon={lon.ToString(inv)}";
        if (!string.IsNullOrWhiteSpace(tz)) url += $"&tz={Uri.EscapeDataString(tz)}";
        using var resp = await _http.PostAsync(url, null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<FreqcalDto?> GetFreqcalAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<FreqcalDto>($"{Base}/api/hub/freqcal", J, ct);

    public async Task<RssiDto?> GetRssiAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<RssiDto>($"{Base}/api/hub/rssi", J, ct);

    public async Task<string> SetFreqcalAsync(int radio, long hz, CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/hub/freqcal?radio={radio}&hz={hz}", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- MQTT (Home Assistant) ----
    public async Task<MqttCfgDto?> GetMqttAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<MqttCfgDto>($"{Base}/api/hub/mqtt", J, ct);

    /// <summary>POST /api/hub/mqtt. 'clave' null = no se toca (deja la guardada); "" la borra.</summary>
    public async Task<string> SetMqttAsync(bool activo, string host, int puerto, string? usuario, string? clave, CancellationToken ct = default)
    {
        var url = $"{Base}/api/hub/mqtt?activo={(activo ? 1 : 0)}&host={Uri.EscapeDataString(host)}&puerto={puerto}";
        if (usuario != null) url += $"&usuario={Uri.EscapeDataString(usuario)}";
        if (clave   != null) url += $"&clave={Uri.EscapeDataString(clave)}";
        using var resp = await _http.PostAsync(url, null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    public async Task<string> RebootAsync(CancellationToken ct = default)
    {
        using var resp = await _http.PostAsync($"{Base}/api/reboot", null, ct);
        return await resp.Content.ReadAsStringAsync(ct);
    }

    // ---- Diagnostico ----
    public async Task<string> HeapAsync(CancellationToken ct = default)
        => await _http.GetStringAsync($"{Base}/api/hub/heap", ct);
}
