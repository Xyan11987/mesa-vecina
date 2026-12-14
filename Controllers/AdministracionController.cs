using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace MesaVecina.Controllers;

public class AdministracionController(Mercado mercado) : Controller
{
    private bool EsAdministracion => SesionDemo.Actual(HttpContext).Rol == RolDemo.Administracion;

    [HttpGet]
    public IActionResult Index() => EsAdministracion ? View(mercado.Administracion()) : StatusCode(403);

    [HttpGet]
    public IActionResult Locales() => EsAdministracion ? FormularioLocal(new LocalFormulario()) : StatusCode(403);

    [HttpPost]
    public IActionResult Locales(LocalFormulario formulario)
    {
        if (!EsAdministracion)
        {
            return StatusCode(403);
        }
        if (!ModelState.IsValid)
        {
            return FormularioLocal(formulario);
        }
        var error = mercado.CrearLocal(formulario);
        if (error is not null)
        {
            ModelState.AddModelError("", error);
            return FormularioLocal(formulario);
        }
        TempData["Mensaje"] = "Establecimiento registrado.";
        return RedirectToAction(nameof(Locales));
    }

    [HttpGet]
    public IActionResult Crear() => EsAdministracion ? Formulario(new PublicacionFormulario()) : StatusCode(403);

    [HttpPost]
    public IActionResult Crear(PublicacionFormulario formulario)
    {
        if (!EsAdministracion)
        {
            return StatusCode(403);
        }

        if (!ModelState.IsValid)
        {
            return Formulario(formulario);
        }

        var error = mercado.GuardarPublicacion(null, formulario);
        if (error is not null)
        {
            ModelState.AddModelError("", error);
            return Formulario(formulario);
        }

        TempData["Mensaje"] = "Publicación creada. Ya aparece en el catálogo.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Editar(int id)
    {
        if (!EsAdministracion)
        {
            return StatusCode(403);
        }

        var oferta = mercado.BuscarOferta(id);
        ViewData["PublicacionId"] = id;
        return oferta is null ? NotFound() : Formulario(PublicacionFormulario.ParaEditar(oferta.Publicacion));
    }

    [HttpPost]
    public IActionResult Editar(int id, PublicacionFormulario formulario)
    {
        if (!EsAdministracion)
        {
            return StatusCode(403);
        }

        var oferta = mercado.BuscarOferta(id);
        if (oferta is null)
        {
            return NotFound();
        }

        ViewData["PublicacionId"] = id;
        formulario.VendedorId = oferta.Vendedor.Id;
        ModelState.Remove(nameof(formulario.VendedorId));
        if (!ModelState.IsValid)
        {
            return Formulario(formulario);
        }

        var error = mercado.GuardarPublicacion(id, formulario);
        if (error is not null)
        {
            ModelState.AddModelError("", error);
            return Formulario(formulario);
        }

        TempData["Mensaje"] = "Cambios guardados.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Visibilidad(int id, bool? visible)
    {
        if (!EsAdministracion)
        {
            return StatusCode(403);
        }

        if (visible is null)
        {
            return BadRequest();
        }

        var error = mercado.CambiarVisibilidad(id, visible.Value);
        if (error is not null)
        {
            return NotFound();
        }

        TempData["Mensaje"] = visible.Value ? "Publicación visible." : "Publicación ocultada del catálogo.";
        return RedirectToAction(nameof(Index));
    }

    private ViewResult Formulario(PublicacionFormulario formulario)
    {
        ViewData["Locales"] = mercado.Locales();
        return View(formulario);
    }

    private ViewResult FormularioLocal(LocalFormulario formulario)
    {
        ViewData["Locales"] = mercado.Locales();
        return View(formulario);
    }
}
