# Diseño de Mesa Vecina 2.0

## Arquitectura

ASP.NET Core MVC recibe solicitudes, valida modelos y renderiza vistas Razor. El planificador envía JSON con `fetch` y actualiza las tablas en el navegador. `ArchivoMercado` controla el acceso a un archivo JSON. La optimización se ejecuta sobre una copia de los datos, fuera del bloqueo de escritura.

```mermaid
flowchart LR
    Browser["Navegador · Razor y JavaScript"] --> MVC["Controladores MVC"]
    MVC --> Mercado["Mercado · catálogo, pedidos y preferencias"]
    MVC --> Plan["PlanificadorCompra"]
    MVC --> Stats["EstadisticasCompra"]
    Plan --> Rec["RecomendadorCompra"]
    Plan --> Opt["OptimizadorCompra"]
    Stats --> Mercado
    Mercado --> Archivo["ArchivoMercado"]
    Plan --> Archivo
    Archivo --> JSON[("mercado.json")]
```

## Modelo y compatibilidad

```mermaid
erDiagram
    PERFIL ||--o{ ESTABLECIMIENTO : gestiona
    ESTABLECIMIENTO o|--o{ PUBLICACION : ofrece
    PUBLICACION ||--o| PEDIDO : origina
    PERFIL ||--o{ PEDIDO : compra
    PERFIL ||--o{ PEDIDO : vende
    PEDIDO ||--o{ VALORACION : recibe
    PERFIL ||--o| PREFERENCIAS : configura
```

- Una publicación estructurada tiene local, categoría, cantidad entera positiva, unidad, raciones equivalentes opcionales, precio del lote, revisión y retiro con dirección, inicio y fin. El retiro se registra en hora de Ecuador continental (UTC−5). El horario solicitado y el del lote deben compartir tiempo disponible.
- Los gramos y mililitros permiten representar pesos y volúmenes con incrementos enteros. El sistema combina cantidades en la unidad solicitada. Solo convierte a raciones cuando el vendedor indica la equivalencia.
- Cada pedido nuevo copia título, categoría, cantidad, unidad, raciones, precio, local y retiro de la publicación. Guarda la fecha de reserva y posteriormente la de entrega. Los indicadores leen esa copia histórica.
- Si el JSON carece de la versión actual, la aplicación incorpora en memoria los locales iniciales por vendedor y relaciona sus publicaciones con ellos. Los datos del pedido anterior se conservan tal como estaban. Las fechas y cantidades ausentes quedan sin valor. Las publicaciones sin retiro o cantidad estructurados pueden seguir el flujo individual y requieren una actualización para entrar al planificador.
- Una lectura nunca reescribe el archivo. Antes de guardar el primer cambio sobre un JSON anterior se copia el original a `mercado.json.v1.bak`. Cada escritura prepara un archivo temporal en el mismo directorio y lo mueve a la ruta activa bajo el mismo bloqueo. La aplicación rechaza esquemas posteriores al que entiende.

## Optimización de lotes

Para cada lote compatible se decide si se compra una vez o se omite. Sea `xᵢ` una decisión binaria, `qᵢ` la cantidad y `pᵢ` el precio en centavos. Una selección viable satisface estas restricciones.

```text
Σ qᵢ xᵢ ≥ cantidad solicitada
Σ pᵢ xᵢ ≤ presupuesto en centavos
```

La primera búsqueda es una mochila 0/1 con estados dispersos `(cantidad acumulada, coste, es múltiple)`. Se procesan lotes por ID. En cada iteración se agregan estados a partir de la generación anterior, lo que impide volver a incluir el lote actual. Para cada estado se retiene la mejor suma ponderada de reputación y la mejor suma ponderada de recomendación. En estados con la misma cantidad y coste, esos dos valores bastan para determinar los cinco objetivos.

```mermaid
flowchart TD
    A["Filtrar por inventario, categoría, unidad y retiro"] --> B["Iniciar estado cantidad 0 y coste 0"]
    B --> C["Procesar un lote sobre los estados anteriores"]
    C --> D{"¿Búsqueda completada dentro del límite?"}
    D -- Sí --> E{"¿Hay una selección viable?"}
    D -- No --> F["Calcular menor coste por cantidad · añadir alternativas voraces"]
    E -- No --> F
    E -- Sí --> G["Elegir alternativas individuales y conjuntas"]
    F --> H["Mostrar alternativas válidas o el déficit calculado"]
```

- **Menor precio** minimiza el coste. **Mejor reputación** maximiza la media de reputación ponderada por cantidad. **Menor excedente** minimiza la cantidad sobrante. **Mayor uso del presupuesto** maximiza el gasto hasta el límite indicado.
- **Mejor equilibrio** maximiza `0.50 × recomendación/100 + 0.30 × (1 − coste/presupuesto) + 0.20 × objetivo/cantidad`. La prioridad del formulario ordena primero el escenario elegido. Los empates usan coste, cantidad o reputación según el criterio y el orden estable de procesamiento.
- Para evitar búsquedas largas, la búsqueda por cantidad y coste se limita a 45.000 estados y 450.000 transiciones. Su coste es `O(nS)` en tiempo y hasta `O(nS)` en memoria por los enlaces de reconstrucción, con `n` lotes y un máximo de `S` estados por iteración. Los candidatos se gestionan en un diccionario. Las comparaciones globales son exactas cuando la búsqueda termina dentro del límite.
- Al alcanzar el límite o faltar una solución, una segunda mochila guarda el menor coste por cantidad y recorta el eje de cantidades al objetivo. Recorre el eje en orden descendente para usar cada lote una vez. Consume `O(nQ)` tiempo y `O(Q)` posiciones de tabla, con hasta `O(nQ)` enlaces de reconstrucción en el peor caso y `Q` limitado a 50.000. Calcula el menor coste exacto, la mayor cobertura posible dentro del presupuesto y el dinero adicional cuando hay inventario suficiente. Tras alcanzar el límite de la primera búsqueda, se añaden alternativas voraces por reputación, puntuación y coste unitario. Esas alternativas cumplen las restricciones y la interfaz avisa que la comparación puede ser aproximada.

