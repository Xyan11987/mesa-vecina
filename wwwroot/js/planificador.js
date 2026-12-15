"use strict";

const obtener = id => document.getElementById(id);
const planificador = obtener("planificador");
const criterios = obtener("criterios");
const mensaje = obtener("estado-plan");
const dialogo = obtener("dialogo-compra");
const token = criterios.querySelector("[name=__RequestVerificationToken]").value;
const dolares = new Intl.NumberFormat("es-EC", { style: "currency", currency: "USD" });
const numeros = new Intl.NumberFormat("es-EC", { maximumFractionDigits: 1 });
const unitarios = new Intl.NumberFormat("es-EC", {
    style: "currency", currency: "USD", minimumFractionDigits: 2, maximumFractionDigits: 4
});
const seleccionado = new Set();
let simulacion;
let consultaActual;
let ofertasPorId = new Map();
let temporizador;
let solicitud;
let escenarioConfirmado;
let actualizado = false;

function consultar() {
    const hora = id => {
        const valor = obtener(id).value;
        return valor.length === 5 ? valor + ":00" : valor || null;
    };
    return {
        cantidad: obtener("cantidad").valueAsNumber,
        unidad: Number(obtener("unidad").value),
        presupuesto: obtener("presupuesto").valueAsNumber,
        prioridad: Number(obtener("prioridad").value),
        categorias: Array.from(criterios.querySelectorAll("[name=categoria]:checked"), campo => Number(campo.value)),
        dia: obtener("dia").value || null,
        desde: hora("desde"),
        hasta: hora("hasta")
    };
}

function validacion(consulta) {
    if (!criterios.checkValidity()) {
        return "Completa la cantidad y el presupuesto con valores válidos.";
    }
    if ((consulta.desde || consulta.hasta) &&
        (!consulta.dia || !consulta.desde || !consulta.hasta || consulta.desde >= consulta.hasta)) {
        return "Elige un día y un horario de retiro con inicio anterior al fin.";
    }
    return "";
}

async function enviar(url, datos, signal) {
    const respuesta = await fetch(url, {
        method: "POST",
        signal,
        headers: { "Content-Type": "application/json", RequestVerificationToken: token },
        body: JSON.stringify(datos)
    });
    const tipo = respuesta.headers.get("content-type") || "";
    const cuerpo = tipo.includes("json") ? await respuesta.json() : {};
    if (!respuesta.ok) {
        const validacionServidor = Object.values(cuerpo.errors || {}).flat().join(" ");
        const texto = cuerpo.mensaje || validacionServidor ||
            (respuesta.status === 403 ? "Cambia a un perfil comprador para continuar." : "No se pudo completar la solicitud.");
        const error = new Error(texto);
        error.codigo = respuesta.status;
        throw error;
    }
    return cuerpo;
}

function texto(contenido) {
    return document.createTextNode(String(contenido ?? "—"));
}

function fila(tabla, valores) {
    const renglon = tabla.insertRow();
    for (const valor of valores) {
        renglon.insertCell().append(valor instanceof Node ? valor : texto(valor));
    }
}

function vacio(tabla, columnas, mensajeVacio) {
    const celda = tabla.insertRow().insertCell();
    celda.colSpan = columnas;
    celda.textContent = mensajeVacio;
}

function distintivo(contenido, clase) {
    const etiqueta = document.createElement("span");
    etiqueta.className = "estado " + clase;
    etiqueta.textContent = contenido;
    return etiqueta;
}

const dinero = valor => dolares.format(valor);
const unitario = valor => valor == null ? "—" : unitarios.format(valor);
const porcentaje = valor => numeros.format(valor) + " %";
const reputacion = valor => valor == null || valor === 0 ? "—" : numeros.format(valor) + "/5";

