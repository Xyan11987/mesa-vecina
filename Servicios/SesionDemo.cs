using MesaVecina.Models;

namespace MesaVecina.Servicios;

public static class SesionDemo
{
    public const string Cookie = "mesa-vecina-perfil";

    public static PerfilDemo Actual(HttpContext contexto)
    {
        var valor = contexto.Request.Cookies[Cookie];
        return int.TryParse(valor, out var id) && PerfilDemo.Buscar(id) is { } perfil
            ? perfil
            : PerfilDemo.Todos.First(perfil => perfil.Rol == RolDemo.Comprador);
    }
}
