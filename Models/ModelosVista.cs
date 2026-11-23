namespace MesaVecina.Models;

public record OfertaVista(
    Publicacion Publicacion,
    PerfilDemo Vendedor,
    EstadoPedido? Estado,
    Reputacion Reputacion)
{
    public string EstadoTexto => Estado?.ToString() ?? "Disponible";
}

public record CatalogoVista(IReadOnlyList<OfertaVista> Ofertas, CategoriaComida? Categoria);

public record PedidoVista(
    Pedido Pedido,
    PerfilDemo Contraparte,
    Reputacion Reputacion,
    Valoracion? MiValoracion,
    Valoracion? ValoracionRecibida);
