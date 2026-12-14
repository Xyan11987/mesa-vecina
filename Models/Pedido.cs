namespace MesaVecina.Models;

public enum EstadoPedido
{
    Reservado,
    Entregado
}

public record Pedido(
    int Id,
    int PublicacionId,
    int CompradorId,
    int VendedorId,
    string Titulo,
    decimal PrecioAcordado,
    string Retiro,
    EstadoPedido Estado)
{
    public int? LocalId { get; init; }
    public string? LocalNombre { get; init; }
    public CategoriaComida? Categoria { get; init; }
    public int? Cantidad { get; init; }
    public UnidadAlimento? Unidad { get; init; }
    public int? Raciones { get; init; }
    public DateTimeOffset? FechaPedido { get; init; }
    public DateTimeOffset? FechaEntrega { get; init; }
    public VentanaRetiro? RetiroProgramado { get; init; }

    public static Pedido Reservar(int id, Publicacion oferta, Establecimiento? local,
        int compradorId, DateTimeOffset fecha) =>
        new(id, oferta.Id, compradorId, oferta.VendedorId, oferta.Titulo, oferta.Precio,
            oferta.Retiro, EstadoPedido.Reservado)
        {
            LocalId = local?.Id,
            LocalNombre = local?.Nombre,
            Categoria = oferta.Categoria,
            Cantidad = oferta.Cantidad,
            Unidad = oferta.Unidad,
            Raciones = oferta.Raciones,
            FechaPedido = fecha,
            RetiroProgramado = oferta.RetiroProgramado
        };
}
