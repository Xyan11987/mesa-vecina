# Mesa Vecina 2.0

Marketplace de comida casera con un planificador de presupuestos. Cada publicación vende un lote completo. El comprador puede comparar escenarios, reservar varios lotes juntos, consultar sus compras y valorar al vendedor después de la entrega.

## Ejecutar en local

Necesitas el SDK de .NET 10. Ejecuta estos comandos desde la carpeta del proyecto.

```powershell
dotnet build
dotnet run --launch-profile http
```

Abre [Mesa Vecina en localhost](http://localhost:5049). La primera vez se muestran **10 locales, 86 publicaciones, 4 compradores, 20 pedidos entregados y 3 reservados**. La interfaz identifica ese conjunto como demostración. Los retiros iniciales se calculan respecto al día en Guayaquil y las fechas quedan fijadas cuando se guarda el primer cambio. El archivo predeterminado es `App_Data/mercado.json`.

## Publicar la demo en Render

[Crear la demo gratuita en Render](https://render.com/deploy?repo=https://github.com/Xyan11987/mesa-vecina/tree/deploy-render-demo)

Inicia sesión en Render y aprueba el Blueprint. Cuando el servicio esté disponible, comparte su dirección `onrender.com`. La primera visita después de un periodo de inactividad puede tardar alrededor de un minuto. El plan gratuito reinicia los datos de la demo al reiniciar el servicio o publicar otra versión. Puedes eliminar el servicio desde su configuración al terminar la revisión.

Para iniciar otra demostración puedes usar una ruta nueva. Para comenzar con un catálogo sin datos de muestra, establece también `Mercado__DatosDemo=false` antes de ejecutar la aplicación. Esa opción se aplica al crear un archivo nuevo.

```powershell
$env:Mercado__RutaDatos = Join-Path $env:TEMP ("mesa-vecina-demo-" + [guid]::NewGuid() + ".json")
dotnet run --no-launch-profile --urls http://127.0.0.1:5049
```

## Recorrido de demostración

1. Con **Luis**, abre **Planificador**. Pide **100 raciones**, elige **Vegetariano** y fija el presupuesto en **$84**. La compra más económica combina 40 raciones de Cocina de Ana y 60 de Verde Mangle.
2. Sube a **$150** para comparar escenarios o baja a **$80** para ver la alternativa parcial y los **$4** adicionales necesarios. Con **500 raciones** y la misma categoría verás el déficit de inventario.
3. Marca los lotes de Cocina de Ana y Verde Mangle en **Ofertas del catálogo** para observar los cambios en **Selección manual**. Pulsa **Revisar reserva** y comprueba los lotes, el precio y el retiro en el diálogo. **Confirmar reserva** registra un pedido por lote.
4. Abre **Recomendaciones** con Luis y con **Camila** para comparar sus historiales. Con **Sofía** puedes ver la clasificación general de una compradora nueva.
5. Abre **Estadísticas** con Luis. Filtra por periodo y añade un presupuesto para comparar gasto y saldo. Las reservas aparecen en las estadísticas tras su entrega.
6. Desde el perfil **Administración**, registra un local o crea una publicación con vendedor, local, cantidad y horario. En el catálogo puedes reservarla como comprador. Luego cambia al vendedor asociado, abre el pedido y marca la entrega. Los dos participantes pueden enviar su calificación.

En **Planificador**, marca **Solo saludables** para filtrar las ofertas a los tres platos de esa categoría. Juntos cubren 100 raciones por $135.75.

## Pruebas

```powershell
dotnet test Pruebas/MesaVecina.Pruebas.csproj
```

Las pruebas usan archivos temporales y reloj fijo. Cubren el optimizador frente a enumeración exhaustiva, importes decimales, recomendaciones, validación, horarios, roles, antifalsificación, migración y reservas simultáneas. La prueba de navegador requiere Node.js 20 o posterior y Chrome. Inicia Mesa Vecina con una ruta nueva y ejecuta los comandos en otra terminal.

```powershell
npm ci --prefix Pruebas/Navegador
npm test --prefix Pruebas/Navegador
```

Puedes establecer `MESA_URL` para otro puerto y `MESA_CANAL_NAVEGADOR=msedge` para Microsoft Edge. La prueba del navegador reserva dos lotes de la demo.

La verificación del 14 de diciembre de 2026 pasó las 16 pruebas de xUnit y el recorrido en Chrome. Se comprobó el simulador en escritorio y con un ancho de pantalla de 390 px.

## Documentación técnica

- [Arquitectura, datos, algoritmos y decisiones](docs/diseno.md)
- [Diagnóstico, fases y evaluación de mejoras de Jira](docs/plan.md)

La aplicación conserva el JSON local y los perfiles de demostración. Se ejecuta con una sola instancia por archivo. El selector de perfiles permite representar a compradores, vendedores y administración durante la demostración.
