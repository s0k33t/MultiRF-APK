using System.Globalization;
using System.Text.Json.Serialization;
using System.ComponentModel;
using System.Linq;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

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

/// <summary>POST /api/covers/refrescar -> posicion real leida por radio (io).</summary>
public record CoverRefreshDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("msg")] string Msg,
    [property: JsonPropertyName("pos")] int Pos,
    [property: JsonPropertyName("tilt")] int Tilt,
    [property: JsonPropertyName("pos_dudosa")] bool PosDudosa,
    [property: JsonPropertyName("leido_hace_s")] long LeidoHaceS);

/// <summary>GET /api/io/act?src= -> actuador io asociado a un mando + última lectura.</summary>
public record IoActDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("mando")] string? Mando,
    [property: JsonPropertyName("tiene")] bool Tiene,
    [property: JsonPropertyName("leer")] bool Leer,
    [property: JsonPropertyName("dst")] string? Dst,
    [property: JsonPropertyName("leido")] bool Leido,
    [property: JsonPropertyName("posicion")] int Posicion,
    [property: JsonPropertyName("orientacion")] int Orientacion,
    [property: JsonPropertyName("hace_s")] long HaceS);

/// <summary>POST /api/io/descubrir?src= -> resultado de descubrir+asociar el actuador io.</summary>
public record IoDescubrirDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("encontrados")] int Encontrados,
    [property: JsonPropertyName("actuadores")] List<string>? Actuadores,
    [property: JsonPropertyName("guardado_dst")] string? GuardadoDst,
    [property: JsonPropertyName("aviso")] string? Aviso,
    [property: JsonPropertyName("err")] string? Err);

/// <summary>GET /api/dd/act?id= -> motor DD (Eurotronic KIK) asociado al mando + última lectura.</summary>
public record DdActDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("tiene")] bool Tiene,
    [property: JsonPropertyName("motor")] string? Motor,
    [property: JsonPropertyName("leido")] bool Leido,
    [property: JsonPropertyName("posicion")] int Posicion,
    [property: JsonPropertyName("flags")] string? Flags,
    [property: JsonPropertyName("calibrado")] bool Calibrado,
    [property: JsonPropertyName("hace_s")] long HaceS,
    [property: JsonPropertyName("err")] string? Err);

/// <summary>POST/GET /api/dd/calibrar?id= -> arranque y progreso de la calibración de límites.
/// fase: midiendo | guardando | calibrado | error | ninguna.</summary>
public record DdCalDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("activo")] bool Activo,
    [property: JsonPropertyName("fase")] string? Fase,
    [property: JsonPropertyName("flags")] string? Flags,
    [property: JsonPropertyName("avisos")] int Avisos,
    [property: JsonPropertyName("t_s")] int TS,
    [property: JsonPropertyName("recorrido_ds")] int RecorridoDs,
    [property: JsonPropertyName("err")] string? Err);

/// <summary>POST /api/dd/sincronizar?id= -> último P2 al motor en programación: guarda su ID.</summary>
public record DdSyncDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("motor")] string? Motor,
    [property: JsonPropertyName("leido")] bool Leido,
    [property: JsonPropertyName("posicion")] int Posicion,
    [property: JsonPropertyName("calibrado")] bool Calibrado,
    [property: JsonPropertyName("err")] string? Err);

/// <summary>GET /api/devices -> sensores GUARDADOS (con lectura en vivo adjunta si la hay).</summary>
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

/// <summary>GET /api/ble -> sensores BLE/BTHome en vivo.</summary>
public record BleDto(
    [property: JsonPropertyName("mac")] string Mac,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("rssi")] int? Rssi,
    [property: JsonPropertyName("age_ms")] long? AgeMs,
    [property: JsonPropertyName("temp_c100")] int? TempC100,
    [property: JsonPropertyName("humi_c100")] int? HumiC100,
    [property: JsonPropertyName("batt")] int? Batt,
    [property: JsonPropertyName("motion")] int? Motion,
    [property: JsonPropertyName("door")] int? Door);

/// <summary>GET /api/rf -> sensores 433 en vivo.</summary>
public record RfDto(
    [property: JsonPropertyName("addr")] string Addr,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("channel")] int Channel,
    [property: JsonPropertyName("rssi")] int? Rssi,
    [property: JsonPropertyName("age_ms")] long? AgeMs,
    [property: JsonPropertyName("temp_c100")] int? TempC100,
    [property: JsonPropertyName("humi_c100")] int? HumiC100,
    [property: JsonPropertyName("batt")] int? Batt);

/// <summary>GET /api/rfremotes -> mandos oidos de forma PASIVA (para clonar). Trae todo lo
/// necesario para el alta: proto, serial(hex), rolling, button, variant, seed(hex), ready.</summary>
public record RfRemoteDto(
    int Proto,
    int Kind,
    string Serial,
    [property: JsonPropertyName("serial_dec")] long SerialDec,
    int Button,
    long Rolling,
    int Variant,
    string Seed,
    int Ready,
    [property: JsonPropertyName("rssi")] int? Rssi,
    [property: JsonPropertyName("age_ms")] long? AgeMs);

/// <summary>GET /api/new_serial?proto= -> {"serial":"&lt;hex>"}.</summary>
public record NewSerialDto(string Serial);

/// <summary>GET /api/hub/time -> reloj + ubicación + orto/ocaso del hub.</summary>
public record TimeDto(bool Valid, long Epoch, string? Iso, string? Tz, double Lat, double Lon, string? Orto, string? Ocaso);

/// <summary>GET /api/hub/freqcal -> offset (Hz) del cristal por radio (0=433, 1=868).</summary>
public record FreqcalDto(List<FreqRadioDto> Radios);
public record FreqRadioDto(int Radio, long Hz);

/// <summary>GET /api/hub/rssi -> RSSI actual por radio (diagnóstico RX).</summary>
public record RssiDto(List<RssiRadioDto> Radios);
public record RssiRadioDto(int Id, string Label, long Hz, int Rssi, bool Rx);

/// <summary>GET /api/hub/mqtt -> config + estado del cliente MQTT del hub.</summary>
public record MqttCfgDto(
    bool Ok, bool Activo, string? Host, int Puerto, string? Usuario,
    [property: JsonPropertyName("clave_guardada")]   bool    ClaveGuardada,
    string? Prefijo,
    [property: JsonPropertyName("prefijo_efectivo")] string? PrefijoEfectivo,
    [property: JsonPropertyName("hub_id")]           string? HubId,
    string? Estado, string? Error,
    [property: JsonPropertyName("sin_conexion_s")]   long    SinConexionS);

