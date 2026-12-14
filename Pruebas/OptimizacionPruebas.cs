using MesaVecina.Models;
using MesaVecina.Servicios;

namespace MesaVecina.Pruebas;

public class OptimizacionPruebas
{
    private readonly OptimizadorCompra motor = new();

    [Fact]
    public void CubreConCentavosExactosYUsaCadaLoteUnaVez()
    {
        var resultado = motor.Buscar([new(1, 4, .10m, 3, 50), new(2, 6, .20m, 4, 60),
            new(1, 4, .10m, 3, 50), new(3, 10, .301m, 5, 99)], 10, .30m);
        var escenario = Assert.Single(resultado.Combinaciones);
        Assert.Equal(new[] { 1, 2 }, escenario.Lotes);
        Assert.Equal(.30m, escenario.Coste);
        Assert.Equal(0m, escenario.Saldo);
        Assert.Equal(.03m, escenario.PrecioUnitario);
        Assert.Equal(100m, escenario.Cobertura);
        Assert.Empty(resultado.Individuales);
    }

    [Fact]
    public void InformaPresupuestoAdicionalYUnaAlternativaParcial()
    {
        var resultado = motor.Buscar([new(1, 4, 5, 4, 40), new(2, 6, 7, 5, 65)], 10, 10);
        Assert.Empty(resultado.Escenarios);
        Assert.Equal(2m, resultado.PresupuestoAdicional);
        Assert.Equal(6, resultado.Parcial?.Cantidad);
        Assert.False(resultado.Parcial?.Viable);
    }

    [Fact]
    public void InformaFaltaDeCantidadYAdmiteInventarioVacio()
    {
        var resultado = motor.Buscar([new(1, 5, 3, 4, 40), new(2, 0, 2, 5, 65)], 6, 20);
        Assert.Equal(5L, resultado.CantidadDisponible);
        Assert.Equal(1, resultado.Parcial?.Faltante);
        Assert.Null(resultado.PresupuestoAdicional);
        Assert.Null(motor.Buscar([], 6, 20).Parcial);
        Assert.Throws<ArgumentOutOfRangeException>(() => motor.Buscar([], -1, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => motor.Buscar([], 1, -.01m));
    }

    [Fact]
    public void CoincideConEnumeracionExhaustivaEnInventariosPequenos()
    {
        var aleatorio = new Random(734);
        for (var caso = 0; caso < 40; caso++)
        {
            var lotes = Enumerable.Range(1, 8).Select(id => new LoteCompra(id, aleatorio.Next(1, 12),
                aleatorio.Next(1, 100) / 10m, aleatorio.Next(1, 6), aleatorio.Next(1, 101))).ToArray();
            const int cantidad = 15;
            const decimal presupuesto = 18;
            var esperado = Enumerable.Range(1, (1 << lotes.Length) - 1)
                .Select(mascara => lotes.Where((_, indice) => (mascara & (1 << indice)) != 0))
                .Select(seleccion => OptimizadorCompra.Resumir("Exhaustivo", seleccion, cantidad, presupuesto))
                .Where(item => item.Viable).ToArray();
            var resultado = motor.Buscar(lotes, cantidad, presupuesto);
            Assert.True(resultado.BusquedaCompleta);
            if (esperado.Length == 0)
            {
                Assert.Empty(resultado.Escenarios);
                continue;
            }
            var escenarios = resultado.Escenarios.ToDictionary(item => item.Nombre);
            Assert.Equal(esperado.Min(item => item.Coste), escenarios["Menor precio"].Coste);
            Assert.Equal(esperado.Max(item => item.Coste), escenarios["Mayor uso del presupuesto"].Coste);
            Assert.Equal(esperado.Min(item => item.Excedente), escenarios["Menor excedente"].Excedente);
            Assert.Equal(esperado.Max(item => item.Reputacion), escenarios["Mejor reputación"].Reputacion);
            Assert.Equal(esperado.Max(item => Equilibrio(item, cantidad, presupuesto)),
                Equilibrio(escenarios["Mejor equilibrio"], cantidad, presupuesto));
        }
    }

    [Fact]
    public void ConservaLaSolucionEconomicaAlSuperarElLimiteDeEstados()
    {
        var aleatorio = new Random(810);
        var lotes = Enumerable.Range(1, 55)
            .Select(id => new LoteCompra(id, aleatorio.Next(1, 30), aleatorio.Next(1, 5000) / 100m, 3, 50))
            .Append(new(56, 100, .01m, 3, 50)).ToArray();
        var resultado = motor.Buscar(lotes, 100, 3000);
        Assert.False(resultado.BusquedaCompleta);
        var economico = Assert.Single(resultado.Escenarios, item => item.Nombre == "Menor precio");
        Assert.Equal(.01m, economico.Coste);
        Assert.All(resultado.Escenarios, escenario => Assert.True(escenario.Viable));
    }

    private static decimal Equilibrio(EscenarioCompra item, int objetivo, decimal presupuesto) =>
        .5m * item.Puntuacion / 100 + .3m * (1 - item.Coste / presupuesto) + .2m * objetivo / item.Cantidad;
}
