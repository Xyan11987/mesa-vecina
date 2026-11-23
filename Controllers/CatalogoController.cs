using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace MesaVecina.Controllers;

public class CatalogoController(Mercado mercado) : Controller
{
    [HttpGet]
    public IActionResult Index(CategoriaComida? categoria)
    {
        return View(new CatalogoVista(mercado.Catalogo(categoria), categoria));
    }

    [HttpGet]
    public IActionResult Detalle(int id)
    {
        var oferta = mercado.BuscarOferta(id);
        return oferta?.Publicacion.Visible == true ? View(oferta) : NotFound();
    }
}
