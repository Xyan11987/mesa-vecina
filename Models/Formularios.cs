using System.ComponentModel.DataAnnotations;

namespace MesaVecina.Models;

public class PublicacionFormulario
{
    [Required(ErrorMessage = "Escribe el nombre de la oferta.")]
    [StringLength(70, ErrorMessage = "Usa hasta 70 caracteres.")]
    public string Titulo { get; set; } = "";

    [Required(ErrorMessage = "Describe el lote que ofreces.")]
    [StringLength(300, ErrorMessage = "Usa hasta 300 caracteres.")]
    public string Descripcion { get; set; } = "";

    [EnumDataType(typeof(CategoriaComida), ErrorMessage = "Elige una categoría.")]
    public CategoriaComida Categoria { get; set; } = CategoriaComida.Salado;

    [Required(ErrorMessage = "Indica el precio del lote.")]
    [Range(0.01, 9999.99, ErrorMessage = "El precio debe estar entre $0.01 y $9999.99.")]
    public decimal? Precio { get; set; }

    [Required(ErrorMessage = "Indica el lugar y horario de retiro.")]
    [StringLength(90, ErrorMessage = "Usa hasta 90 caracteres.")]
    public string Retiro { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Elige un vendedor.")]
    public int VendedorId { get; set; }

    [EnumDataType(typeof(FotoComida), ErrorMessage = "Elige una foto de la lista.")]
    public FotoComida Foto { get; set; }

    public static PublicacionFormulario Desde(Publicacion publicacion) => new()
    {
        Titulo = publicacion.Titulo,
        Descripcion = publicacion.Descripcion,
        Categoria = publicacion.Categoria,
        Precio = publicacion.Precio,
        Retiro = publicacion.Retiro,
        VendedorId = publicacion.VendedorId,
        Foto = publicacion.Foto
    };
}