function escenarioManual() {
    const lotes = Array.from(seleccionado, id => ofertasPorId.get(id));
    const suma = (campo, factor = 1) => lotes.reduce((total, oferta) => total + Math.round(oferta[campo] * factor), 0);
    const coste = suma("precio", 100);
    const presupuesto = Math.round(consultaActual.presupuesto * 100);
    const cantidad = suma("cantidad");
    const objetivo = consultaActual.cantidad;
    return {
        nombre: "Selección manual", lotes: Array.from(seleccionado), cantidad,
        coste: coste / 100, saldo: (presupuesto - coste) / 100,
        faltante: Math.max(0, objetivo - cantidad), excedente: Math.max(0, cantidad - objetivo),
        cobertura: 100 * cantidad / objetivo, presupuestoUtilizado: 100 * coste / presupuesto,
        precioUnitario: cantidad ? coste / 100 / cantidad : null,
        reputacion: cantidad ? lotes.reduce((total, oferta) => total + (oferta.reputacion || 0) * oferta.cantidad, 0) / cantidad : 0,
        viable: cantidad >= objetivo && coste <= presupuesto
    };
}

function botonEscenario(escenario) {
    const boton = document.createElement("button");
    boton.type = "button";
    boton.className = "enlace";
    boton.textContent = "Revisar reserva";
    boton.disabled = !escenario.viable || !actualizado;
    boton.addEventListener("click", () => {
        if (!actualizado) return;
        escenarioConfirmado = escenario;
        obtener("resumen-confirmacion").textContent =
            escenario.nombre + " · " + escenario.lotes.length + " lotes · " + dinero(escenario.coste);
        const lista = obtener("lista-confirmacion");
        lista.replaceChildren();
        for (const id of escenario.lotes) {
            const oferta = ofertasPorId.get(id);
            const elemento = document.createElement("li");
            elemento.textContent = oferta.nombre + " · " + oferta.local + " · " + dinero(oferta.precio) + " · " + oferta.retiro;
            lista.append(elemento);
        }
        dialogo.showModal();
    });
    return boton;
}

function mostrarEscenarios() {
    const resultado = simulacion.resultado;
    const escenarios = [...resultado.escenarios, escenarioManual()];
    if (resultado.parcial) escenarios.push(resultado.parcial);
    const orden = obtener("orden-escenarios").value;
    if (orden !== "prioridad") {
        const factor = orden === "reputacion" || orden === "cobertura" ? -1 : 1;
        escenarios.sort((izquierda, derecha) => factor * (izquierda[orden] - derecha[orden]));
    }
    const referencia = resultado.escenarios.find(escenario => escenario.nombre === "Menor precio")?.coste;
    const tabla = obtener("filas-escenarios");
    tabla.replaceChildren();
    for (const escenario of escenarios) {
        fila(tabla, [escenario.nombre, escenario.cantidad, dinero(escenario.coste), unitario(escenario.precioUnitario),
            porcentaje(escenario.presupuestoUtilizado), dinero(escenario.saldo), escenario.faltante, escenario.excedente,
            porcentaje(escenario.cobertura), reputacion(escenario.reputacion),
            referencia == null || !escenario.viable ? "—" : dinero((Math.round(escenario.coste * 100) - Math.round(referencia * 100)) / 100),
            botonEscenario(escenario)]);
    }
}

function mostrarAlternativas() {
    const tabla = obtener("filas-combos");
    tabla.replaceChildren();
    const { individuales, combinaciones } = simulacion.resultado;
    const alternativas = [...combinaciones, ...individuales];
    if (!alternativas.length) vacio(tabla, 10, "Sin alternativas con cobertura completa.");
    for (const escenario of alternativas) {
        const lotes = escenario.lotes.map(id => ofertasPorId.get(id));
        fila(tabla, [escenario.nombre, lotes.map(lote => lote.nombre).join(" · "),
            Array.from(new Set(lotes.map(lote => lote.local))).join(" · "), escenario.cantidad,
            dinero(escenario.coste), dinero(escenario.saldo), escenario.excedente,
            porcentaje(escenario.cobertura), numeros.format(escenario.puntuacion) + "/100", botonEscenario(escenario)]);
    }
}

