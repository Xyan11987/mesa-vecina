using MesaVecina.Models;

namespace MesaVecina.Servicios;

public class Mercado(ArchivoMercado archivo, TimeProvider reloj)
{
    public IReadOnlyList<Establecimiento> Locales() => archivo.Leer(datos => datos.Locales
        .OrderBy(local => local.Nombre).ThenBy(local => local.Id).ToList());

    public bool EsDemostracion() => archivo.Leer(datos => datos.EsDemostracion);

    public IReadOnlyList<LocalVista> Directorio() => archivo.Leer(datos =>
    {
        var ofertas = CargarOfertas(datos, reloj.GetUtcNow()).Where(oferta => oferta.Disponible)
            .ToLookup(oferta => oferta.Local?.Id);
        return datos.Locales.OrderBy(local => local.Nombre).Select(local => new LocalVista(local,
            PerfilDemo.Buscar(local.VendedorId)!, ofertas[local.Id].ToArray())).ToArray();
    });

    public string? CrearLocal(LocalFormulario formulario) => archivo.Modificar(datos =>
    {
        var nombre = formulario.Nombre.Trim();
        if (PerfilDemo.Buscar(formulario.VendedorId)?.Rol != RolDemo.Vendedor || nombre.Length == 0)
        {
            return "Indica un nombre y un perfil vendedor.";
        }
        if (datos.Locales.Any(local => local.VendedorId == formulario.VendedorId &&
            string.Equals(local.Nombre, nombre, StringComparison.OrdinalIgnoreCase)))
        {
            return "Ese vendedor ya tiene un establecimiento con el mismo nombre.";
        }
        var siguiente = datos.Locales.Select(local => local.Id).DefaultIfEmpty().Max() + 1;
        datos.Locales.Add(new(siguiente, nombre, formulario.VendedorId));
        return null;
    });

    public IReadOnlyList<OfertaVista> Catalogo(CategoriaComida? categoria) => archivo.Leer(datos =>
        CargarOfertas(datos, reloj.GetUtcNow())
            .Where(oferta => oferta.Publicacion.Visible && oferta.Estado != EstadoPedido.Entregado)
            .Where(oferta => categoria is null || oferta.Publicacion.Categoria == categoria)
            .ToList());

    public IReadOnlyList<OfertaVista> Administracion() =>
        archivo.Leer(datos => CargarOfertas(datos, reloj.GetUtcNow()).ToList());

    public OfertaVista? BuscarOferta(int id) =>
        archivo.Leer(datos => CargarOfertas(datos, reloj.GetUtcNow()).FirstOrDefault(oferta => oferta.Publicacion.Id == id));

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

        var local = datos.Locales.Find(item => item.Id == formulario.LocalId && item.VendedorId == vendedorId);
        if (local is null)
        {
            return "Elige un establecimiento que corresponda al vendedor.";
        }

        if (formulario.Precio is not decimal precio || precio != decimal.Round(precio, 2))
        {
            return "Escribe un precio con hasta dos decimales.";
        }

        if (formulario.Cantidad is not > 0 || formulario.Unidad is not { } unidad ||
            (unidad == UnidadAlimento.Racion && formulario.Raciones is int raciones && raciones != formulario.Cantidad))
        {
            return "Indica la cantidad y unidad del lote. Si usas raciones, ambos campos deben coincidir.";
        }

        if (formulario.Dia is not { } dia || formulario.Desde is not { } desde || formulario.Hasta is not { } hasta)
        {
            return "Indica el día y el horario de retiro.";
        }
        var retiro = VentanaRetiro.Crear(formulario.Direccion, dia, desde, hasta);
        var ahora = reloj.GetUtcNow();
        if (!retiro.Valida || (anterior is null && retiro.Hasta <= ahora))
        {
            return "El retiro debe tener una dirección y terminar después de la hora de inicio. Al publicar, debe estar vigente.";
        }

        var publicacionId = id ?? (datos.Publicaciones.Select(item => item.Id).DefaultIfEmpty().Max() + 1);
        var publicacion = new Publicacion(
            publicacionId, vendedorId, formulario.Titulo.Trim(), formulario.Descripcion.Trim(),
            formulario.Categoria, precio, retiro.Descripcion, formulario.Foto, anterior?.Visible ?? true)
        {
            LocalId = local.Id,
            Revision = (anterior?.Revision ?? 0) + 1,
            Cantidad = formulario.Cantidad,
            Unidad = unidad,
            Raciones = unidad == UnidadAlimento.Racion ? formulario.Cantidad : formulario.Raciones,
            RetiroProgramado = retiro,
            PublicadaEn = anterior is null ? ahora : anterior.PublicadaEn
        };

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
        if (comprador.Rol != RolDemo.Comprador)
        {
            return (0, "Esta operación requiere un perfil comprador.");
        }
        var pedidoId = 0;
        var error = archivo.Modificar(datos =>
        {
            var publicacion = datos.Publicaciones.Find(item => item.Id == publicacionId && item.Visible);
            var ahora = reloj.GetUtcNow();
            if (publicacion is null || RetiroVencido(publicacion, ahora) ||
                datos.Pedidos.Any(pedido => pedido.PublicacionId == publicacionId))
            {
                return "Este lote ya no está disponible.";
            }

            pedidoId = datos.Pedidos.Select(pedido => pedido.Id).DefaultIfEmpty().Max() + 1;
            var local = datos.Locales.Find(item => item.Id == publicacion.LocalId);
            datos.Pedidos.Add(Pedido.Reservar(pedidoId, publicacion, local, comprador.Id, ahora));
            return null;
        });

