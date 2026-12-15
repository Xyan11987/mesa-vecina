using MesaVecina.Models;

namespace MesaVecina.Servicios;

public static class DemostracionMercado
{
    private sealed record Producto(string Nombre, CategoriaComida Categoria, FotoComida Foto,
        UnidadAlimento Unidad, int Cantidad, decimal Precio);

    private static readonly Producto[] Menu =
    [
        new("Empanadas de queso", CategoriaComida.Salado, FotoComida.Empanadas, UnidadAlimento.Unidad, 10, 12.50m),
        new("Brownies de chocolate", CategoriaComida.Dulce, FotoComida.Brownies, UnidadAlimento.Unidad, 10, 13.25m),
        new("Arroz con verduras", CategoriaComida.Vegetariano, FotoComida.SinFoto, UnidadAlimento.Racion, 15, 22.50m),
        new("Jugo de maracuyá", CategoriaComida.Bebida, FotoComida.SinFoto, UnidadAlimento.Mililitro, 1000, 5.75m),
        new("Panes de yuca", CategoriaComida.Panaderia, FotoComida.SinFoto, UnidadAlimento.Unidad, 15, 14.50m),
        new("Arepas de pollo y aguacate", CategoriaComida.Salado, FotoComida.Arepas, UnidadAlimento.Unidad, 15, 19.50m)
    ];

    public static DatosMercado Crear(DateTimeOffset ahora)
    {
        var datos = new DatosMercado
        {
            Version = DatosMercado.VersionActual,
            EsDemostracion = true,
            Locales =
            [
                new(1, "Cocina de Ana", 1), new(2, "Horno de Mateo", 2),
                new(3, "Olla del Puerto", 7), new(4, "Casa del Cacao", 8),
                new(5, "Fogón de Urdesa", 1), new(6, "Pan de la Esquina", 2),
                new(7, "Mesa de la Bahía", 7), new(8, "Verde Mangle", 8),
                new(9, "Comedor Las Peñas", 7), new(10, "Dulce del Estero", 8)
            ]
        };
        var hoy = DateOnly.FromDateTime(ahora.ToOffset(VentanaRetiro.HoraEcuador).DateTime);
        foreach (var local in datos.Locales)
        {
            for (var numero = 0; numero < 8; numero++)
            {
                var producto = numero >= 6
                    ? Menu[local.Id % 2 == 0 ? 1 : 0]
                    : Menu[(numero + local.Id - 1) % Menu.Length];
                var dias = numero >= 6 ? -(10 + local.Id * 5 + (numero - 6) * 37) : 2 + local.Id % 4;
                var dia = hoy.AddDays(dias);
                var cantidad = producto.Cantidad + (local.Id % 3) * (producto.Unidad == UnidadAlimento.Mililitro ? 250 : 5);
                var precio = producto.Precio + (local.Id % 5) * 1.25m + (numero == 7 ? 1m : 0);
                var retiro = VentanaRetiro.Crear($"Punto de retiro {local.Nombre}, Guayaquil", dia,
                    new TimeOnly(9 + (local.Id % 3) * 3, 0), new TimeOnly(12 + (local.Id % 3) * 3, 0));
                var oferta = CrearOferta(datos.Publicaciones.Count + 1, local, producto, cantidad, precio, retiro);
                datos.Publicaciones.Add(oferta);
                if (numero < 6 && (numero != 5 || local.Id % 3 != 0))
                {
                    continue;
                }

                var comprador = local.Id % 2 == 0 ? 5 : 3;
                if (numero == 7 && local.Id is 1 or 2)
                {
                    comprador = local.Id == 1 ? 5 : 3;
                }
                if (numero >= 6 && local.Id is 3 or 4)
                {
                    comprador = 3;
                    oferta = oferta with { Titulo = Menu[0].Nombre, Categoria = Menu[0].Categoria, Foto = Menu[0].Foto };
                    datos.Publicaciones[^1] = oferta;
                }
                var pedido = Pedido.Reservar(datos.Pedidos.Count + 1, oferta, local, comprador,
                    numero >= 6 ? retiro.Desde.AddDays(-2) : retiro.Desde.AddDays(-7));
                if (numero >= 6)
                {
                    pedido = pedido with { Estado = EstadoPedido.Entregado, FechaEntrega = retiro.Desde.AddMinutes(45) };
                    datos.Valoraciones.Add(new(pedido.Id, comprador, local.VendedorId,
                        2 + (local.Id + numero) % 4, 3 + (local.Id * 2 + numero) % 3));
                    datos.Valoraciones.Add(new(pedido.Id, local.VendedorId, comprador, null, 3 + (local.Id + numero) % 3));
                }
                datos.Pedidos.Add(pedido);
            }
        }

        var especial = new Producto("Menú de verduras para grupos", CategoriaComida.Vegetariano, FotoComida.SinFoto,
            UnidadAlimento.Racion, 40, 35m);
        var lotesParaGrupos = new (Establecimiento Local, Producto Producto)[]
        {
            (datos.Locales[0], especial),
            (datos.Locales[7], especial with { Cantidad = 60, Precio = 49m }),
            (datos.Locales[8], especial with { Cantidad = 100, Precio = 110m }),
            (datos.Locales[7], new("Ensalada de quinoa y garbanzos", CategoriaComida.Saludable,
                FotoComida.SinFoto, UnidadAlimento.Racion, 25, 32.50m)),
            (datos.Locales[0], new("Pollo a la plancha con verduras", CategoriaComida.Saludable,
                FotoComida.SinFoto, UnidadAlimento.Racion, 35, 47.25m)),
            (datos.Locales[8], new("Tazón de lentejas y arroz integral", CategoriaComida.Saludable,
                FotoComida.SinFoto, UnidadAlimento.Racion, 40, 56m))
        };
        foreach (var (local, producto) in lotesParaGrupos)
        {
            var retiro = VentanaRetiro.Crear($"Punto de retiro {local.Nombre}, Guayaquil",
                hoy.AddDays(3), new(11, 0), new(15, 0));
            datos.Publicaciones.Add(CrearOferta(datos.Publicaciones.Count + 1, local, producto,
                producto.Cantidad, producto.Precio, retiro));
        }
        return datos;
    }

    private static Publicacion CrearOferta(int id, Establecimiento local, Producto producto, int cantidad,
        decimal precio, VentanaRetiro retiro) =>
        new(id, local.VendedorId, producto.Nombre, $"Lote de {cantidad} {producto.Unidad.ToString().ToLowerInvariant()}.",
            producto.Categoria, precio, retiro.Descripcion, producto.Foto, true)
        {
            LocalId = local.Id,
            Cantidad = cantidad,
            Unidad = producto.Unidad,
            Raciones = producto.Unidad == UnidadAlimento.Racion ? cantidad : null,
            PublicadaEn = retiro.Desde.AddDays(-8),
            RetiroProgramado = retiro,
            Revision = DateOnly.FromDateTime(retiro.Desde.DateTime).DayNumber
        };
}
