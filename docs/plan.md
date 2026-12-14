# Diagnóstico y alcance de Mesa Vecina 2.0

## Punto de partida

La rama `main` contenía el prototipo en ASP.NET Core MVC, .NET 9, Razor y CSS. Su compilación inicial terminó sin errores ni advertencias. El flujo principal ya permitía publicar, consultar, reservar, entregar y valorar. `Mercado` aplicaba las reglas y `ArchivoMercado` serializaba cambios de proceso sobre un JSON. Los importes acordados se conservaban en los pedidos, mientras que las cantidades y horarios se escribían en texto libre. Los perfiles eran seleccionables en el navegador. El proyecto Jira tenía 45 tickets, con los del prototipo ya en estado Listo.

La versión 2 está dirigida a compradores que planifican compras de varios lotes, vendedores que coordinan retiros y administración que registra establecimientos y ofertas. Un local es un establecimiento con identificador y vendedor propio. Cada oferta representa un lote que se reserva entero, y la ración expresa una equivalencia explícita del proveedor. El alcance técnico sigue la solicitud de desarrollo. La aprobación formal de esta especificación se registra por separado en MV-45.

## Implementación por fases

| Fase | Jira | Trabajo y verificación |
| --- | --- | --- |
| Modelo | MV-21 a MV-24, MV-45 | Cantidad, unidad, raciones, retiro estructurado, establecimientos y copia del pedido. Compatibilidad v1, respaldo y verificación del historial. |
| Optimización | MV-25 a MV-28 | Mochila 0/1 por cantidad y coste, escenarios viables y explicación del déficit. Contraste con búsqueda exhaustiva para inventarios pequeños. |
| Recomendaciones | MV-29 a MV-31 | Preferencias e historial por comprador, pesos y explicación, arranque general y desempates estables. |
| Simulador | MV-32 a MV-35 | Actualización sin recarga, selección manual, comparaciones, validación y reserva conjunta tras confirmación. |
| Estadísticas | MV-39 | Cálculo por periodo, indicadores, barras y tablas de precios y gasto observados. |
| Interfaz y calidad | MV-22, MV-36 a MV-38 | Directorio, filtros, navegación adaptable, datos demo y pruebas unitarias, HTTP y de navegador. |
| Evolución posterior | MV-40 a MV-44 | Evaluación de autenticación, almacenamiento relacional, escenarios, CSV y predicción. |

## Decisiones y mejoras evaluadas

### MV-40 · Autenticación y autorización

El selector de perfiles es adecuado para explicar la aplicación en clase. También permite que cualquier visitante elija una identidad, incluida la de administración. La versión aplica comprobaciones de rol y pertenencia para demostrar las reglas de acceso con perfiles activos y usa tokens antifalsificación en operaciones de escritura. Para cuentas de uso real, ASP.NET Core Identity podría proporcionar credenciales, sesiones y recuperación. Haría falta sustituir la selección libre por una cuenta autenticada, migrar los IDs de perfiles a cuentas y gestionar el registro y la asignación de roles. Los roles de comprador y vendedor podrían coexistir en una cuenta si el producto lo requiere.

### MV-41 · Persistencia relacional

El archivo actual permite una demo autocontenida y una migración aditiva. Su exclusión mutua protege las operaciones dentro de una instancia. Con varias instancias, un almacenamiento relacional permitiría integridad referencial, filtros indexados y confirmaciones transaccionales. El esquema conservaría `Local.VendedorId`, `Publicacion.LocalId`, `Pedido.CompradorId`, `Pedido.VendedorId` y las columnas del snapshot. Una restricción única sobre `Pedido.PublicacionId` garantizaría un pedido por lote y otra sobre `Valoracion(PedidoId, AutorId)` preservaría una valoración por participante. Un índice por comprador y fecha serviría al historial. Las preferencias tendrían una fila por comprador.

Una implementación con EF Core necesitaría seleccionar el proveedor y definir tipos de precio, zona horaria y versión de concurrencia. SQLite simplifica la instalación en una sola máquina y comparte su archivo entre procesos con límites de escritura. Un servidor relacional gestionado ofrece acceso multiinstancia y requiere operación, credenciales, copias de seguridad y monitorización. La importación arrancaría desde un respaldo en un entorno aislado, mantendría IDs y valores ausentes, verificaría recuentos, importes y referencias, y probaría las reservas concurrentes antes del cambio de origen. El proveedor y la migración se dejan para revisión.

### MV-42 y MV-43 · Escenarios guardados y CSV

Un escenario guardado debería conservar parámetros, el resultado y sus revisiones, además de propietario y fecha de cálculo. Su reutilización debe detectar precios vencidos u ofertas ya reservadas. Agregar esta función implica administrar nombres, eliminación y acceso por propietario. El comparador actual mantiene los cambios mientras la página está abierta.

Un CSV de simulación debería incluir fecha, presupuesto, cantidad, unidad, IDs de lotes, estado y coste, con encabezados que indiquen su origen. La exportación tendría que definir formato decimal y delimitador, y escapar valores de texto antes de abrirlos en una hoja de cálculo. Su prioridad es posterior al uso básico del comparador.

### MV-44 · Predicción de necesidades

El conjunto de demostración permite evaluar el flujo, pero su distribución está construida artificialmente. Un estudio con datos de uso podría comparar el último periodo y la mediana móvil de demanda por comprador, categoría y unidad frente a suavizado exponencial. La mediana tolera compras puntuales grandes. El suavizado responde antes a cambios de tendencia y necesita series más completas. La comparación requiere periodos ordenados, separación temporal entre entrenamiento y evaluación, y un error absoluto medio medido por categoría y unidad. Conviene fijar el horizonte con compradores y medir primero cuánta continuidad temporal tienen sus pedidos. La validación empírica queda pendiente de datos reales.

### Rendimiento

El planificador agrupa pedidos y valoraciones para consultar el catálogo mediante índices en memoria. La búsqueda de combinaciones limita estados y transiciones, con un cálculo exacto de viabilidad y coste mínimo como respaldo. Si el catálogo supera el volumen de la demo, el siguiente paso medible es perfilar filtros, lectura de JSON, latencia de la búsqueda y escrituras antes de cambiar la persistencia o ajustar los límites.