/// <summary>GET /api/radios -> radios y sus bandas. radio 0 = 433 (conmutable), 1 = 868 (io, RX continua).</summary>
public record RadioDto(int Id, string Label, long Sel, List<RadioBandDto> Bands);
public record RadioBandDto(long Hz, string Label, string? Note);

/// <summary>Respuesta de /clone, /ioclone, /iocounter (captura on-demand).</summary>
public record CloneResult(
    bool Ok, string? Err, int Proto, string? Serial, long Rolling, int Kind,
    int Button, int Variant, string? Seed, int Seq, string? Key);

/// <summary>Marca clonable (= CLONE_BRANDS de la web). Proto = enum del firmware; Key = ?proto=.</summary>
public record CloneBrand(int Proto, string Key, string Label, string Note);

public static class CloneBrands
{
    public static readonly CloneBrand[] All =
    {
        new(3,  "ditec",     "Ditec ZEN..C / Tecnics",     "Código fijo"),
        new(10, "gol4",      "Ditec ZEN (ZEN1/ZEN2/ZEN4)", "Rolling"),
        new(11, "hcs101",    "Eurotronic (Otello)",        "Rolling"),
        new(12, "mik",       "Eurotronic (MIK)",           "Código fijo"),
        new(0,  "rts",       "Somfy RTS",                  "Rolling · 433.42"),
        new(1,  "flors",     "Nice FloR-S",                "Rolling"),
        new(2,  "enjoy",     "Enjoy / Wistar",             "Rolling"),
        new(4,  "v2",        "V2 / Phoenix (Able)",        "Rolling · 1 botón"),
        new(5,  "came",      "Came",                       "Código fijo"),
        new(6,  "aok",       "AOK",                        "Código fijo"),
        new(7,  "cherubini", "Cherubini",                  "Rolling"),
        new(8,  "bft",       "BFT Mitto",                  "PROG + botón · 2 pasos"),
        new(9,  "io",        "Somfy io (868)",             "PROG 868 · 2 pasos"),
        new(14, "dd",        "Eurotronic KIK (Dooya / DD)","Rolling · FSK"),
    };
}

/// <summary>GET /api/rules -> lista. Escalares para la tarjeta + trig/cond/then/else
/// (internos de la regla) que necesita el editor al reabrir una regla.</summary>
public record RuleDto(
    int Id,
    string Name,
    int Activa,
    int Prio,
    int Seg,
    int Drop,
    int Days,
    int Jit,
    int Sec,
    int Latched,
    List<RuleTrigDto>? Trig = null,
    List<List<RuleCondDto>>? Cond = null,
    List<RuleActDto>? Then = null,
    List<RuleActDto>? Else = null);

/// <summary>Disparador: s=fuente, o=operador, r=ref, a=aux (boton/astro), thr, hyst.</summary>
public record RuleTrigDto(int S, int O, int R, int A, double Thr, double Hyst);
/// <summary>Termino de condicion: s/o/r, n=negado, thr, thr2 (ventana).</summary>
public record RuleCondDto(int S, int O, int R, int N, double Thr, double Thr2);
/// <summary>Accion: t=destino (mando/grupo/var), r=ref, c=cmd, v=valor (var).</summary>
public record RuleActDto(int T, int R, int C, double V);

/// <summary>GET /api/signals -> sensores guardados (para los desplegables del editor).</summary>
public record SignalDto(
    [property: JsonPropertyName("dev_id")] int DevId,
    [property: JsonPropertyName("metric")] int Metric,
    string Name,
    int Tipo,
    bool Valida,
    double Valor,
    string? Unidad)
{
    /// <summary>Etiqueta para el editor: el dato concreto del sensor (0=clase, 1=humedad, 2=batería).</summary>
    public string Label => Metric switch
    {
        1 => $"{Name} · humedad",
        2 => $"{Name} · batería",
        _ => Name,
    };
    /// <summary>Clave compuesta que guarda la regla en su 'ref': dev_id (byte bajo) + métrica (byte alto).</summary>
    public int RefKey => (DevId & 0xFF) | (Metric << 8);
}

/// <summary>GET /api/hub/ble -> perfil de sensores del hub (true = escanea BLE, false = solo MQTT).</summary>
public record BleCfgDto([property: JsonPropertyName("on")] bool On);

/// <summary>GET /api/groups -> lista. members = ids de mando (1..255).</summary>
public record GroupDto(int Id, string Name, int Count, List<int> Members);

/// <summary>GET /api/vars -> lista. type: 0=bool, 1=num (VAR_TYPE_* del firmware).</summary>
public record VarDto(int Id, string Name, int Type, int Persist, double Value);

/// <summary>Nombres de protocolo (enum 0..12 del firmware) para badges y selector.</summary>
public static class ProtoNames
{
    // Etiquetas de CARA AL CLIENTE (no el nombre interno del chip/proto). Índice == proto 0..12.
    // El cliente no sabe que su mando lleva un HCS101/MIK/Gol4 dentro; ve la marca/modelo.
    static readonly string[] N =
        { "Somfy RTS", "Nice FloR-S", "Enjoy", "Ditec ZEN·C", "V2 Phoenix", "Came", "AOK", "Cherubini", "BFT", "Somfy io", "Ditec ZEN", "Otello", "MIK", "Dooya DC", "Eurotronic KIK" };
    public static string Of(int p) => (p >= 0 && p < N.Length) ? N[p] : $"proto{p}";
    /// <summary>Etiqueta de cara al cliente: KeeLoq (proto 15) -> marca por variante; el resto -> nombre de proto.</summary>
    public static string Label(int proto, int variant) =>
        proto == KEELOQ ? BrandCatalog.KeeloqName(variant) : Of(proto);
    /// <summary>Como Label pero para DETECTADOS por RX: marcas de MK compartida salen como "Allmatic +2".</summary>
    public static string LabelDetected(int proto, int variant) =>
        proto == KEELOQ ? BrandCatalog.KeeloqDetectedName(variant) : Of(proto);
    public static IReadOnlyList<string> All => N;