        return (pedidoId, error);
    }

    public IReadOnlyList<Pedido> MisPedidos(PerfilDemo perfil) => archivo.Leer(datos =>
        datos.Pedidos.Where(pedido => Participa(pedido, perfil)).OrderByDescending(pedido => pedido.Id).ToList());

    public ResultadoConfirmacion ConfirmarCompra(ConfirmacionCompra confirmacion, PerfilDemo comprador)
    {
        if (comprador.Rol != RolDemo.Comprador || comprador.Id != confirmacion.CompradorId)
        {
            return new([], "El perfil cambió. Vuelve a simular la compra con tu perfil actual.");
        }
        var lotes = confirmacion.Lotes!;
        if (lotes.Length == 0 || lotes.Select(lote => lote.Id).Distinct().Count() != lotes.Length)
        {
            return new([], "Selecciona al menos un lote y usa cada lote una sola vez.");
        }

        var consulta = confirmacion.Consulta!;
        var creados = new List<int>();
        var error = archivo.Modificar(datos =>
        {
            var ahora = reloj.GetUtcNow();
            var ofertas = CargarOfertas(datos, ahora).ToDictionary(oferta => oferta.Publicacion.Id);
            var seleccion = new List<OfertaVista>();
            var horario = consulta.Horario();
            foreach (var lote in lotes)
            {
                if (!ofertas.TryGetValue(lote.Id, out var oferta) ||
                    PlanificadorCompra.MotivoExclusion(oferta, consulta, horario, ahora) is not null ||
                    oferta.Publicacion.Precio != lote.Precio || oferta.Publicacion.Revision != lote.Revision)
                {
                    return $"El lote #{lote.Id} cambió o dejó de estar disponible. Actualiza la simulación.";
                }
                seleccion.Add(oferta);
            }
            var cantidad = seleccion.Sum(oferta => (long)oferta.Publicacion.CantidadEn(consulta.Unidad!.Value)!.Value);
            if (cantidad < consulta.Cantidad || seleccion.Sum(oferta => oferta.Publicacion.Precio) > consulta.Presupuesto)
            {
                return "El escenario debe cubrir la cantidad solicitada dentro del presupuesto.";
            }

            var siguiente = datos.Pedidos.Select(pedido => pedido.Id).DefaultIfEmpty().Max() + 1;
            foreach (var oferta in seleccion)
            {
                datos.Pedidos.Add(Pedido.Reservar(siguiente, oferta.Publicacion, oferta.Local, comprador.Id, ahora));
                creados.Add(siguiente++);
            }
            return null;
        });
        return new(creados, error);
    }

    public PreferenciasCompra? Preferencias(int compradorId) =>
        archivo.Leer(datos => datos.Preferencias.Find(item => item.CompradorId == compradorId));

    public string? GuardarPreferencias(int compradorId, ConsultaCompra consulta) => archivo.Modificar(datos =>
    {
        datos.Preferencias.RemoveAll(item => item.CompradorId == compradorId);
        var categorias = consulta.Categorias?.Where(consulta.AdmiteCategoria).Distinct().ToArray() ?? [];
        datos.Preferencias.Add(new(compradorId, consulta.Unidad!.Value, categorias, consulta.Prioridad));
        return null;
    });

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

        datos.Pedidos[indice] = datos.Pedidos[indice] with
        {
            Estado = EstadoPedido.Entregado, FechaEntrega = reloj.GetUtcNow()
        };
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

    internal static bool RetiroVencido(Publicacion oferta, DateTimeOffset ahora) =>
        oferta.RetiroProgramado is { } retiro && (!retiro.Valida || retiro.Hasta <= ahora);

    internal static IEnumerable<OfertaVista> CargarOfertas(DatosMercado datos, DateTimeOffset ahora)
    {
        var pedidos = datos.Pedidos.ToLookup(pedido => pedido.PublicacionId);
        var locales = datos.Locales.ToDictionary(local => local.Id);
        var valoraciones = datos.Valoraciones.ToLookup(valoracion => valoracion.DestinatarioId);
        return datos.Publicaciones.OrderByDescending(publicacion => publicacion.Id).Select(publicacion =>
            new OfertaVista(
                publicacion,
                PerfilDemo.Buscar(publicacion.VendedorId)!,
                pedidos[publicacion.Id].FirstOrDefault()?.Estado,
                ObtenerReputacion(valoraciones[publicacion.VendedorId]),
                locales.GetValueOrDefault(publicacion.LocalId ?? 0),
                RetiroVencido(publicacion, ahora)));
    }

    private static Reputacion ObtenerReputacion(DatosMercado datos, int perfilId) =>
        ObtenerReputacion(datos.Valoraciones.Where(valoracion => valoracion.DestinatarioId == perfilId));

    internal static Reputacion ObtenerReputacion(IEnumerable<Valoracion> valoraciones)
    {
        var recibidas = valoraciones.ToList();
        return new Reputacion(
            recibidas.Count,
            recibidas.Average(valoracion => (double?)valoracion.Sabor),
            recibidas.Average(valoracion => (double?)valoracion.Fiabilidad));
    }
}
