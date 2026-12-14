using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace MesaVecina.Controllers;

public class PlanificadorController(PlanificadorCompra planificador, Mercado mercado, ILogger<PlanificadorController> logger)
    : Controller
{
    private PerfilDemo Perfil => SesionDemo.Actual(HttpContext);

    [HttpGet]
    public IActionResult Index() => Perfil.Rol == RolDemo.Comprador ? View(mercado.Preferencias(Perfil.Id)) : StatusCode(403);

    [HttpGet]
    public IActionResult Recomendaciones(decimal? presupuesto)
    {
        if (Perfil.Rol != RolDemo.Comprador)
        {
            return StatusCode(403);
        }
        if (!ModelState.IsValid || presupuesto is <= 0 or > 99999.99m ||
            (presupuesto is { } valor && valor != decimal.Round(valor, 2)))
        {
            ModelState.AddModelError("", "Indica un presupuesto positivo con hasta dos decimales.");
            presupuesto = null;
        }
        ViewData["Presupuesto"] = presupuesto;
        return View(planificador.Recomendar(Perfil.Id, presupuesto));
    }

    [HttpPost]
    public IActionResult Simular([FromBody] ConsultaCompra? consulta, CancellationToken cancelacion)
    {
        if (Perfil.Rol != RolDemo.Comprador)
        {
            return StatusCode(403);
        }
        if (!ModelState.IsValid || consulta is null)
        {
            return ValidationProblem(ModelState);
        }
        return Ok(planificador.Simular(consulta, Perfil.Id, cancelacion));
    }

    [HttpPost]
    public IActionResult Confirmar([FromBody] ConfirmacionCompra? solicitud)
    {
        if (Perfil.Rol != RolDemo.Comprador)
        {
            return StatusCode(403);
        }
        if (!ModelState.IsValid || solicitud?.Consulta is null || solicitud.Lotes is null ||
            solicitud.Lotes.Any(lote => lote is null))
        {
            return ValidationProblem(ModelState);
        }
        try
        {
            var resultado = mercado.ConfirmarCompra(solicitud, Perfil);
            if (resultado.Error is { } error)
            {
                return Conflict(new { mensaje = error });
            }
            TempData["Mensaje"] = $"Reserva confirmada. Lotes reservados: {resultado.Pedidos.Count}.";
            return Ok(new { pedidos = resultado.Pedidos, destino = Url.Action("Index", "Pedidos") });
        }
        catch (IOException error)
        {
            logger.LogError(error, "Falló la escritura del archivo de pedidos.");
            return StatusCode(503, new { mensaje = "No se pudo guardar la reserva. Revisa Mis pedidos antes de reintentar." });
        }
    }

    [HttpPost]
    public IActionResult Preferencias([FromBody] ConsultaCompra? consulta)
    {
        if (Perfil.Rol != RolDemo.Comprador)
        {
            return StatusCode(403);
        }
        if (!ModelState.IsValid || consulta is null)
        {
            return ValidationProblem(ModelState);
        }
        mercado.GuardarPreferencias(Perfil.Id, consulta);
        return Ok(new { mensaje = "Preferencias guardadas para tu perfil." });
    }
}
