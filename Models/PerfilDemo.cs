namespace MesaVecina.Models;

public enum RolDemo
{
    Comprador,
    Vendedor,
    Administracion
}

public record PerfilDemo(int Id, string Nombre, RolDemo Rol)
{
    public static IReadOnlyList<PerfilDemo> Todos { get; } =
    [
        new(1, "Ana", RolDemo.Vendedor),
        new(2, "Mateo", RolDemo.Vendedor),
        new(3, "Luis", RolDemo.Comprador),
        new(4, "Administración", RolDemo.Administracion)
    ];

    public static PerfilDemo? Buscar(int id) => Todos.FirstOrDefault(perfil => perfil.Id == id);
}
