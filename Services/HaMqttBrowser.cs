using System.Text;
using System.Text.Json;
using MQTTnet;
using MQTTnet.Client;

namespace MultiRfApp.Services;

/// <summary>Un sensor descubierto en el broker por MQTT discovery, listo para dar de alta en el hub.</summary>
public class MqttCatalogEntry
{
    public string Name { get; set; } = "";
    public string StateTopic { get; set; } = "";   // topic al que se suscribira el hub
    public string Key { get; set; } = "";           // clave JSON (de value_template); "" = payload crudo
    public int    Dclass { get; set; }              // dclass del hub: 1 puerta, 2 movimiento, 3 temp, 4 numero
    public string Unit { get; set; } = "";           // informativo (el hub aun no guarda unidad)
    public string Component { get; set; } = "";      // sensor | binary_sensor
    public string DeviceName { get; set; } = "";     // aparato al que pertenece (objeto device del config) -> agrupacion
    public bool   Added { get; set; }                // ya dado de alta en el hub (se marca en la lista)

    // Para pintar en la lista.
    public string Sub => $"{(Component == "binary_sensor" ? "binario" : (Unit.Length > 0 ? Unit : "numero"))} · {StateTopic}";
}

/// <summary>
/// Navegador del catalogo de HA: el APK (no el ESP) se conecta al broker y lee los configs de
/// discovery retenidos. Decidido asi por RAM: HA puede tener cientos de entidades; el movil las
/// filtra y al hub solo le llega el pu帽ado elegido. Solo salen los MQTT nativos (Zigbee2MQTT,
/// ESPHome, DiscoveryStream Alt...), que es lo correcto.
/// </summary>
public class HaMqttBrowser
{
    readonly HubClient _hub;
    public HaMqttBrowser(HubClient hub) { _hub = hub; }

    public async Task<List<MqttCatalogEntry>> BrowseAsync(string password, CancellationToken ct = default)
    {
        var cfg = await _hub.GetMqttAsync(ct);
        if (cfg is null || string.IsNullOrWhiteSpace(cfg.Host))
            throw new InvalidOperationException("No hay broker MQTT configurado (Ajustes -> MQTT).");

        var found = new Dictionary<string, MqttCatalogEntry>();   // clave = topic del config (deduplica)

        var factory = new MqttFactory();
        using var client = factory.CreateMqttClient();

        client.ApplicationMessageReceivedAsync += e =>
        {
            try
            {
                var topic = e.ApplicationMessage.Topic;
                var payload = e.ApplicationMessage.ConvertPayloadToString() ?? "";
                var entry = Parse(topic, payload);
                if (entry is not null) found[topic] = entry;
                else found.Remove(topic);   // config vacio = entidad borrada en HA
            }
            catch { /* un config que no parsea: se ignora */ }
            return Task.CompletedTask;
        };

        var ob = new MqttClientOptionsBuilder()
            .WithTcpServer(cfg.Host, cfg.Puerto > 0 ? cfg.Puerto : 1883)
            .WithCleanSession();
        if (!string.IsNullOrEmpty(cfg.Usuario))
            ob = ob.WithCredentials(cfg.Usuario, password ?? "");

        await client.ConnectAsync(ob.Build(), ct);

        var sub = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter("homeassistant/sensor/#")
            .WithTopicFilter("homeassistant/binary_sensor/#")
            .Build();
        await client.SubscribeAsync(sub, ct);

        await Task.Delay(2000, ct);   // deja llegar los retenidos
        try { await client.DisconnectAsync(); } catch { /* da igual */ }

        var lista = found.Values.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();

        // Marcar los que ya estan dados de alta en el hub (sensores MQTT = Source 2).
        // El addr del hub es FNV-1a 32b de topic(+clave) -> "mq" + 8 hex; lo replicamos para cruzar.
        try
        {
            var devs = await _hub.GetDevicesAsync(ct);
            var yaAlta = devs.Where(d => d.Source == 2)
                             .Select(d => d.Addr)
                             .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var e in lista) e.Added = yaAlta.Contains(AddrForTopic(e.StateTopic, e.Key));
        }
        catch { /* si falla /api/devices, simplemente no marcamos */ }