    // Protos con tratamiento especial en el alta (indices del enum).
    public const int DITEC = 3, V2 = 4, CAME = 5, AOK = 6, BFT = 8, DD = 14, KEELOQ = 15;
}

/// <summary>Color de badge por protocolo. Estilo "soft": texto de color saturado sobre
/// fondo tenue, generado desde el tono base y adaptado al tema claro/oscuro.</summary>
public static class ProtoPalette
{
    // Tono base (saturado) por protocolo 0..12; de aqui se derivan texto y fondo del badge.
    static readonly string[] Hex =
    {
        "#3B82F6", // 0 RTS
        "#16A34A", // 1 FloR-S
        "#D97706", // 2 Enjoy
        "#0891B2", // 3 Ditec
        "#7C3AED", // 4 V2
        "#2563EB", // 5 Came
        "#9333EA", // 6 AOK
        "#E11D48", // 7 Cherubini
        "#6D28D9", // 8 BFT
        "#0D9488", // 9 io
        "#CA8A04", // 10 Gol4
        "#DB2777", // 11 HCS101
        "#475569", // 12 MIK
        "#0E7490", // 13 DC
        "#9F1239", // 14 DD (Eurotronic KIK)
    };

    /// <summary>Tono base solido de un protocolo; KeeLoq (15) tiene color propio.</summary>
    public static Color Base(int p) => Color.FromArgb(
        p == ProtoNames.KEELOQ ? "#EA580C"
        : (p >= 0 && p < Hex.Length ? Hex[p] : "#475569"));

    // --- mezcla y deteccion de tema (lee los recursos activos, como RuleEditPage) ---
    static Color Mix(Color a, Color b, double t) => new Color(
        (float)(a.Red   + (b.Red   - a.Red)   * t),
        (float)(a.Green + (b.Green - a.Green) * t),
        (float)(a.Blue  + (b.Blue  - a.Blue)  * t));

    static Color Resource(string key, Color fallback) =>
        Application.Current?.Resources.TryGetValue(key, out var v) == true && v is Color c ? c : fallback;

    static bool Dark()
    {
        var bg = Resource("AppPageBg", Color.FromArgb("#F1EEEC"));
        return (bg.Red * 0.299 + bg.Green * 0.587 + bg.Blue * 0.114) < 0.5;
    }

    /// <summary>Expuesto para que otros (p.ej. iconos de tarjeta) elijan variante clara/oscura.</summary>
    public static bool IsDark() => Dark();

    /// <summary>Color del TEXTO del badge a partir de un tono base.</summary>
    public static Color SoftText(Color baseC) =>
        Dark() ? Mix(baseC, Colors.White, 0.55) : Mix(baseC, Colors.Black, 0.22);

    /// <summary>Fondo tenue del badge a partir de un tono base.</summary>
    public static Color SoftBg(Color baseC) =>
        Dark() ? Mix(baseC, Resource("AppCardBg", Color.FromArgb("#30323F")), 0.82)
               : Mix(baseC, Colors.White, 0.85);

    public static Color TextOf(int p) => SoftText(Base(p));
    public static Color BgOf(int p)   => SoftBg(Base(p));

    /// <summary>Compat: color solido antiguo (ya no se usa como fondo del badge).</summary>
    public static Color Of(int p) => Base(p);
}

/// <summary>Iconos elegibles por mando (tarjeta) + override local por id (Preferences).
/// "auto" = segun el tipo de control (kind). Ampliar Options con estancias (Comedor, Bano...)
/// a medida que se anadan los SVG ic_* correspondientes.</summary>
public static class RemoteIcons
{
    // (clave de icono SVG base, etiqueta visible). El primero ("auto") es el valor por defecto.
    public static readonly (string Key, string Label)[] Options =
    {
        ("auto",                     "Automático (por tipo)"),
        // Tipo de control
        ("ic_persiana",              "Persiana"),
        ("ic_garaje",                "Garaje"),
        // Estancias interiores
        ("ic_salon",                 "Salón"),
        ("ic_comedor",               "Comedor"),
        ("ic_cocina",                "Cocina"),
        ("ic_bano",                  "Baño"),
        ("ic_aseo",                  "Aseo"),
        ("ic_ducha",                 "Ducha"),
        ("ic_habitacion_individual", "Habitación individual"),
        ("ic_habitacion_doble",      "Habitación doble"),
        ("ic_habitacion_literas",    "Habitación literas"),
        ("ic_habitacion_bebe",       "Habitación bebé"),
        ("ic_despacho",              "Despacho"),
        ("ic_vestidor",              "Vestidor"),
        ("ic_entrada",               "Entrada"),
        ("ic_pasillo",               "Pasillo"),
        ("ic_escalera",              "Escalera"),
        ("ic_casa",                  "Casa"),
        // Servicio / almacén
        ("ic_lavadero",              "Lavadero"),
        ("ic_trastero",              "Trastero"),
        ("ic_sotano",                "Sótano"),
        ("ic_buhardilla",            "Buhardilla"),
        ("ic_taller",                "Taller"),
        ("ic_gimnasio",              "Gimnasio"),
        ("ic_sala_juegos",           "Sala de juegos"),
        // Exteriores
        ("ic_jardin",                "Jardín"),
        ("ic_terraza",               "Terraza"),
        ("ic_balcon",                "Balcón"),
        ("ic_patio",                 "Patio"),
        ("ic_porche",                "Porche"),
        ("ic_piscina",               "Piscina"),
    };

    static string PrefKey(int remoteId) => $"remote_icon_{remoteId}";
    public static string GetOverride(int remoteId) => Preferences.Get(PrefKey(remoteId), "auto");
    public static void SetOverride(int remoteId, string? key) => Preferences.Set(PrefKey(remoteId), string.IsNullOrEmpty(key) ? "auto" : key);

    /// <summary>Base del icono de un mando: override si lo hay, si no por kind (1 boton -> garaje).</summary>
    public static string BaseFor(int remoteId, int kind)
    {
        var ov = GetOverride(remoteId);
        if (ov != "auto" && !string.IsNullOrEmpty(ov)) return ov;
        return kind == 1 ? "ic_garaje" : "ic_persiana";
    }

    /// <summary>PNG a mostrar en el selector para una clave (resuelve "auto" al icono por kind)
    /// y aplica la variante clara/oscura del tema activo.</summary>
    public static string DisplayPng(string key, int kind)
    {
        var baseName = (key == "auto") ? (kind == 1 ? "ic_garaje" : "ic_persiana") : key;
        return ProtoPalette.IsDark() ? baseName + "_dark.png" : baseName + ".png";
    }
}

