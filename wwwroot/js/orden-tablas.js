"use strict";

document.querySelectorAll("table[data-ordenable]").forEach(tabla => {
    const columnas = Array.from(tabla.tHead.rows[0].cells);
    const cuerpo = tabla.tBodies[0];
    columnas.forEach((columna, indice) => {
        const boton = document.createElement("button");
        boton.type = "button";
        boton.className = "enlace";
        boton.textContent = columna.textContent;
        columna.replaceChildren(boton);
        boton.addEventListener("click", () => {
            const descendente = columna.getAttribute("aria-sort") === "ascending";
            columnas.forEach(item => item.removeAttribute("aria-sort"));
            columna.setAttribute("aria-sort", descendente ? "descending" : "ascending");
            const factor = descendente ? -1 : 1;
            const filas = Array.from(cuerpo.rows);
            filas.sort((a, b) => {
                const izquierda = a.cells[indice], derecha = b.cells[indice];
                const diferencia = izquierda.dataset.numero != null && derecha.dataset.numero != null
                    ? Number(izquierda.dataset.numero) - Number(derecha.dataset.numero)
                    : izquierda.textContent.trim().localeCompare(derecha.textContent.trim(), "es", { numeric: true });
                return factor * diferencia;
            });
            cuerpo.append(...filas);
        });
    });
});