### Métricas

| Métrica | Cálculo |
| --- | --- |
| Precio unitario de un lote | Precio total dividido por su cantidad en la unidad mostrada. |
| Precio medio de un escenario | Coste total dividido por la cantidad total. |
| Saldo | Presupuesto máximo menos coste. |
| Uso del presupuesto | Coste dividido por presupuesto y multiplicado por 100. |
| Cobertura | Cantidad total dividida por el objetivo y multiplicada por 100. Puede superar 100 %. |
| Excedente y faltante | Parte positiva de cantidad menos objetivo y de objetivo menos cantidad, respectivamente. |
| Diferencia de coste | Coste del escenario viable menos coste del escenario viable más económico. |

C# guarda y calcula importes con `decimal`. El optimizador y la selección manual suman centavos enteros. El redondeo del coste unitario se aplica solo al mostrar resultados. Para comparar manualmente se vuelve a usar la unidad seleccionada.

## Recomendaciones explicables

El ranking trabaja con lotes disponibles dentro del presupuesto, cuando se indica uno. Un local obtiene la mayor puntuación de sus lotes compatibles. Se usa el historial entregado del comprador actual. Con menos de dos pedidos se muestra la clasificación general. Las cantidades, categorías o fechas históricas ausentes se omiten en las señales que las necesitan.

| Señal | Peso por defecto | Valor de 0 a 1 |
| --- | ---: | --- |
| Reputación | 30 | Promedio de sabor y fiabilidad del local, dividido por 5. Sin valoraciones aporta 0. |
| Disponibilidad | 10 | Lotes disponibles con el filtro actual divididos por ese número más 2. |
| Valor por unidad | 20 | Mediana de precios unitarios comparables dividida por la suma de mediana y precio del lote. |
| Frecuencia | 16 | Pedidos personales entregados en ese local divididos por los pedidos entregados del comprador. |
| Categoría | 12 | Fracción de pedidos con esa categoría, entre las entregas con categoría conocida. |
| Valoraciones | 10 | Promedio de las notas del propio comprador para el local, dividido por 5. |
| Recencia | 8 | `1 / (1 + días desde la última compra / 90)`. |
| Precio habitual | 8 | Mediana personal de precio unitario para local, categoría y unidad, dividida por la suma de mediana y precio del lote. |

La puntuación es 100 veces la media ponderada de las señales que aplican. El ranking desempata por reputación, nombre e identificador estable. Las explicaciones muestran hasta tres señales principales y la compatibilidad con el presupuesto si se indicó. Los pesos se configuran en `appsettings.json`, bajo `Recomendaciones:Pesos`.

## Confirmación del simulador

```mermaid
sequenceDiagram
    participant U as Comprador
    participant C as Planificador
    participant M as Mercado
    participant J as Archivo JSON
    U->>C: Cambia parámetros o consulta escenarios
    C->>J: Lee catálogo, valoraciones y pedidos
    C-->>U: Devuelve escenarios y revisión de cada lote
    U->>U: Revisa y confirma la reserva
    U->>C: Envía lotes, precios esperados y parámetros
    C->>M: Valida perfil y solicitud
    M->>J: Bloquea lectura y escritura para confirmar
    alt Todos los lotes cumplen
        M->>J: Guarda todos los pedidos en una sola escritura
        C-->>U: Muestra Mis pedidos
    else Un lote cambió o la selección no cumple
        M-->>C: Devuelve el conflicto
        C-->>U: Pide actualizar la simulación
    end
```

El servidor comprueba rol, antifalsificación, comprador cotizado, IDs únicos, visibilidad, disponibilidad, retiro, precio y revisión. También vuelve a sumar cantidad y coste. Una reserva simultánea que comparte algún lote genera un conflicto para una de las solicitudes. Editar criterios o marcar casillas solo modifica la simulación. Guardar preferencias es una acción explícita que guarda unidad, categorías y prioridad del comprador.

## Analítica

Se usan pedidos entregados del comprador actual. El filtro de fechas es inclusivo y usa la fecha local de compra. La media unitaria es `gasto de los pedidos con esa unidad / cantidad de esos pedidos`. La distribución de categorías usa su parte del gasto registrado. La evolución mensual agrupa por alimento, categoría y unidad. La diferencia entre locales compara sus medias pagadas para el mismo nombre de alimento, categoría y unidad en el periodo. Estas diferencias describen precios observados y dependen de la cantidad de compras comparables.

Los gráficos de barras usan el elemento HTML `meter` con valores visibles. Las tablas se ordenan con JavaScript. Este enfoque funciona con la hoja de estilos existente y evita instalar una biblioteca de gráficos para dos visualizaciones simples.

## Límites

El archivo y el bloqueo son locales al proceso. Los compradores y vendedores de prueba se eligen en un selector accesible en el navegador. El precio mide lotes en USD y las ventanas de retiro son del mismo día. El optimizador trabaja con las publicaciones visibles y estructuradas ante el tamaño de catálogo previsto para la demo. Los nombres históricos se comparan sin distinguir mayúsculas, junto con categoría y unidad. No hay un identificador normalizado de producto entre locales.