/// <summary>Tipos de mando (kind). El indice en All coincide con el valor kind (0..4).</summary>
public static class Kinds
{
    public static readonly (int K, string Label)[] All =
    {
        (0, "Genérico (▲ ■ ▼)"),
        (1, "Un botón"),
        (2, "Posición"),
        (3, "Orientación"),
        (4, "Posición + Orientación"),
    };
    public static string Label(int k) => (k >= 0 && k < All.Length) ? All[k].Label : $"kind{k}";
    public static IReadOnlyList<string> Labels => All.Select(x => x.Label).ToList();
}

/// <summary>Kinds válidos por protocolo (= tabla TYPES de la web). No todo kind vale para
/// todo proto: posición/orientación (2/3/4) solo io, y posición (2) también DD (motor
/// bidireccional, tras Sincronizar); Ditec/Gol4/V2/BFT solo 1 botón; los OOK de movimiento,
/// genérico (+1 botón donde aplica). Usado por el alta manual.</summary>
public static class RemoteTypes
{
    public static (int K, string Name)[] KindsFor(int proto) => proto switch
    {
        0  => new (int, string)[] { (0, "3 botones (genérico)"), (1, "1 botón") },                 // RTS
        1  => new (int, string)[] { (0, "3 botones (genérico)") },                                 // FloR-S
        2  => new (int, string)[] { (0, "3 botones (genérico)") },                                 // Enjoy
        3  => new (int, string)[] { (1, "1 botón (pulso · una puerta)") },                          // Ditec
        4  => new (int, string)[] { (1, "1 botón") },                                              // V2
        5  => new (int, string)[] { (0, "3 botones (genérico)") },                                 // Came
        6  => new (int, string)[] { (0, "3 botones (genérico)") },                                 // AOK
        7  => new (int, string)[] { (0, "3 botones (genérico)") },                                 // Cherubini
        8  => new (int, string)[] { (1, "1 botón") },                                              // BFT
        9  => new (int, string)[] { (0, "3 botones (SMOOVE)"), (1, "1 botón (Keygo / garaje)"),
                                    (2, "Posición (slider)"), (3, "Posición + orientación (orientable)"),
                                    (4, "Posición + orientación (apilable)") },                     // io
        10 => new (int, string)[] { (1, "1 botón (pulso · una puerta)") },                          // Gol4
        11 => new (int, string)[] { (0, "3 botones (subir/parar/bajar)"), (1, "1 botón") },         // HCS101
        12 => new (int, string)[] { (0, "3 botones (subir/parar/bajar)") },                         // MIK
        14 => new (int, string)[] { (0, "3 botones (subir/parar/bajar)"), (2, "Posición (slider)") }, // DD (Eurotronic KIK): posición tras Sincronizar
        15 => new (int, string)[] { (0, "3 botones (subir/parar/bajar)"), (1, "1 botón (pulso · garaje)") }, // KeeLoq generico
        _  => new (int, string)[] { (0, "Genérico") },
    };
}

/// <summary>Catálogo MARCA → MODELO → PROTO, de cara al cliente. Es NUESTRA lista (no la de
/// Devmel): el cliente busca su marca/modelo y nosotros resolvemos el proto interno. Crece
/// añadiendo filas. Solo marcas/modelos SOPORTADOS y validados; se añaden más al validarlos.
/// Verificado contra Devmel (golden vectors) + hardware, dic 2026.</summary>
public record BrandModel(string Marca, string Modelo, int Proto, int Variant = -1)
{
    public string Display => string.IsNullOrEmpty(Modelo) ? Marca : $"{Marca} · {Modelo}";
}

public static class BrandCatalog
{
    // Ordenado por marca para que el cliente lo escanee fácil. El proto va en cada fila.
    public static readonly BrandModel[] Items =
    {
        new("AOK",        "",                                    6),
        new("BFT",        "Mitto",                               8),
        new("Came",       "TOP·EE/EV, TWIN, Vivaldi, Wagner",    5),   // B24 (24 bits). B12 clásico: pendiente
        new("Cherubini",  "",                                    7),
        new("Ditec",      "ZEN..C / Tecnics (código fijo)",      3),
        new("Ditec",      "ZEN (rolling · ZEN1/2/4)",            10),
        new("Enjoy Motors","",                                   2),
        new("Eurotronic", "Otello / EOS",                        11),
        new("Eurotronic", "MIK",                                 12),
        new("Eurotronic", "KIK (Dooya / DD bidireccional)",      14),
        new("Nice",       "FloR-S (Era, Plano, ON…)",            1),
        new("Somfy",      "RTS",                                 0),
        new("Somfy",      "io (868)",                            9),
        new("V2",         "Phoenix / Handy (Able)",              4),
        // --- KeeLoq generico (proto 15). El 4o campo = indice de marca (rsv2): DEBE coincidir
        //     con la tabla KL[] de tx_keeloq.cpp en el firmware. MK/learning de AirSend. ---
        new("Allmatic",    "CLARUS",                             15, 18),
        new("Apil",        "TECH3",                              15, 19),
        new("Beninca",     "/ Allmatic",                         15, 20),
        new("Celinsa",     "/ Hauss",                            15, 2),
        new("Chamberlain", "54332E / Homentry",                  15, 0),
        new("Chamberlain", "TCTX",                               15, 1),
        new("Dea",         "",                                   15, 3),
        new("Dickert",     "S10-433",                            15, 4),
        new("EcoStar",     "/ Hormann / Tubauto",                15, 21),
        new("Evology",     "Evogo",                              15, 5),
        new("Faac",        "XT 433 RC",                          15, 22),
        new("Fadini",      "Jubi / Siti",                        15, 6),
        new("France combi","eh201",                             15, 25),
        new("Genius",      "/ Adyx",                             15, 23),
        new("Gibidi",      "AU16xx / AU3000",                    15, 7),
        new("Jolly Motor", "Jolly Sat",                          15, 8),
        new("Mhouse",      "/ Moovo / Nice",                     15, 9),
        new("Motorline",   "FALK / MX",                          15, 24),
        new("Nice",        "SM2 / SM4",                          15, 13),
        new("Normstahl",   "EA433 / T433",                       15, 10),
        new("Rademacher",  "/ Skymaster / Isea",                 15, 12),
        new("Scs Sentinel","DTR",                               15, 14),
        new("Seateam",     "Head 433",                           15, 11),
        new("Teleco",      "/ Selve / Tousek / Eveno",           15, 15),
        new("Novoferm",    "/ Tormatic / Schartec",              15, 16),
        new("Wayne Dalton","E2F PUSH",                           15, 17),
    };