        return lista;
    }

    /// <summary>Replica exacta del hash del firmware (httpd_devices.cpp): FNV-1a 32b de
    /// topic(+clave) -> "mq"+8hex. La clave entra con un separador 0x1f; sin clave (valor crudo)
    /// el hash queda igual que antes.</summary>
    public static string AddrForTopic(string topic, string key)
    {
        uint h = 2166136261u;
        foreach (byte b in System.Text.Encoding.UTF8.GetBytes(topic)) { h ^= b; h *= 16777619u; }
        if (!string.IsNullOrEmpty(key))
        {
            h ^= 0x1f; h *= 16777619u;               // separador topic|clave (identico al firmware)
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(key)) { h ^= b; h *= 16777619u; }
        }
        return "mq" + h.ToString("x8");
    }

    static MqttCatalogEntry? Parse(string topic, string payload)
    {
        var parts = topic.Split('/');
        if (parts.Length < 3 || parts[0] != "homeassistant") return null;
        var component = parts[1];
        if (component != "sensor" && component != "binary_sensor") return null;
        if (string.IsNullOrWhiteSpace(payload)) return null;   // config vacio = borrado

        using var doc = JsonDocument.Parse(payload);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;

        string Get(params string[] keys)
        {
            foreach (var k in keys)
                if (root.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String)
                    return v.GetString() ?? "";
            return "";
        }

        var baseTopic = Get("~");
        string Resolve(string t)
        {
            if (string.IsNullOrEmpty(t)) return t;
            if (t == "~") return baseTopic;
            if (t.StartsWith("~/")) return baseTopic + t.Substring(1);
            return t;
        }

        var uniq = Get("uniq_id", "unique_id");
        var stat = Resolve(Get("stat_t", "state_topic"));
        if (string.IsNullOrEmpty(stat)) return null;                 // sin state_topic no sirve

        // anti-bucle: nunca listar nuestras propias entidades
        if (uniq.StartsWith("multirf_") || stat.StartsWith("multirf/")) return null;

        var name = Get("name");
        if (string.IsNullOrWhiteSpace(name)) name = uniq.Length > 0 ? uniq : stat;

        var devcla = Get("dev_cla", "device_class").ToLowerInvariant();
        var unit   = Get("unit_of_meas", "unit_of_measurement");
        var key    = KeyFromTemplate(Get("val_tpl", "value_template"));
        var devName = DeviceNameOf(root);

        return new MqttCatalogEntry
        {
            Name = name, StateTopic = stat, Key = key, Unit = unit,
            Component = component, Dclass = MapDclass(component, devcla), DeviceName = devName,
        };
    }

    // Nombre del aparato al que pertenece la entidad (objeto device del config: dev/device ->
    // name, o el 1er identificador si no hay name). "" si el config no trae device.
    static string DeviceNameOf(JsonElement root)
    {
        if (!root.TryGetProperty("dev", out var dev) && !root.TryGetProperty("device", out dev))
            return "";
        if (dev.ValueKind != JsonValueKind.Object) return "";
        if (dev.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
        {
            var s = n.GetString() ?? "";
            if (s.Length > 0) return s;
        }
        if (dev.TryGetProperty("ids", out var id) || dev.TryGetProperty("identifiers", out id))
        {
            if (id.ValueKind == JsonValueKind.String) return id.GetString() ?? "";
            if (id.ValueKind == JsonValueKind.Array && id.GetArrayLength() > 0 && id[0].ValueKind == JsonValueKind.String)
                return id[0].GetString() ?? "";
        }
        return "";
    }

    // Saca la clave JSON del value_template. OJO con Zigbee2MQTT, que envuelve el acceso en un
    // guard: {% if "battery" in value_json %}{{ value_json["battery"] }}{% endif %}. El PRIMER
    // "value_json" es el del guard (no lleva [ ni . detras) -> hay que coger el ACCESO real:
    // value_json.temp / value_json["x"] / value_json['x']. Sin acceso (payload crudo) -> "".
    static string KeyFromTemplate(string tpl)
    {
        if (string.IsNullOrEmpty(tpl)) return "";
        int from = 0;
        while (true)
        {
            int i = tpl.IndexOf("value_json", from, StringComparison.Ordinal);
            if (i < 0) break;
            int j = i + "value_json".Length;
            while (j < tpl.Length && tpl[j] == ' ') j++;                     // espacios tras value_json
            if (j < tpl.Length && (tpl[j] == '[' || tpl[j] == '.'))          // es un ACCESO, no el guard
            {
                j++;                                                        // saltar [ o .
                while (j < tpl.Length && (tpl[j] == '\'' || tpl[j] == '"' || tpl[j] == ' ')) j++;
                var sb = new StringBuilder();
                while (j < tpl.Length && (char.IsLetterOrDigit(tpl[j]) || tpl[j] == '_')) { sb.Append(tpl[j]); j++; }
                if (sb.Length > 0) return sb.ToString();
            }
            from = i + "value_json".Length;                                 // buscar el siguiente value_json
        }
        return "";
    }

    // device_class de HA -> dclass del hub.
    static int MapDclass(string component, string devcla)
    {
        if (component == "binary_sensor")
            return devcla switch
            {
                "smoke"                    => 5,
                "gas" or "carbon_monoxide" => 6,
                "moisture"                 => 7,
                "motion" or "occupancy" or "presence" or "moving" or "vibration" => 2,
                _                          => 1,   // puerta/contacto por defecto
            };
        return devcla == "temperature" ? 3 : 4;   // 3 temp, 4 numero (humedad, bateria, lux...)
    }
}