function mostrarOfertas() {
    const tabla = obtener("filas-ofertas");
    tabla.replaceChildren();
    const orden = obtener("orden-lotes").value;
    const ofertas = [...simulacion.ofertas].sort((izquierda, derecha) => {
        if (orden === "reputacion") return (derecha.reputacion ?? -1) - (izquierda.reputacion ?? -1);
        if (orden === "elegibilidad") return Number(derecha.elegible) - Number(izquierda.elegible);
        return (izquierda[orden] ?? Infinity) - (derecha[orden] ?? Infinity);
    });
    if (!ofertas.length) vacio(tabla, 12, "No hay ofertas para las categorías seleccionadas.");
    for (const oferta of ofertas) {
        const casilla = document.createElement("input");
        casilla.type = "checkbox";
        casilla.setAttribute("aria-label", "Seleccionar " + oferta.nombre);
        casilla.checked = seleccionado.has(oferta.id);
        casilla.disabled = !oferta.elegible || !actualizado;
        casilla.addEventListener("change", () => {
            if (casilla.checked) seleccionado.add(oferta.id);
            else seleccionado.delete(oferta.id);
            mostrarEscenarios();
        });
        const estado = distintivo(oferta.disponibilidad,
            oferta.disponibilidad === "Disponible" ? "estado-disponible" :
            oferta.disponibilidad === "Reservada" ? "estado-reservado" : "estado-agotado");
        if (oferta.motivo) estado.title = oferta.motivo;
        const compatible = oferta.ajustaPresupuesto
            ? distintivo("Dentro del presupuesto", "estado-disponible")
            : distintivo("Supera el presupuesto", "estado-excede");
        const retiro = document.createElement("div");
        retiro.append(texto(oferta.retiro));
        if (oferta.motivo && oferta.disponibilidad === "Disponible") {
            const nota = document.createElement("small");
            nota.textContent = oferta.motivo;
            retiro.append(nota);
        }
        fila(tabla, [casilla, oferta.local, oferta.nombre, oferta.categoria, oferta.cantidad, oferta.unidad,
            dinero(oferta.precio), unitario(oferta.precioUnitario), reputacion(oferta.reputacion), estado, compatible, retiro]);
    }
}

function mostrarRanking() {
    const tabla = obtener("filas-ranking");
    tabla.replaceChildren();
    obtener("modo-recomendacion").textContent = simulacion.personalizado
        ? "Clasificación basada en tus pedidos entregados y en el catálogo actual."
        : "Recomendaciones generales. La personalización empieza con dos pedidos entregados.";
    if (!simulacion.locales.length) vacio(tabla, 7, "Sin locales con lotes compatibles.");
    for (const local of simulacion.locales) {
        const notas = local.reputacion;
        const media = notas.cantidad ? reputacion(((notas.sabor ?? notas.fiabilidad) + notas.fiabilidad) / 2) +
            " (" + notas.cantidad + ")" : "Sin valoraciones";
        const detalle = document.createElement("details");
        const resumen = document.createElement("summary");
        resumen.textContent = local.lotesDisponibles.length + " disponibles (" + local.lotesCompatibles + " compatibles)";
        const lista = document.createElement("ul");
        for (const lote of local.lotesDisponibles) {
            const elemento = document.createElement("li");
            const enlace = document.createElement("a");
            enlace.className = "enlace";
            enlace.href = planificador.dataset.detalle + "/" + lote.id;
            enlace.textContent = lote.nombre;
            elemento.append(enlace);
            if (!lote.compatible) elemento.append(" ", distintivo("Supera el presupuesto", "estado-excede"));
            lista.append(elemento);
        }
        detalle.append(resumen, lista);
        fila(tabla, [local.nombre, local.pedidosAnteriores, media, dinero(local.precioPromedio),
            numeros.format(local.puntuacion) + "/100", local.motivos.join(" · "), detalle]);
    }
}

function mostrarDiagnostico() {
    const { cantidadDisponible, presupuestoAdicional, escenarios, busquedaCompleta } = simulacion.resultado;
    const diagnostico = obtener("diagnostico-plan");
    const avisos = [];
    if (!escenarios.length) {
        if (cantidadDisponible < consultaActual.cantidad) {
            avisos.push("El inventario compatible suma " + cantidadDisponible + ". Faltan al menos " +
                (consultaActual.cantidad - cantidadDisponible) + " para cubrir la necesidad.");
        } else if (presupuestoAdicional != null) {
            avisos.push("Añade " + dinero(presupuestoAdicional) + " al presupuesto para cubrir la cantidad.");
        }
        if (!simulacion.resultado.parcial) {
            avisos.push("El presupuesto y los filtros actuales no permiten seleccionar un lote compatible.");
        }
    }
    if (!busquedaCompleta) {
        avisos.push("La búsqueda comparativa llegó a su límite. Se verificó la viabilidad y el menor coste; los demás escenarios son aproximados.");
    }
    diagnostico.textContent = avisos.join(" ");
    diagnostico.hidden = avisos.length === 0;
}

