/*
 * Guardia de rutas: cada página protegida indica sus roles en <body data-roles>
 * y el script que debe arrancar en <body data-script>.
 */
"use strict";

(async function () {
    const roles = (document.body.dataset.roles || "")
        .split(",").map(r => r.trim()).filter(Boolean);

    if (!await protegerPagina(roles)) return;

    const script = document.body.dataset.script;
    if (script) {
        const elemento = document.createElement("script");
        elemento.src = script;
        document.body.appendChild(elemento);
    }
})();
