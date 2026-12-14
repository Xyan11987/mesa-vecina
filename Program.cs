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

var app = builder.Build();
app.UseStaticFiles();
app.MapControllerRoute("default", "{controller=Catalogo}/{action=Index}/{id?}");

app.Run();
