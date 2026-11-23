namespace MesaVecina.Models;

public enum CategoriaComida
{
    Salado = 1,
    Dulce = 2
}

public enum FotoComida
{
    SinFoto,
    Empanadas,
    Brownies,
    Arepas
}

public record Publicacion(
    int Id,
    int VendedorId,
    string Titulo,
    string Descripcion,
    CategoriaComida Categoria,
    decimal Precio,
    string Retiro,
    FotoComida Foto,
    bool Visible);
