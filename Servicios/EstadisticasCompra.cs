using System.Globalization;
using MesaVecina.Models;

namespace MesaVecina.Servicios;

public class EstadisticasCompra(Mercado mercado)
{
    public EstadisticasVista Calcular(PerfilDemo comprador, DateOnly? desde, DateOnly? hasta, decimal? presupuesto)
    {
        var entregados = mercado.MisPedidos(comprador).Where(pedido => pedido.Estado == EstadoPedido.Entregado).ToArray();
        var seleccion = entregados.Where(pedido => DentroDelPeriodo(pedido, desde, hasta)).ToArray();
        var completos = seleccion.Where(pedido => pedido.Cantidad is > 0 && pedido.Unidad is not null).ToArray();
        var meses = seleccion.Where(pedido => pedido.FechaPedido.HasValue)
            .GroupBy(Mes).OrderBy(grupo => grupo.Key)
            .Select(grupo => new GastoAgrupado(grupo.Key, grupo.Count(), grupo.Sum(pedido => pedido.PrecioAcordado))).ToArray();
        var cantidades = completos.GroupBy(pedido => pedido.Unidad!.Value).OrderBy(grupo => grupo.Key)
            .Select(grupo => new CantidadComprada(grupo.Key, grupo.Sum(pedido => (long)pedido.Cantidad!.Value),
                PrecioMedio(grupo))).ToArray();
        var locales = AgruparGasto(seleccion, pedido => pedido.LocalNombre ?? "Sin local histórico");
        var categorias = AgruparGasto(seleccion, pedido => pedido.Categoria?.ToString() ?? "Sin categoría histórica");
        var comparables = completos.Where(pedido => pedido.Categoria.HasValue)
            .GroupBy(pedido => (Alimento: pedido.Titulo.Trim().ToUpperInvariant(),
                Categoria: pedido.Categoria!.Value, Unidad: pedido.Unidad!.Value)).ToArray();
        var precios = comparables.SelectMany(grupo => grupo.Where(pedido => pedido.FechaPedido.HasValue)
            .GroupBy(Mes).Select(mes => new PrecioMensual(grupo.First().Titulo, grupo.Key.Categoria, grupo.Key.Unidad,
                mes.Key, mes.Count(), PrecioMedio(mes)))).OrderBy(item => item.Alimento).ThenBy(item => item.Mes).ToArray();
        var diferencias = comparables.Select(grupo =>
        {
            var medias = grupo.Where(pedido => pedido.LocalId.HasValue && pedido.LocalNombre is not null)
                .GroupBy(pedido => pedido.LocalId).Select(local => (Local: local.First().LocalNombre!, Precio: PrecioMedio(local)))
                .OrderBy(item => item.Precio).ThenBy(item => item.Local).ToArray();
            return medias.Length < 2 ? null : new DiferenciaPrecio(grupo.First().Titulo,
                grupo.Key.Categoria, grupo.Key.Unidad, medias[0].Local, medias[^1].Local, medias[0].Precio, medias[^1].Precio);
        }).OfType<DiferenciaPrecio>().OrderByDescending(item => item.Diferencia).ToArray();

        return new(seleccion.Length, seleccion.Sum(pedido => pedido.PrecioAcordado),
            entregados.Count(pedido => !pedido.FechaPedido.HasValue), seleccion.Length - completos.Length,
            desde, hasta, presupuesto, meses, cantidades, locales, categorias, precios, diferencias);
    }

    private static bool DentroDelPeriodo(Pedido pedido, DateOnly? desde, DateOnly? hasta) =>
        (desde is null && hasta is null) ||
        (pedido.FechaPedido is { } fecha && (desde is null || Dia(fecha) >= desde) && (hasta is null || Dia(fecha) <= hasta));

    private static DateOnly Dia(DateTimeOffset fecha) =>
        DateOnly.FromDateTime(fecha.ToOffset(VentanaRetiro.HoraEcuador).DateTime);

    private static string Mes(Pedido pedido) => Dia(pedido.FechaPedido!.Value).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    private static decimal PrecioMedio(IEnumerable<Pedido> pedidos) =>
        pedidos.Sum(pedido => pedido.PrecioAcordado) / pedidos.Sum(pedido => (long)pedido.Cantidad!.Value);

    private static GastoAgrupado[] AgruparGasto(IEnumerable<Pedido> pedidos, Func<Pedido, string> clave) => pedidos
        .GroupBy(clave).Select(grupo => new GastoAgrupado(grupo.Key, grupo.Count(), grupo.Sum(pedido => pedido.PrecioAcordado)))
        .OrderByDescending(grupo => grupo.Pedidos).ThenByDescending(grupo => grupo.Gasto).ThenBy(grupo => grupo.Nombre).ToArray();
}