    /// <summary>Nombre de marca de una fila KeeLoq por su indice (rsv2), para el badge.</summary>
    public static string KeeloqName(int variant)
    {
        foreach (var it in Items) if (it.Proto == 15 && it.Variant == variant) return it.Marca;
        return "KeeLoq";
    }

    // Grupos de marcas KeeLoq que comparten MK+learning -> emiten identico -> INDISTINGUIBLES por RF.
    // DEBE reflejar las MK iguales de KL_BRANDS (firmware keeloq_brands.c). Hoy solo el grupo XOR.
    static readonly int[][] KeeloqMkGroups = { new[] { 18, 19, 20 } };  // Allmatic / Apil / Beninca

    /// <summary>Indices que comparten MK con 'variant' (incluido el propio); solo el propio si no comparte.</summary>
    public static IReadOnlyList<int> KeeloqGroup(int variant)
    {
        foreach (var g in KeeloqMkGroups) if (System.Array.IndexOf(g, variant) >= 0) return g;
        return new[] { variant };
    }

    /// <summary>Nombre para DETECTADOS: si comparte MK, "Allmatic +2"; si es unica, la marca.</summary>
    public static string KeeloqDetectedName(int variant)
    {
        var g = KeeloqGroup(variant);
        return g.Count > 1 ? $"{KeeloqName(variant)} +{g.Count - 1}" : KeeloqName(variant);
    }

    /// <summary>Marcas del grupo de MK compartida (nombre + variante) para el selector al guardar.</summary>
    public static List<(string Name, int Variant)> KeeloqGroupBrands(int variant)
    {
        var outp = new List<(string, int)>();
        foreach (var v in KeeloqGroup(variant)) outp.Add((KeeloqName(v), v));
        return outp;
    }
}

/// <summary>Fila de la lista de Mandos: un MANDO (tap -> control; menu renombrar/borrar) o un
/// GRUPO (badge "Grupo"; tap -> control de grupo up/stop/down). La gestion de grupos
/// (miembros/renombrar/borrar) sigue en la pestaña de Grupos; aqui el grupo solo se controla. </summary>
public class RemoteListItemVm
{
    public int Id { get; }
    public string Name { get; }
    public int Kind { get; }
    public int Proto { get; }
    public bool IsGroup { get; }
    public string BadgeText { get; }
    public Color BadgeColor { get; }   // color del TEXTO del badge (estilo soft)
    public Color BadgeBg { get; }      // fondo tenue del badge
    public string IconSource { get; }  // icono de la tarjeta (variante segun tema)
    public bool ShowMenu { get; }

    public RemoteListItemVm(RemoteDto d)
    {
        Id = d.Id;
        Name = string.IsNullOrWhiteSpace(d.Name) ? $"Mando {d.Id}" : d.Name;
        Kind = d.Kind;
        Proto = d.Proto;
        IsGroup = false;
        BadgeText = ProtoNames.Label(d.Proto, d.Variant);
        BadgeColor = ProtoPalette.TextOf(d.Proto);
        BadgeBg = ProtoPalette.BgOf(d.Proto);
        // Icono de la tarjeta: override local si lo hay, si no por tipo de control (kind).
        IconSource = CardIcon(RemoteIcons.BaseFor(d.Id, d.Kind));
        ShowMenu = true;
    }

    public RemoteListItemVm(GroupDto g, bool pulso = false)
    {
        Id = g.Id;
        Name = string.IsNullOrWhiteSpace(g.Name) ? $"Grupo {g.Id}" : g.Name;
        Kind = pulso ? 1 : 0;   // grupo de un boton (kind 1) = pulsar; el resto = subir/stop/bajar (kind 0)
        Proto = -1;
        IsGroup = true;
        BadgeText = "Grupo";
        var gBase = Color.FromArgb("#64748B");    // gris-azulado neutro para el grupo
        BadgeColor = ProtoPalette.SoftText(gBase);
        BadgeBg = ProtoPalette.SoftBg(gBase);
        IconSource = CardIcon("ic_grupo");
        ShowMenu = false;  // sin menu aqui; la gestion del grupo vive en la pestaña de Grupos
    }

    // Elige la variante clara/oscura del icono de la tarjeta segun el tema activo
    // (los VM se reconstruyen al cambiar de tema, asi que se evalua en el momento correcto).
    static string CardIcon(string baseName) => ProtoPalette.IsDark() ? baseName + "_dark.png" : baseName + ".png";
}

/// <summary>Vista de un mando detectado pasivamente (candidato a clonar).</summary>
public class RfRemoteVm
{
    public int Proto { get; }
    public int Kind { get; }
    public string SerialHex { get; }
    public long Rolling { get; }
    public int Button { get; }
    public int Variant { get; }
    public string SeedHex { get; }
    public bool Ready { get; }
    public bool NotReady => !Ready;
    public string Hint { get; }
    public string Title { get; }
    public string Sub { get; }

    public RfRemoteVm(RfRemoteDto d)
    {
        Proto = d.Proto;
        Kind = d.Kind;
        SerialHex = d.Serial;
        Rolling = d.Rolling;
        Button = d.Button;
        Variant = d.Variant;
        SeedHex = d.Seed;
        Ready = d.Ready != 0;
        // Captura en 2 pasos: io (9) necesita PROG + un botón; BFT (8), seed + una pulsación normal.
        Hint = d.Proto == 9 ? "pulsa PROG y luego un botón"
             : d.Proto == ProtoNames.BFT ? "pulsa un botón normal para completar"
             : "pulsa un botón para completar";
        Title = $"{ProtoNames.LabelDetected(d.Proto, d.Variant)} · {d.Serial}";
        var p = new List<string>();
        if (d.Proto == ProtoNames.V2) p.Add($"botón {d.Button}");
        p.Add($"rolling {d.Rolling}");
        if (d.Rssi.HasValue) p.Add($"{d.Rssi} dBm");
        p.Add(Ready ? "listo" : "incompleto");
        Sub = string.Join(" · ", p);
    }
}

