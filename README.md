# Mesa Vecina

Mesa Vecina es un prototipo de marketplace para **ventas puntuales de comida casera**. Cada publicación ofrece un lote, como cuatro empanadas, con un precio y un horario de retiro. El comprador lo reserva, el vendedor registra la entrega y ambos pueden calificarse.

## Cómo ejecutar el proyecto

1. Instala el SDK de .NET 9. Puedes comprobar que está disponible con `dotnet --list-sdks`.
2. Abre una terminal en la carpeta que contiene `MesaVecina.csproj` y ejecuta:

   ```powershell
   dotnet run --launch-profile http
   ```

3. Abre [http://localhost:5049](http://localhost:5049). El catálogo empieza con tres ofertas de ejemplo. Mantén abierta la terminal mientras usas el sitio.

## Cómo demostrar una venta completa

El menú de la esquina superior derecha cambia el perfil activo. **Luis** es el comprador inicial, **Ana** y **Mateo** son vendedores, y **Administración** gestiona las publicaciones en el panel.

1. **Publica como Administración.** En **Nueva publicación**, escribe «Empanadas de queso para retirar», describe el lote de cuatro unidades, elige **Salado**, pon un precio de **5.00**, indica el lugar y horario de retiro y selecciona a **Ana** como vendedora. Puedes usar la foto de empanadas que trae el proyecto.
2. **Comprueba el cambio en el catálogo.** Abre **Catálogo** y localiza tu oferta. Vuelve al panel, edita el precio a **6.00** y abre el catálogo para verificar el nuevo precio. Desde el mismo panel puedes ocultar y mostrar la publicación.
3. **Reserva como Luis.** Cambia de perfil, abre la oferta y pulsa **Reservar lote**. Aparece un pedido con estado **Reservado**. La sección de calificaciones indica cuándo estará disponible.
4. **Entrega como Ana.** Cambia a Ana, abre **Mis pedidos**, elige el pedido y pulsa **Marcar como entregado**. El estado pasa a **Entregado** y la oferta sale del catálogo.
5. **Califica desde los dos perfiles.** Como Ana, asigna de 1 a 5 a la fiabilidad de Luis. Cambia a Luis, abre el mismo pedido y asigna una puntuación al sabor y otra a la fiabilidad de Ana. Cada perfil puede consultar la calificación que envió y la que recibió en el detalle del pedido.

## Cómo está construido

El proyecto usa **ASP.NET Core MVC con C#**. Las páginas se generan en el servidor con **Razor**, que permite usar datos de C# dentro del HTML. El diseño se aplica con una hoja CSS local.

| Parte | Qué contiene |
| --- | --- |
| [Program.cs](Program.cs) | Inicia la aplicación, registra MVC y los servicios, habilita los archivos estáticos y define el catálogo como ruta inicial. |
| [Models](Models/) | Define las publicaciones, los pedidos, las valoraciones, los perfiles de demostración y los datos que reciben los formularios y las vistas. |
| [Views](Views/) | Contiene las pantallas Razor del catálogo, el panel y los pedidos. El [diseño compartido](Views/Shared/_Layout.cshtml) incluye la navegación y el selector de perfiles. |
| [Controllers](Controllers/) | Recibe las solicitudes del navegador. Administración gestiona ofertas, Catálogo las muestra, Pedidos recibe reservas, entregas y calificaciones, y Perfiles cambia el perfil activo. |
| [Mercado.cs](Servicios/Mercado.cs) | Aplica las reglas de negocio y prepara los datos que necesitan las pantallas. |
| [ArchivoMercado.cs](Servicios/ArchivoMercado.cs) | Lee y guarda los datos de la aplicación en un archivo JSON. |
| [wwwroot](wwwroot/) | Contiene la hoja de estilos y la imagen con cuatro fotografías generadas para el catálogo de muestra. |

### Qué ocurre al publicar

1. El navegador hace una solicitud `GET` a [AdministracionController.Crear](Controllers/AdministracionController.cs). El controlador comprueba que el perfil sea Administración y devuelve [la vista del formulario](Views/Administracion/Crear.cshtml).
2. Al pulsar **Publicar lote**, el navegador envía una solicitud `POST`. MVC copia los campos del formulario a un [PublicacionFormulario](Models/Formularios.cs) y valida requisitos como el título obligatorio y el rango del precio. Si hay errores, el controlador devuelve el formulario con mensajes.
3. Si el formulario es válido, `Mercado.GuardarPublicacion` comprueba que el vendedor sea un perfil de venta y que el precio tenga hasta dos decimales. Crea una publicación visible con un ID y le pide a `ArchivoMercado` que guarde el cambio.
4. El controlador redirige al panel. Cuando se abre el catálogo, [CatalogoController.Index](Controllers/CatalogoController.cs) consulta `Mercado.Catalogo` y pasa el resultado a la vista Razor. El panel y el catálogo leen del mismo archivo, así que ambos reflejan los precios guardados.

### Cómo se relacionan los datos

- **Publicación.** Guarda el lote, el precio, el retiro, el vendedor y la visibilidad. El catálogo muestra las publicaciones visibles, incluidas las reservadas, y retira las entregadas.
- **Pedido.** Guarda el ID de la publicación y los IDs de las dos personas. Copia el nombre del lote, el lugar y horario de retiro y el precio acordado en el momento de reservar. El pedido conserva esos datos si después se edita la publicación.
- **Valoración.** Guarda el ID del pedido, quién califica, quién recibe la calificación y los puntajes. El sabor se registra cuando califica el comprador. La reputación de cada perfil se calcula promediando las calificaciones recibidas.

### Dónde se aplican las reglas principales

En [Mercado.cs](Servicios/Mercado.cs), `Reservar` comprueba que la oferta esté visible y todavía carezca de un pedido. Si cumple, crea un pedido en estado `Reservado`. `Entregar` permite que el vendedor asociado cambie su pedido a `Entregado`. `Valorar` comprueba que el pedido esté entregado, que el autor sea uno de sus participantes y que aún pueda calificar. También valida los puntajes del 1 al 5.

Estas comprobaciones se hacen en el servidor. Por ejemplo, la vista oculta el formulario de calificación durante la reserva y el método `Valorar` vuelve a comprobar el estado al recibir la solicitud.

## Datos y perfiles de la demo

- Las ofertas iniciales se definen en [DatosMercado.cs](Servicios/DatosMercado.cs). El primer cambio válido crea `App_Data/mercado.json` con las publicaciones, los pedidos y las valoraciones. Los cambios siguen disponibles después de cerrar y volver a iniciar el proyecto.
- Un bloqueo en `ArchivoMercado` permite que solo una operación a la vez lea y actualice el archivo dentro de la aplicación. Así, dos solicitudes simultáneas no pueden reservar el mismo lote. La escritura usa un archivo temporal antes de reemplazar el JSON.
- El [selector de perfiles](Controllers/PerfilesController.cs) guarda el ID seleccionado en una cookie del navegador. Los perfiles fijos y el JSON local son decisiones del prototipo para poder demostrar el flujo en una sola computadora.

## Qué explicar durante la presentación

Empieza por el recorrido de una publicación del panel al catálogo. Abre `AdministracionController.Crear` y sigue la llamada a `Mercado.GuardarPublicacion`. Después muestra por qué la entrega habilita la calificación y revisa la condición correspondiente en `Mercado.Valorar`.

Una pregunta concreta para el profesor es «¿Le parece adecuado que el proyecto se centre en un lote por publicación y que la reputación se genere después de la entrega?».
