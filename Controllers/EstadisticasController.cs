using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace MesaVecina.Controllers;

public class EstadisticasController(EstadisticasCompra estadisticas) : Controller
{
    [HttpGet]
    public IActionResult Index(DateOnly? desde, DateOnly? hasta, decimal? presupuesto)
    {
        var comprador = SesionDemo.Actual(HttpContext);
        if (comprador.Rol != RolDemo.Comprador)
        {
            return StatusCode(403);
        }
        if (!ModelState.IsValid || desde > hasta || presupuesto is <= 0 or > 99999.99m ||
            (presupuesto is { } importe && decimal.Round(importe, 2) != importe))
        {
            ModelState.AddModelError("", "Revisa el periodo y el presupuesto. La fecha inicial debe preceder a la final.");
            return View(estadisticas.Calcular(comprador, null, null, null));
        }
        return View(estadisticas.Calcular(comprador, desde, hasta, presupuesto));
    }
}
