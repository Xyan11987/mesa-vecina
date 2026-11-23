using System.Text.Json;
using System.Text.Json.Serialization;

namespace MesaVecina.Servicios;

public class ArchivoMercado(IWebHostEnvironment entorno, IConfiguration configuracion)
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
            return consulta(Cargar());
        }
    }

    public string? Modificar(Func<DatosMercado, string?> cambio)
    {
        lock (bloqueo)
        {
            var datos = Cargar();
            var error = cambio(datos);
            if (error is null)
            {
                Guardar(datos);
            }

            return error;
        }
    }

    private DatosMercado Cargar()
    {
        if (!File.Exists(ruta))
        {
            return DatosMercado.CrearEjemplos();
        }

        return JsonSerializer.Deserialize<DatosMercado>(File.ReadAllText(ruta), Opciones)
            ?? throw new InvalidDataException("El archivo de Mesa Vecina no contiene datos.");
    }

    private void Guardar(DatosMercado datos)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ruta))!);
        var temporal = ruta + ".tmp";
        File.WriteAllText(temporal, JsonSerializer.Serialize(datos, Opciones));
        File.Move(temporal, ruta, overwrite: true);
    }
}
