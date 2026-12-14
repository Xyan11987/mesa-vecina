using System.Text.Json;
using System.Text.Json.Serialization;

namespace MesaVecina.Servicios;

public class ArchivoMercado(IWebHostEnvironment entorno, IConfiguration configuracion, TimeProvider reloj)
{
    private readonly object bloqueo = new();
    private readonly string ruta = configuracion["Mercado:RutaDatos"]
        ?? Path.Combine(entorno.ContentRootPath, "App_Data", "mercado.json");

    private static readonly JsonSerializerOptions Opciones = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public T Leer<T>(Func<DatosMercado, T> consulta)
    {
        lock (bloqueo)
        {
            return consulta(Cargar(out _));
        }
    }

    public string? Modificar(Func<DatosMercado, string?> cambio)
    {
        lock (bloqueo)
        {
            var datos = Cargar(out var requiereRespaldo);
            var error = cambio(datos);
            if (error is null)
            {
                if (requiereRespaldo && !File.Exists(ruta + ".v1.bak"))
                {
                    File.Copy(ruta, ruta + ".v1.bak");
                }
                Guardar(datos);
            }

            return error;
        }
    }

    private DatosMercado Cargar(out bool requiereRespaldo)
    {
        var existe = File.Exists(ruta);
        var datos = existe
            ? JsonSerializer.Deserialize<DatosMercado>(File.ReadAllText(ruta), Opciones)
                ?? throw new InvalidDataException("El archivo de Mesa Vecina no contiene datos.")
            : configuracion.GetValue("Mercado:DatosDemo", true) ? DemostracionMercado.Crear(reloj.GetUtcNow()) : new DatosMercado();
        if (datos.Version > DatosMercado.VersionActual)
        {
            throw new InvalidDataException("El archivo requiere una versión más reciente de Mesa Vecina.");
        }

        requiereRespaldo = existe && datos.Version < DatosMercado.VersionActual;
        datos.ActualizarEsquema();
        return datos;
    }

    private void Guardar(DatosMercado datos)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
        var temporal = ruta + ".tmp";
        File.WriteAllText(temporal, JsonSerializer.Serialize(datos, Opciones));
        File.Move(temporal, ruta, overwrite: true);
    }
}
