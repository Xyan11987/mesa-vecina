namespace MesaVecina.Models;

public record RecomendacionLocal(int LocalId, string Nombre, int PedidosAnteriores, Reputacion Reputacion,
    decimal PrecioPromedio, decimal Puntuacion, IReadOnlyList<string> Motivos,
    int[] LotesDisponibles, int LotesCompatibles);

public record ResultadoRecomendacion(bool Personalizado, IReadOnlyList<RecomendacionLocal> Locales,
    IReadOnlyDictionary<int, decimal> Puntuaciones, IReadOnlyDictionary<int, Reputacion> Reputaciones);

public record PreferenciasCompra(int CompradorId, UnidadAlimento Unidad, CategoriaComida[] Categorias,
    PrioridadCompra Prioridad);
