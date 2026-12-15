using System.ComponentModel.DataAnnotations;

namespace MesaVecina.Models;

public enum PrioridadCompra
{
    Equilibrio,
    Precio,
    Reputacion,
    Excedente,
    Presupuesto
}

public class ConsultaCompra : IValidatableObject
{
    [Required, Range(1, 50000)]
    public int? Cantidad { get; init; }

    [Required, Range(typeof(decimal), "0.01", "99999.99")]
    public decimal? Presupuesto { get; init; }

    [Required, EnumDataType(typeof(UnidadAlimento))]
    public UnidadAlimento? Unidad { get; init; }

    public CategoriaComida[]? Categorias { get; init; }

    [EnumDataType(typeof(PrioridadCompra))]
    public PrioridadCompra Prioridad { get; init; }
    public DateOnly? Dia { get; init; }
    public TimeOnly? Desde { get; init; }
    public TimeOnly? Hasta { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Presupuesto is decimal precio && precio != decimal.Round(precio, 2))
        {
            yield return new("Usa hasta dos decimales para el presupuesto.", [nameof(Presupuesto)]);
        }
        if (Categorias is { } categorias && (categorias.Length > Enum.GetValues<CategoriaComida>().Length ||
            categorias.Any(categoria => !Enum.IsDefined(categoria))))
        {
            yield return new("Elige categorías válidas.", [nameof(Categorias)]);
        }
        if ((Desde is not null || Hasta is not null) &&
            (Dia is null || Desde is null || Hasta is null || Desde >= Hasta))
        {
            yield return new("Indica el día y un horario de retiro con inicio anterior al fin.", [nameof(Desde)]);
        }
        if (Dia is { Year: < 2000 or > 2100 })
        {
            yield return new("El día de retiro debe estar entre los años 2000 y 2100.", [nameof(Dia)]);
        }
    }

    public (DateTimeOffset Desde, DateTimeOffset Hasta)? Horario()
    {
        if (Dia is not { } dia)
        {
            return null;
        }
        return (new(dia.ToDateTime(Desde ?? TimeOnly.MinValue), VentanaRetiro.HoraEcuador),
            new(dia.ToDateTime(Hasta ?? TimeOnly.MaxValue), VentanaRetiro.HoraEcuador));
    }

    public bool AdmiteCategoria(CategoriaComida categoria)
    {
        if (Categorias?.Contains(CategoriaComida.Saludable) == true)
        {
            return categoria == CategoriaComida.Saludable;
        }

        return Categorias is not { Length: > 0 } || Categorias.Contains(categoria);
    }
}

public record LoteCompra(int Id, int Cantidad, decimal Precio, decimal Reputacion, decimal Puntuacion);

public record EscenarioCompra(
    string Nombre, int[] Lotes, int Cantidad, decimal Coste, decimal Saldo, int Faltante, int Excedente,
    decimal Cobertura, decimal? PrecioUnitario, decimal PresupuestoUtilizado, decimal Reputacion, decimal Puntuacion,
    bool Viable);

public record ResultadoOptimizacion(
    IReadOnlyList<EscenarioCompra> Individuales,
    IReadOnlyList<EscenarioCompra> Combinaciones,
    IReadOnlyList<EscenarioCompra> Escenarios,
    EscenarioCompra? Parcial,
    long CantidadDisponible,
    decimal? PresupuestoAdicional,
    bool BusquedaCompleta);

public record OfertaCompra(int Id, long Revision, string Nombre, int? LocalId, string? Local,
    string Categoria, int? Cantidad, string? Unidad, decimal Precio, decimal? PrecioUnitario,
    decimal? Reputacion, string Disponibilidad, bool AjustaPresupuesto, bool Elegible, string? Motivo,
    string Retiro, decimal Puntuacion);

public record VistaSimulacion(int CompradorId, ResultadoOptimizacion Resultado, IReadOnlyList<OfertaCompra> Ofertas,
    bool Personalizado, IReadOnlyList<RecomendacionLocal> Locales);

public record LoteConfirmado(int Id, decimal Precio, long Revision);

public record ConfirmacionCompra([Required] ConsultaCompra? Consulta,
    [Required, MinLength(1)] LoteConfirmado[]? Lotes, int CompradorId);

public record ResultadoConfirmacion(IReadOnlyList<int> Pedidos, string? Error);
