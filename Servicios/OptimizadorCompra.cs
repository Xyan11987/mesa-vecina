using MesaVecina.Models;

namespace MesaVecina.Servicios;

public class OptimizadorCompra
{
    private const int LimiteEstados = 45_000;
    private const int LimiteTransiciones = 450_000;

    private sealed record Seleccion(Seleccion? Anterior, LoteCompra? Lote, int Cantidad, long Centavos,
        decimal ReputacionAcumulada, decimal PuntuacionAcumulada)
    {
        public decimal Reputacion => Cantidad == 0 ? 0 : ReputacionAcumulada / Cantidad;
        public decimal Puntuacion => Cantidad == 0 ? 0 : PuntuacionAcumulada / Cantidad;

        public Seleccion Agregar(LoteCompra lote, long centavos) => new(this, lote,
            Cantidad + lote.Cantidad, Centavos + centavos,
            ReputacionAcumulada + lote.Reputacion * lote.Cantidad,
            PuntuacionAcumulada + lote.Puntuacion * lote.Cantidad);

        public int[] Identificadores()
        {
            var ids = new List<int>();
            for (var estado = this; estado.Lote is { } lote; estado = estado.Anterior!)
            {
                ids.Add(lote.Id);
            }
            ids.Sort();
            return ids.ToArray();
        }
    }

    private sealed record Estado(Seleccion PorReputacion, Seleccion PorPuntuacion);
    private static readonly Seleccion Vacia = new(null, null, 0, 0, 0, 0);

