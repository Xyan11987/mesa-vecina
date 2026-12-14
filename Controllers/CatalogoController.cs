using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace MesaVecina.Controllers;

public class CatalogoController(Mercado mercado) : Controller
{
    [HttpGet]
    public IActionResult Index(CategoriaComida? categoria, string? buscar, string? orden, bool soloDisponibles)
    {
        buscar = buscar?.Trim();
        var ofertas = mercado.Catalogo(categoria).Where(oferta => !soloDisponibles || oferta.Disponible)
            .Where(oferta => string.IsNullOrEmpty(buscar) ||
                oferta.Publicacion.Titulo.Contains(buscar, StringComparison.CurrentCultureIgnoreCase) ||
                oferta.Local?.Nombre.Contains(buscar, StringComparison.CurrentCultureIgnoreCase) == true);
        ofertas = orden switch
        {
            "precio" => ofertas.OrderBy(oferta => oferta.Publicacion.Precio),
            "reputacion" => ofertas.OrderByDescending(oferta => oferta.Reputacion.Fiabilidad),
            "disponibilidad" => ofertas.OrderByDescending(oferta => oferta.Disponible),
            _ => ofertas
        };
        return View(new CatalogoVista(ofertas.ToList(), categoria, buscar, orden, soloDisponibles));
    }

    [HttpGet]
    public IActionResult Locales() => View(mercado.Directorio());

    [HttpGet]
    public IActionResult Detalle(int id)
    {
        var oferta = mercado.BuscarOferta(id);
        return oferta?.Publicacion.Visible == true ? View(oferta) : NotFound();
    }
}
