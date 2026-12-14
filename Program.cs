using System.Globalization;
using MesaVecina.Servicios;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// Los campos HTML de tipo number envían los decimales con punto.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddSingleton<ArchivoMercado>();
builder.Services.AddSingleton<Mercado>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<OptimizadorCompra>();
builder.Services.AddSingleton<RecomendadorCompra>();
builder.Services.AddSingleton<PlanificadorCompra>();
builder.Services.AddSingleton<EstadisticasCompra>();
builder.Services.AddOptions<PesosRecomendacion>().BindConfiguration("Recomendaciones:Pesos")
    .Validate(pesos => pesos.Validos(), "Los pesos deben estar entre 0 y 100 y habilitar al menos un factor general.")
    .ValidateOnStart();

var app = builder.Build();
app.UseStaticFiles();
app.MapControllerRoute("default", "{controller=Catalogo}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
