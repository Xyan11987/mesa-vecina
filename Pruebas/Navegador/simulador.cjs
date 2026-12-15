"use strict";

const assert = require("node:assert/strict");
const { chromium } = require(process.env.MESA_PLAYWRIGHT || "playwright-core");
const base = process.env.MESA_URL || "http://127.0.0.1:5049";

async function probar() {
    const navegador = await chromium.launch({
        channel: process.env.MESA_CANAL_NAVEGADOR || "chrome",
        headless: true
    });
    try {
        const pagina = await navegador.newPage({ viewport: { width: 1440, height: 920 } });
        const errores = [];
        const confirmaciones = [];
        pagina.on("pageerror", error => errores.push(error.message));
        pagina.on("request", solicitud => {
            if (solicitud.url().endsWith("/Planificador/Confirmar")) confirmaciones.push(solicitud.url());
        });

        await pagina.goto(base);
        await pagina.getByRole("heading", { name: /Comida casera/ }).waitFor();
        await pagina.getByRole("link", { name: "Locales", exact: true }).click();
        await pagina.getByRole("heading", { name: "Verde Mangle" }).waitFor();
        await pagina.getByRole("link", { name: "Planificador", exact: true }).click();
        await pagina.getByText("Resultados actualizados.", { exact: true }).waitFor();
        await pagina.evaluate(() => { window.mesaPruebaCarga = true; });
        const ofertas = pagina.getByRole("region", { name: "Ofertas del catálogo" });
        const vegetariano = pagina.getByRole("checkbox", { name: "Vegetariano", exact: true });
        const saludables = pagina.getByRole("checkbox", { name: "Solo saludables", exact: true });
        await vegetariano.check();
        await saludables.check();
        await pagina.getByText("Resultados actualizados.", { exact: true }).waitFor();
        assert.equal(await vegetariano.isChecked(), false);
        assert.equal(await ofertas.getByRole("cell", { name: "Saludable", exact: true }).count(), 3);
        assert.equal(await ofertas.locator("tbody tr").count(), 3);

        const presupuesto = pagina.getByLabel("Presupuesto máximo (USD)");
        await presupuesto.fill("");
        await pagina.getByText("Completa la cantidad y el presupuesto con valores válidos.").waitFor();
        await presupuesto.fill("84");
        await vegetariano.check();
        await pagina.getByText("Resultados actualizados.", { exact: true }).waitFor();
        assert.equal(await saludables.isChecked(), false);
        assert.equal(await pagina.evaluate(() => window.mesaPruebaCarga), true);

        const ranking = pagina.getByRole("region", { name: "Recomendaciones de locales" });
        const primerLocal = ranking.locator("details").first();
        await primerLocal.locator("summary").click();
        assert.match(await primerLocal.getByRole("link").first().getAttribute("href"), /Catalogo\/Detalle\/\d+$/);

        for (const local of ["Cocina de Ana", "Verde Mangle"]) {
            const fila = ofertas.getByRole("row").filter({ hasText: local }).filter({ hasText: "Menú de verduras para grupos" });
            await fila.getByRole("checkbox").check();
        }
        const manual = pagina.getByRole("row").filter({ hasText: "Selección manual" });
        assert.match(await manual.innerText(), /84[,.]00/);
        const cocinaAna = ofertas.getByRole("row").filter({ hasText: "Cocina de Ana" })
            .filter({ hasText: "Menú de verduras para grupos" }).getByRole("checkbox");
        await cocinaAna.uncheck();
        assert.match(await manual.innerText(), /49[,.]00/);
        assert.equal(await manual.getByRole("button", { name: "Revisar reserva" }).isDisabled(), true);
        await cocinaAna.check();
        assert.equal(confirmaciones.length, 0);
        await manual.getByRole("button", { name: "Revisar reserva" }).click();
        await pagina.getByRole("dialog").waitFor();
        assert.equal(confirmaciones.length, 0);
        await pagina.getByRole("button", { name: "Volver a la simulación" }).click();

        await pagina.setViewportSize({ width: 390, height: 844 });
        assert.equal(await pagina.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
        await manual.getByRole("button", { name: "Revisar reserva" }).click();
        const [respuesta] = await Promise.all([
            pagina.waitForResponse(item => item.url().endsWith("/Planificador/Confirmar")),
            pagina.getByRole("button", { name: "Confirmar reserva", exact: true }).click()
        ]);
        assert.equal(respuesta.status(), 200, respuesta.ok() ? undefined : await respuesta.text());
        await pagina.getByRole("heading", { name: "Mis pedidos" }).waitFor();
        assert.equal(confirmaciones.length, 1);
        assert.equal(await pagina.getByRole("heading", { name: "Menú de verduras para grupos" }).count(), 2);

        await pagina.getByRole("link", { name: "Estadísticas" }).click();
        await pagina.getByRole("heading", { name: "Gasto mensual" }).waitFor();
        const tabla = pagina.getByRole("region", { name: "Locales más utilizados" });
        await tabla.getByRole("button", { name: "Gasto", exact: true }).click();
        assert.equal(await tabla.getByRole("columnheader", { name: "Gasto" }).getAttribute("aria-sort"), "ascending");
        assert.deepEqual(errores, []);
        console.log("Navegador: catálogo, locales, validación, selección, confirmación, móvil y estadísticas verificados.");
    } finally {
        await navegador.close();
    }
}

probar().catch(error => { console.error(error); process.exitCode = 1; });
