using MesaVecina.Models;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace MesaVecina.Controllers;

public class PerfilesController : Controller
{
    [HttpPost]
    public IActionResult Cambiar(int id, string? volver)
    {
        var perfil = PerfilDemo.Buscar(id);
        if (perfil is null)
        {
            return BadRequest();
        }

        Response.Cookies.Append(SesionDemo.Cookie, perfil.Id.ToString(), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax
        });

        if (perfil.Rol == RolDemo.Administracion)
        {
            return RedirectToAction("Index", "Administracion");
        }

        return Url.IsLocalUrl(volver) ? LocalRedirect(volver) : RedirectToAction("Index", "Catalogo");
    }
}
