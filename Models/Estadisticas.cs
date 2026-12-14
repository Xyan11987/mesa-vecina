namespace MesaVecina.Models;

public record GastoAgrupado(string Nombre, int Pedidos, decimal Gasto);
public record CantidadComprada(UnidadAlimento Unidad, long Cantidad, decimal PrecioMedio);
public record PrecioMensual(string Alimento, CategoriaComida Categoria, UnidadAlimento Unidad, string Mes,
    int Pedidos, decimal PrecioMedio);
public record DiferenciaPrecio(string Alimento, CategoriaComida Categoria, UnidadAlimento Unidad,
    string LocalEconomico, string LocalCostoso, decimal PrecioEconomico, decimal PrecioCostoso)
{
    public decimal Diferencia => PrecioCostoso - PrecioEconomico;
}

public record EstadisticasVista(int Pedidos, decimal Gasto, int SinFecha, int SinCantidad, DateOnly? Desde,
    DateOnly? Hasta, decimal? Presupuesto, IReadOnlyList<GastoAgrupado> Meses, IReadOnlyList<CantidadComprada> Cantidades,
    IReadOnlyList<GastoAgrupado> Locales, IReadOnlyList<GastoAgrupado> Categorias,
    IReadOnlyList<PrecioMensual> Precios, IReadOnlyList<DiferenciaPrecio> Diferencias);
