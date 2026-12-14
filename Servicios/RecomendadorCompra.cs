using MesaVecina.Models;
using Microsoft.Extensions.Options;

namespace MesaVecina.Servicios;

public class PesosRecomendacion
{
    public decimal Reputacion { get; init; } = 30;
    public decimal Disponibilidad { get; init; } = 10;
    public decimal ValorPorUnidad { get; init; } = 20;
    public decimal Frecuencia { get; init; } = 16;
    public decimal Categoria { get; init; } = 12;
    public decimal Valoraciones { get; init; } = 10;
    public decimal Recencia { get; init; } = 8;
    public decimal PrecioHabitual { get; init; } = 8;

    public bool Validos() => new[] { Reputacion, Disponibilidad, ValorPorUnidad, Frecuencia,
        Categoria, Valoraciones, Recencia, PrecioHabitual }.All(peso => peso is >= 0 and <= 100) &&
        Reputacion + Disponibilidad + ValorPorUnidad > 0;
}

public class RecomendadorCompra(IOptions<PesosRecomendacion> configuracion)
{
    private readonly PesosRecomendacion pesos = configuracion.Value;

    public ResultadoRecomendacion Clasificar(IEnumerable<OfertaVista> inventario, IReadOnlyList<Pedido> pedidos,
        IReadOnlyList<Valoracion> valoraciones, int compradorId, decimal? presupuesto, UnidadAlimento? unidad,
        DateTimeOffset ahora)
    {
        var entregados = pedidos.Where(pedido => pedido.Estado == EstadoPedido.Entregado).ToArray();
        var historial = entregados.Where(pedido => pedido.CompradorId == compradorId).ToArray();
        var personales = historial.Length >= 2;
        var visitas = historial.ToLookup(pedido => pedido.LocalId);
        var categorias = historial.Where(pedido => pedido.Categoria.HasValue).ToLookup(pedido => pedido.Categoria);
        var cantidadConCategoria = categorias.Sum(grupo => grupo.Count());
        var calificaciones = valoraciones.ToLookup(valoracion => valoracion.PedidoId);
        var reputaciones = entregados.Where(pedido => pedido.LocalId is not null)
            .GroupBy(pedido => pedido.LocalId!.Value)
            .ToDictionary(grupo => grupo.Key, grupo => Mercado.ObtenerReputacion(grupo.SelectMany(pedido =>
                calificaciones[pedido.Id].Where(valoracion => valoracion.AutorId == pedido.CompradorId &&
                    valoracion.DestinatarioId == pedido.VendedorId))));
        var ofertas = inventario.Where(oferta => oferta.Disponible && oferta.Local is not null &&
            oferta.Publicacion.Precio > 0).ToArray();
        var compatibles = ofertas.Where(oferta => presupuesto is null || oferta.Publicacion.Precio <= presupuesto).ToArray();

        var medianas = compatibles.Where(oferta => PrecioEnUnidad(oferta.Publicacion, unidad) is not null)
            .GroupBy(oferta => ClavePrecio(oferta.Publicacion, unidad))
            .ToDictionary(grupo => grupo.Key, grupo => Mediana(grupo.Select(oferta =>
                PrecioEnUnidad(oferta.Publicacion, unidad)!.Value)));
        var habituales = historial.Where(pedido => pedido.Unidad is not null && pedido.Cantidad is > 0 && pedido.Categoria is not null &&
                pedido.PrecioAcordado > 0)
            .GroupBy(pedido => (LocalId: pedido.LocalId, Categoria: pedido.Categoria!.Value, Unidad: pedido.Unidad!.Value))
            .ToDictionary(grupo => grupo.Key, grupo => Mediana(grupo.Select(pedido => pedido.PrecioAcordado / pedido.Cantidad!.Value)));
        var disponibilidad = ofertas.ToLookup(oferta => oferta.Local!.Id);
        var puntuaciones = new Dictionary<int, decimal>();
        var ranking = new List<RecomendacionLocal>();
        foreach (var grupo in compatibles.GroupBy(oferta => oferta.Local!))
        {
            var local = grupo.Key;
            var reputacion = reputaciones.GetValueOrDefault(local.Id, new Reputacion(0, null, null));
            var anteriores = visitas[local.Id].ToArray();
            var notas = anteriores.SelectMany(pedido => calificaciones[pedido.Id]
                .Where(nota => nota.AutorId == compradorId)).ToArray();
            var ultima = anteriores.Max(pedido => pedido.FechaPedido);
            var actual = disponibilidad[local.Id].Count();
            var resultados = grupo.Select(oferta =>
            {
                var publicacion = oferta.Publicacion;
                var precio = PrecioEnUnidad(publicacion, unidad);
                var mediana = medianas.GetValueOrDefault(ClavePrecio(publicacion, unidad));
                var habitual = publicacion.Unidad is { } medida
                    ? habituales.GetValueOrDefault((local.Id, publicacion.Categoria, medida)) : 0;
                var categoria = categorias[publicacion.Categoria].Count();
                var factores = new List<(decimal Peso, decimal Valor, string? Motivo)>
                {
                    (pesos.Reputacion, reputacion.Cantidad > 0 ? Nivel(reputacion) / 5m : 0,
                        reputacion.Cantidad > 0 ? $"Reputación del local {Nivel(reputacion):0.0}/5" : null),
                    (pesos.Disponibilidad, actual / (actual + 2m), $"{actual} lotes disponibles con estos filtros")
                };
                if (precio is > 0 && mediana > 0)
                {
                    factores.Add((pesos.ValorPorUnidad, mediana / (mediana + precio.Value),
                        precio <= mediana ? "Precio por unidad competitivo en su categoría" : null));
                }
                if (personales)
                {
                    factores.Add((pesos.Frecuencia, (decimal)anteriores.Length / historial.Length,
                        anteriores.Length > 0 ? $"{anteriores.Length} pedidos entregados en este local" : null));
                    if (cantidadConCategoria >= 2)
                    {
                        factores.Add((pesos.Categoria, (decimal)categoria / cantidadConCategoria,
                            categoria >= 2 ? $"Has comprado varias veces en la categoría {publicacion.Categoria}" : null));
                    }
                    if (notas.Length > 0)
                    {
                        var nota = notas.Average(item => ((item.Sabor ?? item.Fiabilidad) + item.Fiabilidad) / 2m);
                        factores.Add((pesos.Valoraciones, nota / 5, $"Tu valoración promedio es {nota:0.0}/5"));
                    }
                    if (ultima is { } fecha)
                    {
                        var dias = (decimal)Math.Max(0, (ahora - fecha).TotalDays);
                        factores.Add((pesos.Recencia, 1 / (1 + dias / 90), dias <= 90 ? "Compra reciente en el local" : null));
                    }
                    if (habitual > 0 && publicacion.PrecioUnitario is { } unitario)
                    {
                        factores.Add((pesos.PrecioHabitual, habitual / (habitual + unitario),
                            unitario <= habitual ? "Precio por unidad dentro de tu rango habitual" : null));
                    }
                }
                var pesoTotal = factores.Sum(factor => factor.Peso);
                var puntuacion = pesoTotal == 0 ? 0 : 100 * factores.Sum(factor => factor.Peso * factor.Valor) / pesoTotal;
                puntuaciones[publicacion.Id] = puntuacion;
                var motivos = factores.Where(factor => factor.Peso > 0 && factor.Motivo is not null)
                    .OrderByDescending(factor => factor.Peso * factor.Valor).Take(3).Select(factor => factor.Motivo!).ToList();
                if (presupuesto is not null)
                {
                    motivos.Add("Precio compatible con el presupuesto");
                }
                return (Puntuacion: puntuacion, Motivos: motivos);
            }).ToArray();

            var mejor = resultados.MaxBy(item => item.Puntuacion);
            ranking.Add(new(local.Id, local.Nombre, anteriores.Length, reputacion,
                grupo.Average(oferta => oferta.Publicacion.Precio), mejor.Puntuacion, mejor.Motivos,
                disponibilidad[local.Id].Select(oferta => new LoteRecomendado(oferta.Publicacion.Id,
                    oferta.Publicacion.Titulo, presupuesto is null || oferta.Publicacion.Precio <= presupuesto))
                    .OrderByDescending(lote => lote.Compatible).ThenBy(lote => lote.Nombre).ThenBy(lote => lote.Id).ToArray(),
                grupo.Count()));
        }
        return new(personales, ranking.OrderByDescending(local => local.Puntuacion)
            .ThenByDescending(local => Nivel(local.Reputacion)).ThenBy(local => local.Nombre, StringComparer.Ordinal)
            .ThenBy(local => local.LocalId).ToArray(), puntuaciones, reputaciones);
    }

    public static decimal Nivel(Reputacion reputacion) => reputacion.Fiabilidad is { } fiabilidad
        ? ((decimal)(reputacion.Sabor ?? fiabilidad) + (decimal)fiabilidad) / 2 : 0;

    private static (CategoriaComida, UnidadAlimento?) ClavePrecio(Publicacion oferta, UnidadAlimento? unidad) =>
        (oferta.Categoria, unidad ?? oferta.Unidad);

    private static decimal? PrecioEnUnidad(Publicacion oferta, UnidadAlimento? unidad) => unidad is { } medida
        ? oferta.CantidadEn(medida) is > 0 and var cantidad ? oferta.Precio / cantidad : null
        : oferta.PrecioUnitario;

    private static decimal Mediana(IEnumerable<decimal> precios)
    {
        var ordenados = precios.Order().ToArray();
        return (ordenados[(ordenados.Length - 1) / 2] + ordenados[ordenados.Length / 2]) / 2;
    }
}
