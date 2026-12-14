namespace MesaVecina.Models;

public enum UnidadAlimento
{
    Racion = 1,
    Unidad,
    Gramo,
    Mililitro
}

public record Establecimiento(int Id, string Nombre, int VendedorId);

public record VentanaRetiro(string Direccion, DateTimeOffset Desde, DateTimeOffset Hasta)
{
    public static readonly TimeSpan HoraEcuador = TimeSpan.FromHours(-5);

    public static VentanaRetiro Crear(string direccion, DateOnly dia, TimeOnly desde, TimeOnly hasta) =>
        new(direccion.Trim(), new(dia.ToDateTime(desde), HoraEcuador),
            new(dia.ToDateTime(hasta), HoraEcuador));

    public bool Valida => !string.IsNullOrWhiteSpace(Direccion) && Desde < Hasta;

    public string Descripcion => $"{Direccion} · {Desde:dd/MM/yyyy HH:mm}–{Hasta:HH:mm}";
}
