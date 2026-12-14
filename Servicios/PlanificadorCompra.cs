using MesaVecina.Models;

namespace MesaVecina.Servicios;

public class PlanificadorCompra(ArchivoMercado archivo, OptimizadorCompra optimizador,
    RecomendadorCompra recomendador, TimeProvider reloj)
{
    public VistaSimulacion Simular(ConsultaCompra consulta, int compradorId, CancellationToken cancelacion)
    {
        var ahora = reloj.GetUtcNow();
        var (ofertas, pedidos, valoraciones) = LeerInventario(ahora);
        var unidad = consulta.Unidad!.Value;
        var presupuesto = consulta.Presupuesto!.Value;
        var objetivo = consulta.Cantidad!.Value;
        var horario = consulta.Horario();
        var candidatas = ofertas.Where(oferta => consulta.AdmiteCategoria(oferta.Publicacion.Categoria))
            .Select(oferta => (Oferta: oferta, Motivo: MotivoExclusion(oferta, consulta, horario, ahora))).ToArray();
        var recomendadas = recomendador.Clasificar(candidatas.Where(item => item.Motivo is null).Select(item => item.Oferta),
            pedidos, valoraciones, compradorId, presupuesto, unidad, ahora);
        var vistas = candidatas.Select(item => CrearVista(item.Oferta, item.Motivo, unidad, presupuesto, recomendadas)).ToArray();
        var inventario = vistas.Where(oferta => oferta.Motivo is null).Select(oferta =>
            new LoteCompra(oferta.Id, oferta.Cantidad!.Value, oferta.Precio, oferta.Reputacion ?? 0, oferta.Puntuacion));
        var resultado = optimizador.Buscar(inventario, objetivo, presupuesto, consulta.Prioridad, cancelacion);
        return new(compradorId, resultado, vistas, recomendadas.Personalizado, recomendadas.Locales);
    }

    public ResultadoRecomendacion Recomendar(int compradorId, decimal? presupuesto)
    {
        var ahora = reloj.GetUtcNow();
        var (ofertas, pedidos, valoraciones) = LeerInventario(ahora);
        return recomendador.Clasificar(ofertas, pedidos, valoraciones, compradorId, presupuesto, null, ahora);
    }

    private (OfertaVista[], List<Pedido>, List<Valoracion>) LeerInventario(DateTimeOffset ahora) =>
        archivo.Leer(datos => (Mercado.CargarOfertas(datos, ahora).Where(oferta => oferta.Publicacion.Visible).ToArray(),
            datos.Pedidos, datos.Valoraciones));

    private static OfertaCompra CrearVista(OfertaVista oferta, string? motivo, UnidadAlimento unidad,
        decimal presupuesto, ResultadoRecomendacion recomendadas)
    {
        var publicacion = oferta.Publicacion;
        var cantidad = publicacion.CantidadEn(unidad);
        var medida = cantidad is null ? publicacion.Unidad : unidad;
        var total = cantidad ?? publicacion.Cantidad;
        var reputacion = recomendadas.Reputaciones.GetValueOrDefault(oferta.Local?.Id ?? 0);
        return new(publicacion.Id, publicacion.Revision, publicacion.Titulo, oferta.Local?.Id, oferta.Local?.Nombre,
            publicacion.Categoria.ToString(), total, medida?.ToString(), publicacion.Precio,
            total is > 0 ? publicacion.Precio / total.Value : null,
            reputacion is null ? null : RecomendadorCompra.Nivel(reputacion),
            oferta.EstadoTexto, publicacion.Precio <= presupuesto,
            motivo is null && publicacion.Precio <= presupuesto, motivo, publicacion.Retiro,
            recomendadas.Puntuaciones.GetValueOrDefault(publicacion.Id));
    }

    internal static string? MotivoExclusion(OfertaVista oferta, ConsultaCompra consulta,
        (DateTimeOffset Desde, DateTimeOffset Hasta)? horario, DateTimeOffset ahora)
    {
        if (!oferta.Disponible)
        {
            return "El lote ya no está disponible.";
        }
        var publicacion = oferta.Publicacion;
        if (publicacion.CantidadEn(consulta.Unidad!.Value) is not > 0 || !consulta.AdmiteCategoria(publicacion.Categoria))
        {
            return "Unidad o categoría incompatible.";
        }
        if (publicacion.RetiroProgramado is not { Valida: true } retiro || oferta.Local is null)
        {
            return "Faltan datos estructurados del retiro o del local.";
        }
        if (horario is { } ventana && (retiro.Desde >= ventana.Hasta || retiro.Hasta <= ventana.Desde ||
            ventana.Hasta <= ahora))
        {
            return "Retiro fuera del horario solicitado.";
        }
        if (publicacion.Precio <= 0 || publicacion.Precio != decimal.Round(publicacion.Precio, 2))
        {
            return "Precio no válido.";
        }
        return null;
    }
}
