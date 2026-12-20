using System.Text.Json.Serialization;

namespace MultiRfApp.Models;

/// <summary>GET /api/remotes -> lista. Claves JSON en minuscula simple -> match
/// case-insensitive (JsonSerializerDefaults.Web), no hacen falta atributos.</summary>
public record RemoteDto(
    int Id,
    string Name,
    int Proto,
    int Kind,
    string Serial,
    long Rolling,
    int Reps,
    int Txpower,
    int Foff,
    int Btn,
    int Variant,
    string Seed);

/// <summary>GET /api/covers -> {"ok":true,"covers":[...]}.</summary>
public record CoversResponse(bool Ok, List<CoverDto> Covers);

public record CoverDto(
    [property: JsonPropertyName("uid")] long Uid,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("caps")] string Caps,
    [property: JsonPropertyName("pos")] int Pos,
    [property: JsonPropertyName("tilt")] int Tilt,
    [property: JsonPropertyName("pos_dudosa")] bool PosDudosa,
    [property: JsonPropertyName("leido_hace_s")] long LeidoHaceS);

/// <summary>GET /api/devices -> lista. Los campos de lectura (rssi, temp...) solo vienen
/// si el sensor esta en vivo, por eso son nullable.</summary>
public record DeviceDto(
    int Id,
    string Name,
    int Source,
    int Dclass,
    string Addr,
    [property: JsonPropertyName("rssi")] int? Rssi,
    [property: JsonPropertyName("age_ms")] long? AgeMs,
    [property: JsonPropertyName("temp_c100")] int? TempC100,
    [property: JsonPropertyName("humi_c100")] int? HumiC100,
    [property: JsonPropertyName("batt")] int? Batt,
    [property: JsonPropertyName("motion")] int? Motion,
    [property: JsonPropertyName("door")] int? Door);

/// <summary>Nombres de protocolo (enum 0..12 del firmware) para los badges.</summary>
public static class ProtoNames
{
    static readonly string[] N =
        { "RTS", "FloR-S", "Enjoy", "Ditec", "V2", "Came", "AOK", "Cherubini", "BFT", "io", "Gol4", "HCS101", "MIK" };
    public static string Of(int p) => (p >= 0 && p < N.Length) ? N[p] : $"proto{p}";
}

/// <summary>Vista de un mando para la lista (nombre + nombre de protocolo).</summary>
public class RemoteVm
{
    public int Id { get; }
    public string Name { get; }
    public int Kind { get; }
    public int Proto { get; }
    public string ProtoName { get; }
    public RemoteVm(RemoteDto d)
    {
        Id = d.Id;
        Name = string.IsNullOrWhiteSpace(d.Name) ? $"Mando {d.Id}" : d.Name;
        Kind = d.Kind;
        Proto = d.Proto;
        ProtoName = ProtoNames.Of(d.Proto);
    }
}

/// <summary>Vista de un dispositivo/sensor para la lista.</summary>
public class DeviceVm
{
    public string Name { get; }
    public string Source { get; }
    public string Addr { get; }
    public string Readings { get; }

    public DeviceVm(DeviceDto d)
    {
        Name = (string.IsNullOrWhiteSpace(d.Name) || d.Name == "?") ? d.Addr : d.Name;
        Source = d.Source == 1 ? "433" : "BLE";
        Addr = d.Addr;

        var p = new List<string>();
        if (d.TempC100.HasValue) p.Add($"{d.TempC100.Value / 100.0:0.0} °C");
        if (d.HumiC100.HasValue) p.Add($"{d.HumiC100.Value / 100.0:0} %HR");
        if (d.Batt.HasValue) p.Add($"batería {d.Batt}%");
        if (d.Door.HasValue) p.Add(d.Door.Value != 0 ? "puerta abierta" : "puerta cerrada");
        if (d.Motion.HasValue) p.Add(d.Motion.Value != 0 ? "movimiento" : "sin movimiento");
        if (d.Rssi.HasValue) p.Add($"{d.Rssi} dBm");
        if (d.AgeMs.HasValue) p.Add(Age(d.AgeMs.Value));
        Readings = p.Count > 0 ? string.Join(" · ", p) : "sin lectura en vivo";
    }

    static string Age(long ms)
    {
        var s = ms / 1000;
        if (s < 60) return $"hace {s} s";
        if (s < 3600) return $"hace {s / 60} min";
        return $"hace {s / 3600} h";
    }
}
