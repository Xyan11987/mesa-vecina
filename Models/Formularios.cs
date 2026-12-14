using System.ComponentModel.DataAnnotations;

namespace MesaVecina.Models;

public class LocalFormulario
{
    [Required(ErrorMessage = "Escribe el nombre del local."), StringLength(70)]
    public string Nombre { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Elige un vendedor.")]
    public int VendedorId { get; set; }
}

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

    [Required, StringLength(90)]
    public string Direccion { get; set; } = "";

    [Required]
    [Range(typeof(DateOnly), "2000-01-01", "2100-12-31")]
    public DateOnly? Dia { get; set; }

    [Required]
    public TimeOnly? Desde { get; set; }

    [Required]
    public TimeOnly? Hasta { get; set; }

    [Required, Range(1, 10000)]
    public int? Cantidad { get; set; }

    [Required, EnumDataType(typeof(UnidadAlimento))]
    public UnidadAlimento? Unidad { get; set; }

    [Range(1, 10000)]
    public int? Raciones { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Elige un establecimiento.")]
    public int LocalId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Elige un vendedor.")]
    public int VendedorId { get; set; }

    [EnumDataType(typeof(FotoComida), ErrorMessage = "Elige una foto de la lista.")]
    public FotoComida Foto { get; set; }

    public static PublicacionFormulario ParaEditar(Publicacion publicacion) => new()
    {
        Titulo = publicacion.Titulo,
        Descripcion = publicacion.Descripcion,
        Categoria = publicacion.Categoria,
        Precio = publicacion.Precio,
        Direccion = publicacion.RetiroProgramado?.Direccion ?? "",
        Dia = publicacion.RetiroProgramado is { } retiro ? DateOnly.FromDateTime(retiro.Desde.DateTime) : null,
        Desde = publicacion.RetiroProgramado is { } inicio ? TimeOnly.FromDateTime(inicio.Desde.DateTime) : null,
        Hasta = publicacion.RetiroProgramado is { } fin ? TimeOnly.FromDateTime(fin.Hasta.DateTime) : null,
        Cantidad = publicacion.Cantidad,
        Unidad = publicacion.Unidad,
        Raciones = publicacion.Raciones,
        LocalId = publicacion.LocalId ?? 0,
        VendedorId = publicacion.VendedorId,
        Foto = publicacion.Foto
    };
}
