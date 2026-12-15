using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using MesaVecina.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MesaVecina.Pruebas;

public class MercadoPruebas
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 14, 15, 0, 0, TimeSpan.Zero);
    private static readonly ConsultaCompra Compra = new()
    {
        Cantidad = 100, Presupuesto = 84, Unidad = UnidadAlimento.Racion,
        Categorias = [CategoriaComida.Vegetariano]
    };

    [Fact]
    public async Task SimulaSinEscribirYSeparaUnidadesRetirosYDisponibilidad()
    {
        using var app = new Aplicacion();
        using var cliente = app.Cliente();
        var token = await Token(cliente);
        var plan = await Simular(cliente, token, Compra);
        Assert.False(File.Exists(app.Ruta));
        Assert.All(plan.Ofertas.Where(oferta => oferta.Elegible), oferta => Assert.Equal("Racion", oferta.Unidad));
        var minimo = Assert.Single(plan.Resultado.Escenarios, item => item.Nombre == "Menor precio");
        Assert.Equal(84m, minimo.Coste);
        Assert.Equal(new[] { 81, 82 }, minimo.Lotes);
        var filtro = new ConsultaCompra
        {
            Cantidad = 10, Presupuesto = 25, Unidad = UnidadAlimento.Mililitro,
            Dia = new DateOnly(2026, 12, 18), Desde = new TimeOnly(16, 0), Hasta = new TimeOnly(17, 0)
        };
        var filtrada = await Simular(cliente, token, filtro);
        Assert.Contains(filtrada.Ofertas, oferta => oferta.Disponibilidad is "Agotada" or "Reservada");
        Assert.All(filtrada.Ofertas.Where(oferta => oferta.Disponibilidad is "Agotada" or "Reservada"),
            oferta => Assert.False(oferta.Elegible));
        Assert.Contains(filtrada.Ofertas, oferta => oferta.Motivo == "Unidad o categoría incompatible.");
        Assert.Contains(filtrada.Ofertas, oferta => oferta.Motivo == "Retiro fuera del horario solicitado.");
        Assert.Contains(filtrada.Ofertas, oferta => oferta.Elegible);
    }

    [Fact]
    public async Task SoloSaludablesExcluyeOtrasCategoriasYMuestraLosTresPlatos()
    {
        using var app = new Aplicacion();
        using var cliente = app.Cliente();
        var token = await Token(cliente);
        var consulta = new ConsultaCompra
        {
            Cantidad = 100, Presupuesto = 150, Unidad = UnidadAlimento.Racion,
            Categorias = [CategoriaComida.Dulce, CategoriaComida.Saludable]
        };

        var plan = await Simular(cliente, token, consulta);
        Assert.Equal(3, plan.Ofertas.Count);
        Assert.All(plan.Ofertas, oferta =>
        {
            Assert.Equal("Saludable", oferta.Categoria);
            Assert.True(oferta.Elegible);
        });
        var minimo = Assert.Single(plan.Resultado.Escenarios, item => item.Nombre == "Menor precio");
        Assert.Equal(100, minimo.Cantidad);
        Assert.Equal(135.75m, minimo.Coste);
    }

    [Fact]
    public async Task RechazaEntradasInvalidasSinModificarDatos()
    {
        using var app = new Aplicacion();
        using var cliente = app.Cliente();
        var token = await Token(cliente);
        object[] invalidas = [new { }, new { cantidad = -1, presupuesto = 10, unidad = 1 },
            new { cantidad = 1, presupuesto = -10, unidad = 1 },
            new { cantidad = 1, presupuesto = .001m, unidad = 1 },
            new { cantidad = 1, presupuesto = 10, unidad = 99 },
            new { cantidad = 1, presupuesto = 10, unidad = 1, categorias = new[] { 99 } },
            new { cantidad = 1, presupuesto = 10, unidad = 1, desde = "09:30:00" }];
        foreach (var invalida in invalidas)
        {
            using var respuesta = await PostJson(cliente, "/Planificador/Simular", invalida, token);
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        }
        Assert.False(File.Exists(app.Ruta));
    }

    [Fact]
    public async Task ConflictoConcurrenteNoCreaReservasParciales()
    {
        using var app = new Aplicacion();
        using var primerCliente = app.Cliente();
        using var segundoCliente = app.Cliente();
        var primerToken = await Token(primerCliente);
        await CambiarPerfil(segundoCliente, 5);
        var segundoToken = await Token(segundoCliente);
        var consulta = new ConsultaCompra { Cantidad = 100, Presupuesto = 200, Unidad = UnidadAlimento.Racion };
        var primero = await Simular(primerCliente, primerToken, consulta);
        var segundo = await Simular(segundoCliente, segundoToken, consulta);
        var respuestas = await Task.WhenAll(
            PostJson(primerCliente, "/Planificador/Confirmar", Confirmar(primero, consulta, 81, 82), primerToken),
            PostJson(segundoCliente, "/Planificador/Confirmar", Confirmar(segundo, consulta, 82, 83), segundoToken));
        Assert.Single(respuestas, respuesta => respuesta.StatusCode == HttpStatusCode.OK);
        Assert.Single(respuestas, respuesta => respuesta.StatusCode == HttpStatusCode.Conflict);
        var pedidos = LeerPedidos(app.Ruta).Where(pedido => pedido.PublicacionId >= 81).ToArray();
        Assert.Equal(2, pedidos.Length);
        Assert.Single(pedidos.Select(pedido => pedido.CompradorId).Distinct());
        Assert.All(pedidos, pedido => Assert.Equal(EstadoPedido.Reservado, pedido.Estado));
        foreach (var respuesta in respuestas) respuesta.Dispose();
    }

    [Fact]
    public async Task RevalidaCantidadesPresupuestoLotesDuplicadosYPerfilEnConfirmacion()
    {
        using var app = new Aplicacion();
        using var cliente = app.Cliente();
        var token = await Token(cliente);
        var plan = await Simular(cliente, token, Compra);
        var costoInsuficiente = new ConsultaCompra { Cantidad = 100, Presupuesto = 83.99m, Unidad = UnidadAlimento.Racion };
        var solicitudes = new[]
        {
            Confirmar(plan, Compra, 81, 81),
            Confirmar(plan, Compra, 81),
            Confirmar(plan, costoInsuficiente, 81, 82),
            Confirmar(plan, Compra, 81, 82) with { CompradorId = 5 }
        };
        foreach (var solicitud in solicitudes)
        {
            using var respuesta = await PostJson(cliente, "/Planificador/Confirmar", solicitud, token);
            Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        }
        var invalida = new { consulta = new { cantidad = 0, presupuesto = 100, unidad = 1 },
            lotes = new[] { new LoteConfirmado(81, 35, 0) }, compradorId = 3 };
        using var validacion = await PostJson(cliente, "/Planificador/Confirmar", invalida, token);
        Assert.Equal(HttpStatusCode.BadRequest, validacion.StatusCode);
        Assert.False(File.Exists(app.Ruta));
    }

    [Fact]
    public async Task DetectaCambiosDePrecioYConservaElSnapshotAlEditar()
    {
        using var app = new Aplicacion();
        using var comprador = app.Cliente();
        using var admin = app.Cliente();
        var token = await Token(comprador);
        var plan = await Simular(comprador, token, Compra);
        await CambiarPerfil(admin, 4);
        var precioNuevo = Formulario("Menú actualizado", "42.00", 1, 1, 40);
        using var edicion = await PostForm(admin, "/Administracion/Editar/81", precioNuevo);
        Assert.Equal(HttpStatusCode.Redirect, edicion.StatusCode);
        using var conflicto = await PostJson(comprador, "/Planificador/Confirmar", Confirmar(plan, Compra, 81, 82), token);
        Assert.Equal(HttpStatusCode.Conflict, conflicto.StatusCode);
        Assert.DoesNotContain(LeerPedidos(app.Ruta), pedido => pedido.PublicacionId >= 81);

        var consulta = new ConsultaCompra { Cantidad = 100, Presupuesto = 100, Unidad = UnidadAlimento.Racion };
        var planNuevo = await Simular(comprador, token, consulta);
        using var confirmacion = await PostJson(comprador, "/Planificador/Confirmar", Confirmar(planNuevo, consulta, 81, 82), token);
        Assert.Equal(HttpStatusCode.OK, confirmacion.StatusCode);
        using var segundaEdicion = await PostForm(admin, "/Administracion/Editar/81", Formulario("Edición posterior", "55.00", 1, 1, 50));
        Assert.Equal(HttpStatusCode.Redirect, segundaEdicion.StatusCode);
        var pedido = Assert.Single(LeerPedidos(app.Ruta), item => item.PublicacionId == 81);
        Assert.Equal("Menú actualizado", pedido.Titulo);
        Assert.Equal(42m, pedido.PrecioAcordado);
        Assert.Equal(40, pedido.Cantidad);
        Assert.Equal(UnidadAlimento.Racion, pedido.Unidad);
        Assert.Equal(CategoriaComida.Vegetariano, pedido.Categoria);
        Assert.Equal("Cocina de Ana", pedido.LocalNombre);
        Assert.Equal(Ahora, pedido.FechaPedido);
        Assert.Equal("Urdesa, punto de prueba", pedido.RetiroProgramado?.Direccion);
    }

    [Fact]
    public async Task MigracionRespaldaJsonYConservaDatosHistoricosSinInventarlos()
    {
        using var app = new Aplicacion();
        const string legado = """
            {"Publicaciones":[{"Id":1,"VendedorId":1,"Titulo":"Pan anterior","Descripcion":"Decía 6 panes",
            "Categoria":"Salado","Precio":7.00,"Retiro":"Urdesa 11:00","Foto":"SinFoto","Visible":true}],
            "Pedidos":[{"Id":1,"PublicacionId":1,"CompradorId":3,"VendedorId":1,"Titulo":"Pan original",
            "PrecioAcordado":4.00,"Retiro":"Urdesa 10:00","Estado":"Entregado"}],"Valoraciones":[]}
            """;
        File.WriteAllText(app.Ruta, legado);
        using var cliente = app.Cliente();
        Assert.Contains("Pan original", await cliente.GetStringAsync("/Pedidos/Detalle/1"));
        Assert.Contains("$4.00", await cliente.GetStringAsync("/Estadisticas"));
        Assert.Equal(legado, File.ReadAllText(app.Ruta));
        await CambiarPerfil(cliente, 4);
        using var respuesta = await PostForm(cliente, "/Administracion/Editar/1", Formulario("Pan registrado", "8.00", 1, 1, 9));
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal(legado, File.ReadAllText(app.Ruta + ".v1.bak"));
        var pedido = Assert.Single(LeerPedidos(app.Ruta));
        Assert.Equal(4m, pedido.PrecioAcordado);
        Assert.Equal("Pan original", pedido.Titulo);
        Assert.Null(pedido.Cantidad);
        Assert.Null(pedido.LocalId);
        Assert.Null(pedido.FechaPedido);
    }

    [Fact]
    public async Task MantienePublicacionReservaEntregaValoracionYProtegeElHistorial()
    {
        using var app = new Aplicacion();
        using var comprador = app.Cliente();
        using var admin = app.Cliente();
        using var vendedor = app.Cliente();
        Assert.Equal(HttpStatusCode.Forbidden, (await comprador.GetAsync("/Administracion")).StatusCode);
        await CambiarPerfil(admin, 4);
        using var creacion = await PostForm(admin, "/Administracion/Crear", Formulario("Lote para probar", "9.50", 1, 1, 5));
        Assert.Equal(HttpStatusCode.Redirect, creacion.StatusCode);
        var plan = await Simular(comprador, await Token(comprador), Compra);
        var idOferta = Assert.Single(plan.Ofertas, oferta => oferta.Nombre == "Lote para probar").Id;
        Assert.Contains("Lote para probar", await comprador.GetStringAsync("/Catalogo?categoria=Vegetariano&soloDisponibles=true"));
        using var ocultar = await PostForm(admin, $"/Administracion/Visibilidad/{idOferta}", new() { ["visible"] = "false" });
        Assert.Equal(HttpStatusCode.Redirect, ocultar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await comprador.GetAsync($"/Catalogo/Detalle/{idOferta}")).StatusCode);
        using var mostrar = await PostForm(admin, $"/Administracion/Visibilidad/{idOferta}", new() { ["visible"] = "true" });
        Assert.Equal(HttpStatusCode.Redirect, mostrar.StatusCode);
        using var reserva = await PostForm(comprador, $"/Pedidos/Reservar/{idOferta}", []);
        Assert.Equal(HttpStatusCode.Redirect, reserva.StatusCode);
        var id = Assert.Single(LeerPedidos(app.Ruta), pedido => pedido.PublicacionId == idOferta).Id;
        Assert.Contains("Reservado", await comprador.GetStringAsync($"/Pedidos/Detalle/{id}"));

        await CambiarPerfil(vendedor, 2);
        using var entregaAjena = await PostForm(vendedor, $"/Pedidos/Entregar/{id}", []);
        Assert.Equal(HttpStatusCode.NotFound, entregaAjena.StatusCode);
        var token = await Token(vendedor);
        using var sinRol = await PostJson(vendedor, "/Planificador/Simular", Compra, token);
        Assert.Equal(HttpStatusCode.Forbidden, sinRol.StatusCode);
        await CambiarPerfil(vendedor, 1);
        using var entrega = await PostForm(vendedor, $"/Pedidos/Entregar/{id}", []);
        Assert.Equal(HttpStatusCode.Redirect, entrega.StatusCode);
        using var calificarVendedor = await PostForm(vendedor, $"/Pedidos/Valorar/{id}", new() { ["fiabilidad"] = "5" });
        using var calificarComprador = await PostForm(comprador, $"/Pedidos/Valorar/{id}", new() { ["sabor"] = "4", ["fiabilidad"] = "5" });
        Assert.Equal(HttpStatusCode.Redirect, calificarVendedor.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, calificarComprador.StatusCode);
        Assert.Contains("Calificación recibida", await comprador.GetStringAsync($"/Pedidos/Detalle/{id}"));
        Assert.DoesNotContain("Lote para probar", await comprador.GetStringAsync("/Catalogo?categoria=Vegetariano"));
        Assert.Contains("2026-12", await comprador.GetStringAsync("/Estadisticas?desde=2026-12-14&hasta=2026-12-14"));

        await CambiarPerfil(comprador, 6);
        Assert.Equal(HttpStatusCode.NotFound, (await comprador.GetAsync($"/Pedidos/Detalle/{id}")).StatusCode);
        Assert.Contains("No hay pedidos entregados", await comprador.GetStringAsync("/Estadisticas"));
        using var sinToken = await comprador.PostAsJsonAsync("/Planificador/Simular", Compra);
        Assert.Equal(HttpStatusCode.BadRequest, sinToken.StatusCode);
    }

    [Fact]
    public async Task GuardaPreferenciasSinCrearPedidosYPorComprador()
    {
        using var app = new Aplicacion();
        using var comprador = app.Cliente();
        var token = await Token(comprador);
        var plan = new ConsultaCompra
        {
            Cantidad = 100, Presupuesto = 84, Unidad = UnidadAlimento.Gramo,
            Prioridad = PrioridadCompra.Excedente, Categorias = [CategoriaComida.Dulce]
        };
        using var guardado = await PostJson(comprador, "/Planificador/Preferencias", plan, token);
        Assert.Equal(HttpStatusCode.OK, guardado.StatusCode);
        Assert.Contains("""value="3" selected="selected">Gramos""", await comprador.GetStringAsync("/Planificador"));
        Assert.DoesNotContain(LeerPedidos(app.Ruta), pedido => pedido.PublicacionId >= 81);
        await CambiarPerfil(comprador, 5);
        Assert.Contains("""value="1" selected="selected">Raciones""", await comprador.GetStringAsync("/Planificador"));
    }

    private static ConfirmacionCompra Confirmar(VistaSimulacion plan, ConsultaCompra consulta, params int[] ids) =>
        new(consulta, ids.Select(id => plan.Ofertas.Single(oferta => oferta.Id == id))
            .Select(oferta => new LoteConfirmado(oferta.Id, oferta.Precio, oferta.Revision)).ToArray(), plan.CompradorId);

    private static async Task<VistaSimulacion> Simular(HttpClient cliente, string token, ConsultaCompra consulta)
    {
        using var resultado = await PostJson(cliente, "/Planificador/Simular", consulta, token);
        var cuerpo = await resultado.Content.ReadAsStringAsync();
        Assert.True(resultado.IsSuccessStatusCode, cuerpo);
        return JsonSerializer.Deserialize<VistaSimulacion>(cuerpo, JsonSerializerOptions.Web)!;
    }

    private static Pedido[] LeerPedidos(string ruta)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(ruta));
        var opciones = new JsonSerializerOptions();
        opciones.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        return json.RootElement.GetProperty("Pedidos").Deserialize<Pedido[]>(opciones)!;
    }

    private static async Task CambiarPerfil(HttpClient cliente, int id)
    {
        using var respuesta = await PostForm(cliente, "/Perfiles/Cambiar", new() { ["id"] = id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
    }

    private static async Task<string> Token(HttpClient cliente)
    {
        var html = await cliente.GetStringAsync("/");
        var coincidencia = Regex.Match(html, """name="__RequestVerificationToken"[^>]+value="([^"]+)""");
        Assert.True(coincidencia.Success);
        return WebUtility.HtmlDecode(coincidencia.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostForm(HttpClient cliente, string url, Dictionary<string, string> campos)
    {
        campos["__RequestVerificationToken"] = await Token(cliente);
        return await cliente.PostAsync(url, new FormUrlEncodedContent(campos));
    }

    private static async Task<HttpResponseMessage> PostJson(HttpClient cliente, string url, object datos, string token)
    {
        using var mensaje = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(datos) };
        mensaje.Headers.Add("RequestVerificationToken", token);
        return await cliente.SendAsync(mensaje);
    }

    private static Dictionary<string, string> Formulario(string titulo, string precio, int vendedor, int local, int cantidad) =>
        new()
        {
            ["Titulo"] = titulo, ["Descripcion"] = "Publicación de la prueba de integración.",
            ["Categoria"] = "Vegetariano", ["Precio"] = precio, ["Direccion"] = "Urdesa, punto de prueba",
            ["Dia"] = "2026-12-20", ["Desde"] = "11:00", ["Hasta"] = "14:00",
            ["Cantidad"] = cantidad.ToString(), ["Unidad"] = "Racion", ["VendedorId"] = vendedor.ToString(),
            ["LocalId"] = local.ToString(), ["Foto"] = "SinFoto"
        };

    private sealed class RelojFijo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Ahora;
    }

    private sealed class Aplicacion : WebApplicationFactory<Program>
    {
        public string Ruta { get; } = Path.Combine(Path.GetTempPath(), $"mesa-pruebas-{Guid.NewGuid():N}.json");

        public HttpClient Cliente() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
            .ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Mercado:RutaDatos"] = Ruta, ["Mercado:DatosDemo"] = "true"
            }))
            .ConfigureServices(servicios =>
            {
                servicios.RemoveAll<TimeProvider>();
                servicios.AddSingleton<TimeProvider, RelojFijo>();
            });

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                File.Delete(Ruta);
                File.Delete(Ruta + ".v1.bak");
            }
        }
    }
}
