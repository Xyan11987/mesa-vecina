using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.Extensions.Options;

namespace MesaVecina.Pruebas;

public class RecomendacionPruebas
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);
    private readonly RecomendadorCompra motor = new(Options.Create(new PesosRecomendacion()));

    [Fact]
    public void PersonalizaSoloConEntregasDelComprador()
    {
        var datos = DemostracionMercado.Crear(Ahora);
        var ofertas = datos.Publicaciones.Select(publicacion => new OfertaVista(publicacion,
            PerfilDemo.Buscar(publicacion.VendedorId)!, datos.Pedidos.Find(pedido => pedido.PublicacionId == publicacion.Id)?.Estado,
            new Reputacion(0, null, null), datos.Locales.Find(local => local.Id == publicacion.LocalId), false)).ToArray();
        ResultadoRecomendacion Recomendar(int id) => motor.Clasificar(ofertas, datos.Pedidos,
            datos.Valoraciones, id, 40, null, Ahora);

        var luis = Recomendar(3);
        var camila = Recomendar(5);
        var nueva = Recomendar(6);
        Assert.True(luis.Personalizado);
        Assert.True(camila.Personalizado);
        Assert.False(nueva.Personalizado);
        Assert.False(luis.Locales.Select(item => item.LocalId).SequenceEqual(camila.Locales.Select(item => item.LocalId)));
        Assert.All(nueva.Locales, local => Assert.Equal(0, local.PedidosAnteriores));
        Assert.All(luis.Locales, local => Assert.Equal(datos.Pedidos.Count(pedido => pedido.CompradorId == 3 &&
            pedido.Estado == EstadoPedido.Entregado && pedido.LocalId == local.LocalId), local.PedidosAnteriores));
        Assert.NotEmpty(luis.Locales);
    }

    [Fact]
    public void UsaDesempateEstableYExcluyeLotesFueraDePresupuestoYReservados()
    {
        var ofertas = new[]
        {
            Oferta(1, "Zeta", 5), Oferta(2, "Alfa", 5), Oferta(3, "Costosa", 6),
            Oferta(4, "Reservada", 5) with { Estado = EstadoPedido.Reservado }
        };
        var resultado = motor.Clasificar(ofertas, [], [], 3, 5, UnidadAlimento.Unidad, Ahora);
        Assert.Equal(new[] { "Alfa", "Zeta" }, resultado.Locales.Select(local => local.Nombre));
        Assert.Equal(resultado.Locales[0].Puntuacion, resultado.Locales[1].Puntuacion);
        Assert.All(resultado.Locales, local => Assert.Contains("Precio compatible con el presupuesto", local.Motivos));
    }

    private static OfertaVista Oferta(int id, string nombre, decimal precio) =>
        new(new Publicacion(id, 1, nombre, "Lote de prueba", CategoriaComida.Salado, precio, "Urdesa", FotoComida.SinFoto, true)
            { Unidad = UnidadAlimento.Unidad, Cantidad = 5, LocalId = id },
            PerfilDemo.Buscar(1)!, null, new(0, null, null), new(id, nombre, 1), false);
}
