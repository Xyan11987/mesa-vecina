using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace MesaVecina.Controllers;

public class PedidosController(Mercado mercado) : Controller
{
    [HttpGet]
    public IActionResult Index() => View(mercado.MisPedidos(SesionDemo.Actual(HttpContext)));

    [HttpGet]
    public IActionResult Detalle(int id)
    {
        var pedido = mercado.BuscarPedido(id, SesionDemo.Actual(HttpContext));
        return pedido is null ? NotFound() : View(pedido);
    }

    [HttpPost]
    public IActionResult Reservar(int id)
    {
        var perfil = SesionDemo.Actual(HttpContext);
        if (perfil.Rol != RolDemo.Comprador)
        {
            return StatusCode(403);
        }

        var resultado = mercado.Reservar(id, perfil);
        if (resultado.Error is not null)
        {
            TempData["Error"] = resultado.Error;
            return RedirectToAction("Index", "Catalogo");
        }

        TempData["Mensaje"] = "Lote reservado.";
        return RedirectToAction(nameof(Detalle), new { id = resultado.Id });
    }

    [HttpPost]
    public IActionResult Entregar(int id)
    {
        var perfil = SesionDemo.Actual(HttpContext);
        if (perfil.Rol != RolDemo.Vendedor)
        {
            return StatusCode(403);
        }

        if (mercado.BuscarPedido(id, perfil) is null)
        {
            return NotFound();
        }

        var error = mercado.Entregar(id, perfil);
        TempData[error is null ? "Mensaje" : "Error"] = error ?? "Entrega registrada. Ya pueden calificarse.";
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    public IActionResult Valorar(int id, int? sabor, int? fiabilidad)
    {
        var perfil = SesionDemo.Actual(HttpContext);
        if (mercado.BuscarPedido(id, perfil) is null)
        {
            return NotFound();
        }

        var error = ModelState.IsValid
            ? mercado.Valorar(id, perfil, sabor, fiabilidad)
            : "Selecciona una puntuación del 1 al 5.";
        TempData[error is null ? "Mensaje" : "Error"] = error ?? "Tu calificación se guardó.";
        return RedirectToAction(nameof(Detalle), new { id });
    }
}
