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
    EstadoPedido Estado);