    public ResultadoOptimizacion Buscar(IEnumerable<LoteCompra> inventario, int objetivo, decimal presupuesto,
        PrioridadCompra prioridad = PrioridadCompra.Equilibrio, CancellationToken cancelacion = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(objetivo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(presupuesto);
        var lotes = inventario.Where(lote => lote.Cantidad > 0 && lote.Precio > 0 &&
            lote.Precio == decimal.Round(lote.Precio, 2)).DistinctBy(lote => lote.Id).OrderBy(lote => lote.Id).ToArray();
        var centavos = EnCentavos(presupuesto);
        var stock = lotes.Sum(lote => (long)lote.Cantidad);
        var individuales = lotes.Where(lote => lote.Cantidad >= objetivo && lote.Precio <= presupuesto)
            .OrderBy(lote => lote.Precio).ThenBy(lote => lote.Cantidad).Select(lote =>
                Resumir("Lote individual", [lote], objetivo, presupuesto)).ToArray();

        var (estados, completa) = BuscarPorCantidadYCoste(lotes, centavos, cancelacion);
        var soluciones = estados.SelectMany(estado => new[] { estado.PorReputacion, estado.PorPuntuacion })
            .Where(estado => estado.Cantidad >= objetivo).ToList();
        Seleccion? parcial = null;
        decimal? adicional = null;
        if (!completa || soluciones.Count == 0)
        {
            var costes = MenoresCostes(lotes, (int)Math.Min(stock, objetivo), cancelacion);
            var minimo = stock >= objetivo ? costes[objetivo] : null;
            if (minimo is not null && minimo.Centavos <= centavos)
            {
                soluciones.Add(minimo);
                soluciones.AddRange(new[]
                {
                    Voraz(lotes.OrderByDescending(lote => lote.Reputacion), centavos, objetivo),
                    Voraz(lotes.OrderByDescending(lote => lote.Puntuacion), centavos, objetivo),
                    Voraz(lotes.OrderBy(lote => lote.Precio / lote.Cantidad), centavos, objetivo)
                }.Where(estado => estado.Cantidad >= objetivo));
            }
            else
            {
                if (minimo is not null)
                {
                    adicional = minimo.Centavos / 100m - presupuesto;
                }
                parcial = costes.Last(estado => estado is not null && estado.Centavos <= centavos);
            }
        }

        var porPrecio = soluciones.MinBy(item => (item.Centavos, item.Cantidad, -item.Reputacion));
        var porReputacion = soluciones.MinBy(item => (-item.Reputacion, item.Centavos, item.Cantidad));
        var porExcedente = soluciones.MinBy(item => (item.Cantidad, item.Centavos, -item.Reputacion));
        var porPresupuesto = soluciones.MinBy(item => (-item.Centavos, item.Cantidad, -item.Reputacion));
        var equilibrio = soluciones.MinBy(item => (-
            (0.5m * item.Puntuacion / 100m + 0.3m * (1 - item.Centavos / (decimal)centavos) +
             0.2m * objetivo / item.Cantidad), item.Centavos, item.Cantidad));
        var criterios = new (PrioridadCompra Prioridad, string Nombre, Seleccion? Seleccion)[]
        {
            (PrioridadCompra.Precio, "Menor precio", porPrecio),
            (PrioridadCompra.Reputacion, "Mejor reputación", porReputacion),
            (PrioridadCompra.Excedente, "Menor excedente", porExcedente),
            (PrioridadCompra.Presupuesto, "Mayor uso del presupuesto", porPresupuesto),
            (PrioridadCompra.Equilibrio, "Mejor equilibrio", equilibrio)
        };
        var ofertas = lotes.ToDictionary(lote => lote.Id);
        EscenarioCompra Convertir(string nombre, Seleccion seleccion) =>
            Resumir(nombre, seleccion.Identificadores().Select(id => ofertas[id]), objetivo, presupuesto);
        var multiples = soluciones.Where(item => item.Anterior?.Lote is not null).ToArray();
        var combinaciones = new[]
        {
            ("Combinación económica", multiples.MinBy(item => (item.Centavos, item.Cantidad, -item.Reputacion))),
            ("Combinación con mejor reputación", multiples.MinBy(item => (-item.Reputacion, item.Centavos, item.Cantidad))),
            ("Combinación con menor excedente", multiples.MinBy(item => (item.Cantidad, item.Centavos, -item.Reputacion)))
        }.Where(item => item.Item2 is not null).Select(item => Convertir(item.Item1, item.Item2!))
            .DistinctBy(item => string.Join(",", item.Lotes)).ToArray();
        return new(individuales, combinaciones, criterios.OrderByDescending(item => item.Prioridad == prioridad)
            .Where(item => item.Seleccion is not null)
            .Select(item => Convertir(item.Nombre, item.Seleccion!)).ToArray(),
            parcial is { Cantidad: > 0 } ? Convertir("Mayor cobertura dentro del presupuesto", parcial) : null,
            stock, adicional, completa);
    }

    public static EscenarioCompra Resumir(string nombre, IEnumerable<LoteCompra> seleccion, int objetivo,
        decimal presupuesto)
    {
        var lotes = seleccion.ToArray();
        var cantidad = lotes.Sum(lote => lote.Cantidad);
        var coste = lotes.Sum(lote => lote.Precio);
        return new(nombre, lotes.Select(lote => lote.Id).ToArray(), cantidad, coste, presupuesto - coste,
            Math.Max(0, objetivo - cantidad), Math.Max(0, cantidad - objetivo), 100m * cantidad / objetivo,
            cantidad == 0 ? null : coste / cantidad, 100m * coste / presupuesto,
            cantidad == 0 ? 0 : lotes.Sum(lote => lote.Reputacion * lote.Cantidad) / cantidad,
            cantidad == 0 ? 0 : lotes.Sum(lote => lote.Puntuacion * lote.Cantidad) / cantidad,
            cantidad >= objetivo && coste <= presupuesto);
    }

    private static (IEnumerable<Estado> Estados, bool Completa) BuscarPorCantidadYCoste(
        LoteCompra[] lotes, long presupuesto, CancellationToken cancelacion)
    {
        var estados = new Dictionary<(int Cantidad, long Centavos, bool Multiple), Estado> { [(0, 0, false)] = new(Vacia, Vacia) };
        var transiciones = 0;
        foreach (var lote in lotes)
        {
            cancelacion.ThrowIfCancellationRequested();
            var precio = EnCentavos(lote.Precio);
            if (precio > presupuesto)
            {
                continue;
            }
            var siguientes = new Dictionary<(int, long, bool), Estado>(estados);
            foreach (var (clave, estado) in estados)
            {
                if (++transiciones > LimiteTransiciones || siguientes.Count > LimiteEstados)
                {
                    return (siguientes.Values, false);
                }
                var coste = clave.Centavos + precio;
                if (coste > presupuesto)
                {
                    continue;
                }
                var nuevaClave = (clave.Cantidad + lote.Cantidad, coste, clave.Cantidad > 0);
                var reputacion = estado.PorReputacion.Agregar(lote, precio);
                var puntuacion = ReferenceEquals(estado.PorReputacion, estado.PorPuntuacion)
                    ? reputacion : estado.PorPuntuacion.Agregar(lote, precio);
                if (siguientes.TryGetValue(nuevaClave, out var anterior))
                {
                    reputacion = (anterior.PorReputacion.ReputacionAcumulada, anterior.PorReputacion.PuntuacionAcumulada)
                        .CompareTo((reputacion.ReputacionAcumulada, reputacion.PuntuacionAcumulada)) >= 0
                        ? anterior.PorReputacion : reputacion;
                    puntuacion = (anterior.PorPuntuacion.PuntuacionAcumulada, anterior.PorPuntuacion.ReputacionAcumulada)
                        .CompareTo((puntuacion.PuntuacionAcumulada, puntuacion.ReputacionAcumulada)) >= 0
                        ? anterior.PorPuntuacion : puntuacion;
                }
                siguientes[nuevaClave] = new(reputacion, puntuacion);
            }
            estados = siguientes;
        }
        return (estados.Values, true);
    }

    private static Seleccion?[] MenoresCostes(LoteCompra[] lotes, int limite, CancellationToken cancelacion)
    {
        var estados = new Seleccion?[limite + 1];
        estados[0] = Vacia;
        var alcance = 0;
        foreach (var lote in lotes)
        {
            cancelacion.ThrowIfCancellationRequested();
            var precio = EnCentavos(lote.Precio);
            for (var cantidad = Math.Min(limite - 1, alcance); cantidad >= 0; cantidad--)
            {
                if (estados[cantidad] is not { } previo)
                {
                    continue;
                }
                var destino = Math.Min(limite, cantidad + lote.Cantidad);
                var actual = estados[destino];
                if (actual is null || (previo.Centavos + precio, previo.Cantidad + lote.Cantidad)
                    .CompareTo((actual.Centavos, actual.Cantidad)) < 0)
                {
                    estados[destino] = previo.Agregar(lote, precio);
                }
            }
            alcance = Math.Min(limite, alcance + lote.Cantidad);
        }
        return estados;
    }

    private static Seleccion Voraz(IEnumerable<LoteCompra> lotes, long presupuesto, int objetivo)
    {
        var seleccion = Vacia;
        foreach (var lote in lotes)
        {
            var precio = EnCentavos(lote.Precio);
            if (seleccion.Centavos + precio <= presupuesto)
            {
                seleccion = seleccion.Agregar(lote, precio);
                if (seleccion.Cantidad >= objetivo)
                {
                    break;
                }
            }
        }
        return seleccion;
    }

    private static long EnCentavos(decimal precio) => decimal.ToInt64(precio * 100);
}