/// <summary>Vista de una regla para la lista.</summary>
public class RuleVm : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public int Id { get; }
    public string Name { get; }
    public string Subtitle { get; }

    bool _isActive;
    public bool IsActive
    {
        get => _isActive;
        set { if (_isActive == value) return; _isActive = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsActive))); }
    }

    public bool Latched { get; }

    public string IconSource { get; }
    public bool IsTimed { get; }
    public bool ShowTime { get; }
    public string TimeLabel { get; }
    public bool ShowSim { get; }
    public string SimLabel { get; }
    public List<DayChip> DayChips { get; }

    public RuleVm(RuleDto d)
    {
        Id = d.Id;
        Name = string.IsNullOrWhiteSpace(d.Name) ? $"Regla {d.Id}" : d.Name;
        IsActive = d.Activa != 0;
        Latched = d.Latched != 0;
        var s = $"prioridad {d.Prio}";
        if (d.Seg != 0) s += " · seguridad";
        if (Latched) s += " · ENCLAVADA";
        Subtitle = s;

        IconSource = "ic_automatizaciones_dark.png";   // trazo claro, siempre sobre el cuadro granate (AppAccent)

        // Disparador horario: SRC_CLOCK (2) guarda la hora en minutos en Thr; SRC_ASTRO (3) = amanecer/atardecer (A).
        var clock = d.Trig?.FirstOrDefault(t => t.S == 2);
        var astro = d.Trig?.FirstOrDefault(t => t.S == 3);
        IsTimed = clock != null || astro != null;
        if (clock != null) { TimeLabel = MinToHHMM((int)clock.Thr); ShowTime = true; }
        else if (astro != null) { TimeLabel = astro.A != 0 ? "Atardecer" : "Amanecer"; ShowTime = true; }
        else { TimeLabel = ""; }

        if (d.Jit > 0) { SimLabel = $"Simulación de presencia · ±{d.Jit} min"; ShowSim = true; }
        else { SimLabel = ""; }

        var names = new[] { "L", "M", "X", "J", "V", "S", "D" };
        DayChips = new List<DayChip>(7);
        for (int i = 0; i < 7; i++) DayChips.Add(new DayChip(names[i], ((d.Days >> i) & 1) != 0));
    }

    static string MinToHHMM(int m) { m = ((m % 1440) + 1440) % 1440; return $"{m / 60:D2}:{m % 60:D2}"; }
}

/// <summary>Chip de día (L..D) para la tarjeta de regla, con colores ya resueltos por tema.</summary>
public class DayChip
{
    public string Label { get; }
    public bool On { get; }
    public Color Bg { get; }
    public Color Fg { get; }
    public DayChip(string label, bool on)
    {
        Label = label; On = on;
        var accent = Res("AppAccent", "#B94054");
        var field  = Res("AppRowBg",  "#F2EDEB");
        var muted  = Res("AppMuted",  "#686470");
        Bg = on ? accent : field;
        Fg = on ? Colors.White : muted;
    }
    static Color Res(string key, string fb) =>
        Application.Current?.Resources.TryGetValue(key, out var v) == true && v is Color c ? c : Color.FromArgb(fb);
}

/// <summary>Vista de un grupo: resuelve los ids de miembro a nombres de mando.</summary>
public class GroupVm
{
    public int Id { get; }
    public string Name { get; }
    public string MembersLabel { get; }
    public string MemberCsv { get; }
    public bool IsPulse { get; }          // grupo de un boton (miembros kind 1) -> un solo "Pulsar"
    public bool IsMove => !IsPulse;       // resto -> subir/stop/bajar

    public GroupVm(GroupDto g, IReadOnlyDictionary<int, string> names, bool pulso = false)
    {
        Id = g.Id;
        Name = string.IsNullOrWhiteSpace(g.Name) ? $"Grupo {g.Id}" : g.Name;
        var mem = g.Members ?? new();
        MemberCsv = string.Join(",", mem);
        MembersLabel = mem.Count == 0
            ? "(sin mandos)"
            : string.Join(", ", mem.Select(id => names.TryGetValue(id, out var n) ? n : $"#{id}"));
        IsPulse = pulso;
    }
}

/// <summary>Vista de una variable virtual.</summary>
public class VarVm
{
    public int Id { get; }
    public string Name { get; }
    public bool IsBool { get; }
    public bool IsNum { get; }
    public bool BoolValue { get; set; }
    public double Value { get; }
    public string Sub { get; }
    public string ValueLabel { get; }

    public VarVm(VarDto v)
    {
        Id = v.Id;
        Name = string.IsNullOrWhiteSpace(v.Name) ? $"var{v.Id}" : v.Name;
        IsNum = v.Type == 1;      // VAR_TYPE_NUM
        IsBool = !IsNum;          // VAR_TYPE_BOOL (0)
        BoolValue = v.Value != 0;
        Value = v.Value;
        var persist = v.Persist != 0 ? "persistente" : "volátil";
        Sub = $"{(IsNum ? "núm" : "bool")} · {persist}";
        ValueLabel = IsNum ? v.Value.ToString("0.###", CultureInfo.InvariantCulture) : (BoolValue ? "ON" : "OFF");
    }
}

/// <summary>Item del editor de miembros de grupo: un mando con casilla.
/// Family agrupa por compatibilidad: 0 = movimiento (kinds 0/2/3/4, suben/bajan),
/// 1 = un botón (kind 1, pulso suelto). Un grupo mezcla solo dentro de una familia.</summary>
public class MemberPick : INotifyPropertyChanged
{
    public int Id { get; }
    public string Name { get; }
    public int Kind { get; }
    public int Family { get; }
    public string Sub { get; }

    bool _selected;
    public bool Selected
    {
        get => _selected;
        set { if (_selected != value) { _selected = value; OnPC(nameof(Selected)); } }
    }

    bool _enabled = true;
    public bool Enabled
    {
        get => _enabled;
        set { if (_enabled != value) { _enabled = value; OnPC(nameof(Enabled)); OnPC(nameof(RowOpacity)); } }
    }
    public double RowOpacity => _enabled ? 1.0 : 0.35;

