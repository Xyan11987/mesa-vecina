using MesaVecina.Models;

namespace MesaVecina.Servicios;

public class DatosMercado
{
    public const int VersionActual = 2;
    public int Version { get; set; }
    public bool EsDemostracion { get; init; }
    public List<Establecimiento> Locales { get; init; } = [];
    public List<Publicacion> Publicaciones { get; init; } = [];
    public List<Pedido> Pedidos { get; init; } = [];
    public List<Valoracion> Valoraciones { get; init; } = [];
    public List<PreferenciasCompra> Preferencias { get; init; } = [];

    public void ActualizarEsquema()
    {
        if (Version == VersionActual)
        {
            return;
        }

        // Los identificadores de estos locales se reservan para los vendedores del prototipo.
        Locales.AddRange(new[] { new Establecimiento(1, "Cocina de Ana", 1), new Establecimiento(2, "Horno de Mateo", 2) }
            .Where(local => Locales.All(existente => existente.Id != local.Id)));
        for (var indice = 0; indice < Publicaciones.Count; indice++)
        {
            var oferta = Publicaciones[indice];
            Publicaciones[indice] = oferta with
            {
                LocalId = oferta.LocalId ?? Locales.Find(local => local.VendedorId == oferta.VendedorId)?.Id
            };
        }

        Version = VersionActual;
    }

}