async function actualizar() {
    const consulta = consultar();
    const error = validacion(consulta);
    actualizado = false;
    obtener("resultados-plan").hidden = true;
    if (error) {
        mensaje.textContent = error;
        return;
    }
    const actual = new AbortController();
    solicitud = actual;
    mensaje.textContent = "Calculando escenarios…";
    try {
        const datos = await enviar(planificador.dataset.simular, consulta, actual.signal);
        if (actual.signal.aborted) return;
        const primeraSimulacion = !simulacion;
        simulacion = datos;
        consultaActual = consulta;
        ofertasPorId = new Map(datos.ofertas.map(oferta => [oferta.id, oferta]));
        let descartados = 0;
        for (const id of seleccionado) {
            if (!ofertasPorId.get(id)?.elegible) {
                seleccionado.delete(id);
                descartados++;
            }
        }
        actualizado = true;
        mostrarDiagnostico();
        mostrarEscenarios();
        mostrarAlternativas();
        mostrarOfertas();
        mostrarRanking();
        obtener("resultados-plan").hidden = false;
        if (primeraSimulacion && window.location.hash === "#comparador") obtener("comparador").scrollIntoView();
        mensaje.textContent = descartados
            ? "Resultados actualizados. Se quitaron " + descartados + " lotes que ya no son compatibles."
            : "Resultados actualizados.";
    } catch (errorSolicitud) {
        if (!actual.signal.aborted) mensaje.textContent = errorSolicitud.message;
    }
}

function programarActualizacion(demora) {
    solicitud?.abort();
    actualizado = false;
    clearTimeout(temporizador);
    mensaje.textContent = "Actualizando criterios…";
    temporizador = setTimeout(actualizar, demora);
}

criterios.addEventListener("input", evento => {
    const campo = evento.target;
    if (campo.name === "categoria" && campo.checked) {
        const saludable = obtener("solo-saludables");
        for (const otra of criterios.querySelectorAll("[name=categoria]:checked")) {
            if (otra !== campo && (otra === saludable || campo === saludable)) {
                otra.checked = false;
            }
        }
    }
    programarActualizacion(250);
});
criterios.addEventListener("submit", evento => {
    evento.preventDefault();
    programarActualizacion(0);
});
obtener("orden-escenarios").addEventListener("change", mostrarEscenarios);
obtener("orden-lotes").addEventListener("change", mostrarOfertas);
obtener("guardar-preferencias").addEventListener("click", async () => {
    const consulta = consultar();
    const error = validacion(consulta);
    if (error) {
        mensaje.textContent = error;
        return;
    }
    try {
        const respuesta = await enviar(planificador.dataset.preferencias, consulta);
        mensaje.textContent = respuesta.mensaje;
    } catch (errorSolicitud) {
        mensaje.textContent = errorSolicitud.message;
    }
});
obtener("confirmar-compra").addEventListener("click", async evento => {
    if (!actualizado || !escenarioConfirmado?.viable) return;
    const boton = evento.currentTarget;
    const cancelar = obtener("cancelar-compra");
    boton.disabled = cancelar.disabled = true;
    const lotes = escenarioConfirmado.lotes.map(id => {
        const oferta = ofertasPorId.get(id);
        return { id, precio: oferta.precio, revision: oferta.revision };
    });
    try {
        const confirmacion = await enviar(planificador.dataset.confirmar, {
            consulta: consultaActual, lotes, compradorId: simulacion.compradorId
        });
        window.location.assign(confirmacion.destino);
    } catch (errorCompra) {
        dialogo.close();
        mensaje.textContent = errorCompra.message;
        if (errorCompra.codigo === 409) {
            actualizado = false;
            mostrarEscenarios();
            mostrarAlternativas();
        }
    } finally {
        boton.disabled = cancelar.disabled = false;
    }
});
actualizar();
