namespace MesaVecina.Models;

public record Valoracion(
    int PedidoId,
    int AutorId,
    int DestinatarioId,
    int? Sabor,
    int Fiabilidad);

public record Reputacion(int Cantidad, double? Sabor, double? Fiabilidad);
