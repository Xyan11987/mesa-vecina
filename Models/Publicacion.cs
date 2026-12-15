namespace MesaVecina.Models;

public enum CategoriaComida
{
    Salado = 1,
    Dulce = 2,
    Bebida = 3,
    Panaderia = 4,
    Vegetariano = 5,
    Saludable = 6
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
    bool Visible)
{
    public int? LocalId { get; init; }
    public long Revision { get; init; }
    public int? Cantidad { get; init; }
    public UnidadAlimento? Unidad { get; init; }
    public int? Raciones { get; init; }
    public DateTimeOffset? PublicadaEn { get; init; }
    public VentanaRetiro? RetiroProgramado { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public decimal? PrecioUnitario => Cantidad is > 0 ? Precio / Cantidad.Value : null;

    public int? CantidadEn(UnidadAlimento unidad) =>
        unidad == UnidadAlimento.Racion ? Raciones ?? (Unidad == unidad ? Cantidad : null)
        : Unidad == unidad ? Cantidad : null;
}
