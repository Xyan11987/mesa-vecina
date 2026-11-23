using MesaVecina.Models;

namespace MesaVecina.Servicios;

public class DatosMercado
{
    public List<Publicacion> Publicaciones { get; init; } = [];
    public List<Pedido> Pedidos { get; init; } = [];
    public List<Valoracion> Valoraciones { get; init; } = [];

    public static DatosMercado CrearEjemplos() => new()
    {
        Publicaciones =
        [
            new(1, 1, "Empanadas de queso", "Un lote de 4 empanadas horneadas, con ají casero aparte.",
                CategoriaComida.Salado, 5.00m, "Urdesa · 17:00 a 19:00", FotoComida.Empanadas, true),
            new(2, 2, "Brownies de chocolate", "Un lote de 6 brownies de chocolate con centro suave.",
                CategoriaComida.Dulce, 7.50m, "Kennedy · 16:00 a 18:00", FotoComida.Brownies, true),
            new(3, 1, "Arepas de pollo y aguacate", "Un lote de 3 arepas hechas en casa con pollo desmechado y aguacate.",
                CategoriaComida.Salado, 6.00m, "Urdesa · 18:00 a 20:00", FotoComida.Arepas, true)
        ]
    };
}
