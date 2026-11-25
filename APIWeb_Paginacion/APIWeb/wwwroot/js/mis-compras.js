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
            celda.colSpan = 4;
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

            fila.append(id, fecha, productos, total);
            listado.appendChild(fila);
        });
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

cargar();
