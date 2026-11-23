using MesaVecina.Models;

namespace MesaVecina.Servicios;

public class Mercado(ArchivoMercado archivo)
{
    public IReadOnlyList<OfertaVista> Catalogo(CategoriaComida? categoria) => archivo.Leer(datos =>
        CargarOfertas(datos)
            .Where(oferta => oferta.Publicacion.Visible && oferta.Estado != EstadoPedido.Entregado)
            .Where(oferta => categoria is null || oferta.Publicacion.Categoria == categoria)
            .ToList());

    public IReadOnlyList<OfertaVista> Administracion() => archivo.Leer(datos => CargarOfertas(datos).ToList());

    public OfertaVista? BuscarOferta(int id) =>
        archivo.Leer(datos => CargarOfertas(datos).FirstOrDefault(oferta => oferta.Publicacion.Id == id));

    public string? GuardarPublicacion(int? id, PublicacionFormulario formulario) => archivo.Modificar(datos =>
    {
        var anterior = id is null ? null : datos.Publicaciones.Find(publicacion => publicacion.Id == id);
        if (id is not null && anterior is null)
        {
            return "La publicación ya no existe.";
        }

        var vendedorId = anterior?.VendedorId ?? formulario.VendedorId;
        if (PerfilDemo.Buscar(vendedorId)?.Rol != RolDemo.Vendedor)
        {
            return "Elige un perfil de vendedor.";
        }

        if (formulario.Precio is not decimal precio || precio != decimal.Round(precio, 2))
        {
            return "Escribe un precio con hasta dos decimales.";
        }

        var publicacionId = id ?? (datos.Publicaciones.Select(item => item.Id).DefaultIfEmpty().Max() + 1);
        var publicacion = new Publicacion(
            publicacionId, vendedorId, formulario.Titulo.Trim(), formulario.Descripcion.Trim(),
            formulario.Categoria, precio, formulario.Retiro.Trim(), formulario.Foto, anterior?.Visible ?? true);

        if (anterior is null)
        {
            datos.Publicaciones.Add(publicacion);
        }
        else
        {
            datos.Publicaciones[datos.Publicaciones.IndexOf(anterior)] = publicacion;
        }

        return null;
    });

    public string? CambiarVisibilidad(int id, bool visible) => archivo.Modificar(datos =>
    {
        var indice = datos.Publicaciones.FindIndex(publicacion => publicacion.Id == id);
        if (indice < 0)
        {
            return "La publicación ya no existe.";
        }

        datos.Publicaciones[indice] = datos.Publicaciones[indice] with { Visible = visible };
        return null;
    });

    public (int Id, string? Error) Reservar(int publicacionId, PerfilDemo comprador)
    {
        var pedidoId = 0;
        var error = archivo.Modificar(datos =>
        {
            var publicacion = datos.Publicaciones.Find(item => item.Id == publicacionId && item.Visible);
            if (publicacion is null || datos.Pedidos.Any(pedido => pedido.PublicacionId == publicacionId))
            {
                return "Este lote ya no está disponible.";
            }

            pedidoId = datos.Pedidos.Select(pedido => pedido.Id).DefaultIfEmpty().Max() + 1;
            datos.Pedidos.Add(new Pedido(
                pedidoId, publicacion.Id, comprador.Id, publicacion.VendedorId,
                publicacion.Titulo, publicacion.Precio, publicacion.Retiro, EstadoPedido.Reservado));
            return null;
        });

        return (pedidoId, error);
    }

    public IReadOnlyList<Pedido> MisPedidos(PerfilDemo perfil) => archivo.Leer(datos =>
        datos.Pedidos.Where(pedido => Participa(pedido, perfil)).OrderByDescending(pedido => pedido.Id).ToList());

    public PedidoVista? BuscarPedido(int id, PerfilDemo perfil) => archivo.Leer(datos =>
    {
        var pedido = datos.Pedidos.Find(item => item.Id == id && Participa(item, perfil));
        if (pedido is null)
        {
            return null;
        }

        var contraparteId = perfil.Id == pedido.CompradorId ? pedido.VendedorId : pedido.CompradorId;
        var contraparte = PerfilDemo.Buscar(contraparteId)!;
        return new PedidoVista(
            pedido, contraparte, ObtenerReputacion(datos, contraparte.Id),
            datos.Valoraciones.Find(item => item.PedidoId == id && item.AutorId == perfil.Id),
            datos.Valoraciones.Find(item => item.PedidoId == id && item.DestinatarioId == perfil.Id));
    });

    public string? Entregar(int id, PerfilDemo vendedor) => archivo.Modificar(datos =>
    {
        var indice = datos.Pedidos.FindIndex(pedido => pedido.Id == id && pedido.VendedorId == vendedor.Id);
        if (indice < 0)
        {
            return "Este pedido no corresponde a tu perfil.";
        }

        if (datos.Pedidos[indice].Estado != EstadoPedido.Reservado)
        {
            return "El pedido ya se marcó como entregado.";
        }

        datos.Pedidos[indice] = datos.Pedidos[indice] with { Estado = EstadoPedido.Entregado };
        return null;
    });

    public string? Valorar(int id, PerfilDemo autor, int? sabor, int? fiabilidad) => archivo.Modificar(datos =>
    {
        var pedido = datos.Pedidos.Find(item => item.Id == id && Participa(item, autor));
        if (pedido?.Estado != EstadoPedido.Entregado)
        {
            return "La valoración se habilita después de la entrega.";
        }

        if (datos.Valoraciones.Any(valoracion => valoracion.PedidoId == id && valoracion.AutorId == autor.Id))
        {
            return "Ya calificaste este pedido.";
        }

        var esComprador = autor.Id == pedido.CompradorId;
        if (fiabilidad is not (>= 1 and <= 5) || (esComprador && sabor is not (>= 1 and <= 5)))
        {
            return "Selecciona una puntuación del 1 al 5 en cada campo.";
        }

        var destinatario = esComprador ? pedido.VendedorId : pedido.CompradorId;
        datos.Valoraciones.Add(new Valoracion(id, autor.Id, destinatario, esComprador ? sabor : null, fiabilidad.Value));
        return null;
    });

    private static bool Participa(Pedido pedido, PerfilDemo perfil) =>
        pedido.CompradorId == perfil.Id || pedido.VendedorId == perfil.Id;

    private static IEnumerable<OfertaVista> CargarOfertas(DatosMercado datos)
    {
        return datos.Publicaciones.OrderByDescending(publicacion => publicacion.Id).Select(publicacion =>
            new OfertaVista(
                publicacion,
                PerfilDemo.Buscar(publicacion.VendedorId)!,
                datos.Pedidos.Find(pedido => pedido.PublicacionId == publicacion.Id)?.Estado,
                ObtenerReputacion(datos, publicacion.VendedorId)));
    }

    private static Reputacion ObtenerReputacion(DatosMercado datos, int perfilId)
    {
        var recibidas = datos.Valoraciones.Where(valoracion => valoracion.DestinatarioId == perfilId).ToList();
        return new Reputacion(
            recibidas.Count,
            recibidas.Average(valoracion => (double?)valoracion.Sabor),
            recibidas.Average(valoracion => (double?)valoracion.Fiabilidad));
    }
}