    public MemberPick(RemoteDto r, bool selected)
    {
        Id = r.Id;
        Name = string.IsNullOrWhiteSpace(r.Name) ? $"Mando {r.Id}" : r.Name;
        Kind = r.Kind;
        Family = r.Kind == 1 ? 1 : 0;
        Sub = r.Kind == 1 ? "un botón" : Kinds.Label(r.Kind);
        _selected = selected;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnPC(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

/// <summary>Icono de una tarjeta de Dispositivos segun su tipo (Dclass del firmware + nombre)
/// y la variante clara/oscura del tema activo.</summary>
public static class DeviceIcons
{
    // Catalogo elegible para sensores: auto + tipos de sensor + las estancias del catalogo de
    // mandos (RemoteIcons.Options empieza por auto/persiana/garaje; el resto son estancias).
    public static readonly (string Key, string Label)[] Options =
        new (string Key, string Label)[]
        {
            ("auto",                 "Automático (por tipo)"),
            ("ic_sensor",            "Temperatura"),
            ("ic_sensor_humedad",    "Humedad"),
            ("ic_sensor_puerta",     "Puerta"),
            ("ic_sensor_ventana",    "Ventana"),
            ("ic_sensor_movimiento", "Movimiento"),
            ("ic_sensor_presion",    "Presi\u00f3n"),
            ("ic_sensor_co2",        "CO\u2082"),
            ("ic_sensor_calidad_aire","Calidad de aire"),
            ("ic_sensor_humo",       "Humo"),
            ("ic_sensor_luminosidad","Luminosidad"),
            ("ic_sensor_lluvia",     "Lluvia"),
            ("ic_sensor_viento",     "Viento"),
            ("ic_sensor_inclinacion","Inclinaci\u00f3n"),
            ("ic_sensor_vibracion",  "Vibraci\u00f3n"),
            ("ic_sensor_ruido",      "Ruido"),
            ("ic_sensor_consumo",    "Consumo"),
            ("ic_sensor_bateria",    "Bater\u00eda"),
            ("ic_sensor_senal",      "Se\u00f1al"),
            ("ic_rf",                "RF genérico"),
        }.Concat(RemoteIcons.Options.Skip(3)).ToArray();

    static string PrefKey(string deviceKey) => $"device_icon_{deviceKey}";
    public static string GetOverride(string deviceKey) => Preferences.Get(PrefKey(deviceKey), "auto");
    public static void SetOverride(string deviceKey, string? key) => Preferences.Set(PrefKey(deviceKey), string.IsNullOrEmpty(key) ? "auto" : key);

    public static string PngFor(DeviceVm d)
    {
        var ov = GetOverride(d.Key);
        var baseName = (ov != "auto" && !string.IsNullOrEmpty(ov)) ? ov : AutoBase(d);
        return ProtoPalette.IsDark() ? baseName + "_dark.png" : baseName + ".png";
    }

    /// <summary>PNG a mostrar en el selector para una clave (resuelve "auto" al tipo de este sensor)
    /// y aplica la variante de tema.</summary>
    public static string DisplayPng(string key, DeviceVm d)
    {
        var baseName = (key == "auto") ? AutoBase(d) : key;
        return ProtoPalette.IsDark() ? baseName + "_dark.png" : baseName + ".png";
    }

    /// <summary>Icono automatico por tipo (Dclass del firmware + nombre), sin override.</summary>
    public static string AutoBase(DeviceVm d)
    {
        if (d.IsRemote) return "ic_rf";                      // mando detectado por RX (no es sensor)
        switch (d.Dclass)                                    // clase del firmware
        {
            case 1: return "ic_sensor_puerta";
            case 2: return "ic_sensor_movimiento";
            case 3: return "ic_sensor";                      // ic_sensor == termometro (temperatura)
        }
        // Dclass 0 (generico): afina por el nombre si se puede.
        var n = (d.Name ?? "").ToLowerInvariant();
        if (n.Contains("humedad") || n.Contains("humid"))    return "ic_sensor_humedad";
        if (n.Contains("movim"))                             return "ic_sensor_movimiento";
        if (n.Contains("puerta") || n.Contains("ventana"))   return "ic_sensor_puerta";
        return "ic_sensor";
    }
}

/// <summary>Vista de un sensor (guardado o detectado) para la lista.</summary>
public class DeviceVm : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Key { get; }       // clave estable para casar filas entre refrescos (no salta el scroll)
    public string Name { get; }
    public string Source { get; }
    public string Addr { get; }

    string _readings;
    public string Readings
    {
        get => _readings;
        private set
        {
            if (_readings == value) return;
            _readings = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Readings)));
        }
    }

    // Opcion C: la lectura se compone de piezas por metrica (0=principal, 1=humedad, 2=bateria)
    // + una cola (rssi/antiguedad, del sondeo). Tanto el sondeo como el push (evt) actualizan las
    // piezas que tocan y se recompone la linea -> formato consistente venga de donde venga.
    readonly string?[] _pieces = new string?[3];
    string? _tail;

    public bool Saved { get; }
    public bool NotSaved => !Saved;
    public int SavedId { get; }      // id del sensor guardado (0 si es detectado)
    public int SourceCode { get; }   // 0 = BLE, 1 = 433
    public int Dclass { get; }       // 0 sensor · 1 puerta · 2 movimiento · 3 temperatura
    public bool IsRemote { get; }    // true = mando detectado por RX (no es sensor)
    public RfRemoteVm? Remote { get; }

    // Visibilidad de los botones de la tarjeta:
    public bool ShowGuardar => NotSaved && !IsRemote;                  // sensor detectado -> Guardar
    public bool ShowAnadir => IsRemote && Remote is { Ready: true };   // mando listo -> Añadir
    public bool ShowHint => IsRemote && Remote is not { Ready: true }; // mando en 2 pasos -> aviso
    public bool ShowMenu => Saved;                                     // sensor guardado -> ⋯
    public bool ShowIgnorar => NotSaved;                               // detectado (sensor o mando) -> se puede ignorar (vecino)
    public string RemoteHint => Remote?.Hint ?? "";

    /// <summary>Icono de la tarjeta por tipo (Dclass/nombre) y variante de tema.</summary>
    public string IconSource => DeviceIcons.PngFor(this);

    DeviceVm(string key, string name, string source, string addr, string readings, bool saved,
             int savedId, int sourceCode, int dclass, bool isRemote = false, RfRemoteVm? remote = null)
    {
        Key = key; Name = name; Source = source; Addr = addr; _readings = readings; Saved = saved;
        SavedId = savedId; SourceCode = sourceCode; Dclass = dclass;
        IsRemote = isRemote; Remote = remote;
    }

    public static DeviceVm FromDevice(DeviceDto d, SignalDto? m0 = null, SignalDto? m1 = null, SignalDto? m2 = null)
    {
        var vm = new DeviceVm(
            $"d{d.Id}",
            (string.IsNullOrWhiteSpace(d.Name) || d.Name == "?") ? d.Addr : d.Name,
            d.Source == 1 ? "433" : d.Source == 2 ? "MQTT" : "BLE", d.Addr,
            "", true, d.Id, d.Source, d.Dclass);
        vm._pieces[0] = PieceFor(m0, d.Dclass);
        vm._pieces[1] = PieceFor(m1, d.Dclass);
        vm._pieces[2] = PieceFor(m2, d.Dclass);
        vm._tail = TailFor(d);
        vm._readings = vm.Compose();
        return vm;
    }

    public static DeviceVm FromBle(BleDto b) => new(
        $"b{b.Mac}",
        string.IsNullOrWhiteSpace(b.Name) ? b.Mac : b.Name!, "BLE", b.Mac,
        BuildReadings(b.TempC100, b.HumiC100, b.Batt, b.Door, b.Motion, b.Rssi, b.AgeMs), false,
        0, 0, InferClass(b.Door, b.Motion, b.TempC100));

    public static DeviceVm FromRf(RfDto r) => new(
        $"r{r.Addr}",
        r.Addr, "433", r.Addr,
        BuildReadings(r.TempC100, r.HumiC100, r.Batt, null, null, r.Rssi, r.AgeMs), false,
        0, 1, InferClass(null, null, r.TempC100));

    public static DeviceVm FromRemote(RfRemoteVm rm) => new(
        $"m{rm.Proto}:{rm.SerialHex}",
        $"{ProtoNames.LabelDetected(rm.Proto, rm.Variant)} · mando", ProtoNames.LabelDetected(rm.Proto, rm.Variant), $"#{rm.SerialHex}", rm.Sub, false,
        0, 0, 0, isRemote: true, remote: rm);

    static int InferClass(int? door, int? motion, int? temp)
        => door.HasValue ? 1 : motion.HasValue ? 2 : temp.HasValue ? 3 : 0;

    /// <summary>Push (F3): llega UNA metrica -> actualiza su pieza y recompone la linea.</summary>
    public void ApplySignal(SignalDto s)
    {
        if (s.Metric < 0 || s.Metric > 2) return;
        _pieces[s.Metric] = PieceFor(s, Dclass);
        Readings = Compose();
    }

    /// <summary>Copia el estado de lectura de otra fila (recien calculada por el sondeo) a esta,
    /// EN SITIO: asi el poll refresca todo (incluida la cola rssi/antiguedad) sin reconstruir.</summary>
    public void AbsorbReadings(DeviceVm o)
    {
        Array.Copy(o._pieces, _pieces, 3);
        _tail = o._tail;
        Readings = o._readings;
    }

    // Pieza formateada de una metrica (null si no hay lectura). 1=humedad, 2=bateria, 0=la de su clase.
    static string? PieceFor(SignalDto? s, int dclass)
    {
        if (s is null || !s.Valida) return null;
        var u = string.IsNullOrEmpty(s.Unidad) ? "" : $" {s.Unidad}";
        return s.Metric switch
        {
            1 => $"{s.Valor:0.#} %HR",
            2 => $"batería {s.Valor:0.#}%",
            _ => s.Tipo == 0 ? BinaryText(dclass, s.Valor != 0) : $"{s.Valor:0.#}{u}",
        };
    }

    // Texto de un binario por su clase (decidido 2026-12-27: texto por clase, no "activo/inactivo").
    static string BinaryText(int dclass, bool on) => dclass switch
    {
        1 => on ? "puerta abierta" : "puerta cerrada",   // DOOR
        2 => on ? "movimiento"     : "sin movimiento",   // MOTION
        5 => on ? "humo detectado" : "sin humo",         // SMOKE
        6 => on ? "gas detectado"  : "sin gas",          // GAS
        7 => on ? "fuga de agua"   : "sin fuga",         // WATER
        _ => on ? "activo"         : "inactivo",
    };

    // Cola con rssi/antiguedad (del sondeo /api/devices; el evt no las trae -> se quedan del ultimo poll).
    static string? TailFor(DeviceDto d)
    {
        var t = new List<string>();
        if (d.Rssi.HasValue) t.Add($"{d.Rssi} dBm");
        if (d.AgeMs.HasValue) t.Add(Age(d.AgeMs.Value));
        return t.Count > 0 ? string.Join(" · ", t) : null;
    }

    string Compose()
    {
        var parts = new List<string>();
        foreach (var p in _pieces) if (p is not null) parts.Add(p);
        if (_tail is not null) parts.Add(_tail);
        return parts.Count > 0 ? string.Join(" · ", parts) : "sin lectura en vivo";
    }

    static string BuildReadings(int? temp, int? humi, int? batt, int? door, int? motion, int? rssi, long? ageMs)
    {
        var p = new List<string>();
        if (temp.HasValue) p.Add($"{temp.Value / 100.0:0.0} °C");
        if (humi.HasValue) p.Add($"{humi.Value / 100.0:0} %HR");
        if (batt.HasValue) p.Add($"batería {batt}%");
        if (door.HasValue) p.Add(door.Value != 0 ? "puerta abierta" : "puerta cerrada");
        if (motion.HasValue) p.Add(motion.Value != 0 ? "movimiento" : "sin movimiento");
        if (rssi.HasValue) p.Add($"{rssi} dBm");
        if (ageMs.HasValue) p.Add(Age(ageMs.Value));
        return p.Count > 0 ? string.Join(" · ", p) : "sin lectura en vivo";
    }

    static string Age(long ms)
    {
        var s = ms / 1000;
        if (s < 60) return $"hace {s} s";
        if (s < 3600) return $"hace {s / 60} min";
        return $"hace {s / 3600} h";
    }
}

/// <summary>Grupo para la CollectionView agrupada (Guardados / Detectados).</summary>
public class DeviceGroup : List<DeviceVm>
{
    public string Title { get; }
    public DeviceGroup(string title, IEnumerable<DeviceVm> items) : base(items.ToList()) { Title = title; }
}
