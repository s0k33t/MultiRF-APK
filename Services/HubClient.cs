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
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };

    static string Base => HubConfig.BaseUrl.TrimEnd('/');

    // ---- Mandos ----
    public async Task<List<RemoteDto>> GetRemotesAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RemoteDto>>($"{Base}/api/remotes", J, ct) ?? new();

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

    // ---- Dispositivos (sensores de entrada) ----
    public async Task<List<DeviceDto>> GetDevicesAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<DeviceDto>>($"{Base}/api/devices", J, ct) ?? new();

    public async Task<List<BleDto>> GetBleAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<BleDto>>($"{Base}/api/ble", J, ct) ?? new();

    public async Task<List<RfDto>> GetRfAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RfDto>>($"{Base}/api/rf", J, ct) ?? new();

    // ---- Reglas (automatizaciones) ----
    public async Task<List<RuleDto>> GetRulesAsync(CancellationToken ct = default)
        => await _http.GetFromJsonAsync<List<RuleDto>>($"{Base}/api/rules", J, ct) ?? new();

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

    // ---- Diagnostico ----
    public async Task<string> HeapAsync(CancellationToken ct = default)
        => await _http.GetStringAsync($"{Base}/api/hub/heap", ct);
}
