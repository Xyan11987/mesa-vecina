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

public record CatalogoVista(IReadOnlyList<OfertaVista> Ofertas, CategoriaComida? Categoria);

public record PedidoVista(
    Pedido Pedido,
    PerfilDemo Contraparte,
    Reputacion Reputacion,
    Valoracion? MiValoracion,
    Valoracion? ValoracionRecibida);
