namespace MesaVecina.Models;

public record OfertaVista(
    Publicacion Publicacion,
    PerfilDemo Vendedor,
    EstadoPedido? Estado,
    Reputacion Reputacion,
    Establecimiento? Local,
    bool Vencida)
{
    public bool Disponible => Publicacion.Visible && Estado is null && !Vencida;
    public string EstadoTexto => Estado switch
    {
        EstadoPedido.Entregado => "Agotada",
        EstadoPedido.Reservado => "Reservada",
        _ => Vencida ? "Vencida" : "Disponible"
    };
}

public record CatalogoVista(IReadOnlyList<OfertaVista> Ofertas, CategoriaComida? Categoria,
    string? Buscar = null, string? Orden = null, bool SoloDisponibles = false);

public record LocalVista(Establecimiento Local, PerfilDemo Vendedor, IReadOnlyList<OfertaVista> Ofertas);

public record PedidoVista(
    Pedido Pedido,
    PerfilDemo Contraparte,
    Reputacion Reputacion,
    Valoracion? MiValoracion,
    Valoracion? ValoracionRecibida);
