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
