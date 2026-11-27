"use strict";

const listado = document.getElementById("listado");
const money = valor => "$" + Number(valor ?? 0).toFixed(2);

async function cargar() {
    try {
        const ventas = await fetchAutenticado("/api/ventas/mias");
        listado.replaceChildren();

        if (!ventas.length) {
            const fila = document.createElement("tr");
            const celda = document.createElement("td");
            celda.colSpan = 5;
            celda.className = "text-muted text-center";
            celda.textContent = "Todavía no tienes compras registradas.";
            fila.appendChild(celda);
            listado.appendChild(fila);
            return;
        }

        ventas.forEach(venta => {
            const fila = document.createElement("tr");

            const id = document.createElement("td");
            id.textContent = "#" + venta.ventaId;

            const fecha = document.createElement("td");
            fecha.textContent = formatearFechaToken(venta);

            const productos = document.createElement("td");
            productos.textContent = venta.items
                .map(item => `${item.producto} × ${item.cantidad}`).join(", ");

            const total = document.createElement("td");
            total.className = "text-end fw-bold";
            total.textContent = money(venta.total);

            const acciones = document.createElement("td");
            const boton = document.createElement("button");
            boton.type = "button";
            boton.className = "btn btn-outline-primary btn-sm";
            boton.textContent = "Ver ticket";
            boton.addEventListener("click", () => abrirTicket(venta.ventaId));
            acciones.appendChild(boton);
            fila.append(id, fecha, productos, total, acciones);
            listado.appendChild(fila);
        });
        const solicitado = new URLSearchParams(window.location.search).get("ticket");
        if (solicitado && ventas.some(v => String(v.ventaId) === solicitado)) await abrirTicket(solicitado);
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

function mostrarTicket(venta) {
    const contenedor = document.getElementById("ticketContenido");
    contenedor.replaceChildren();

    const titulo = document.createElement("h2");
    titulo.className = "h6";
    titulo.textContent = `Ticket #${venta.ventaId}`;
    contenedor.appendChild(titulo);

    const lista = document.createElement("dl");
    lista.className = "row mb-2 small";
    [
        ["Fecha", formatearFechaToken(venta)],
        ["Cliente", venta.cliente || "—"],
        ["Entrega", venta.direccionEnvio || "—"]
    ].forEach(([etiqueta, valor]) => {
        const dt = document.createElement("dt");
        dt.className = "col-sm-4";
        dt.textContent = etiqueta;
        const dd = document.createElement("dd");
        dd.className = "col-sm-8";
        dd.textContent = valor;
        lista.append(dt, dd);
    });
    contenedor.appendChild(lista);

    const items = document.createElement("ul");
    items.className = "list-unstyled small mb-2";
    (venta.items || []).forEach(item => {
        const li = document.createElement("li");
        li.textContent = `${item.cantidad} × ${item.producto} — ${money(item.subtotal)}`;
        items.appendChild(li);
    });
    contenedor.appendChild(items);

    const totalTicket = document.createElement("p");
    totalTicket.className = "fw-bold text-end";
    totalTicket.textContent = "Total: " + money(venta.total);
    contenedor.appendChild(totalTicket);

    const imprimir = document.createElement("button");
    imprimir.type = "button";
    imprimir.className = "btn btn-outline-secondary btn-sm";
    imprimir.textContent = "Guardar / imprimir ticket";
    imprimir.addEventListener("click", () => window.print());
    contenedor.appendChild(imprimir);

    document.getElementById("ticket").hidden = false;
}

async function abrirTicket(id) {
    try {
        const venta = await fetchAutenticado("/api/ventas/" + encodeURIComponent(id));
        mostrarTicket(venta);
        document.getElementById("ticket").scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

cargar();
