"use strict";

const listado = document.getElementById("listado");
const modal = new bootstrap.Modal(document.getElementById("detalleModal"));
const money = valor => "$" + Number(valor ?? 0).toFixed(2);

async function cargar() {
    const cliente = document.getElementById("txtCliente").value.trim();
    const desde = document.getElementById("txtDesde").value;
    const hasta = document.getElementById("txtHasta").value;
    const parametros = new URLSearchParams({ p: "1", size: "50" });
    if (cliente) parametros.set("clienteId", cliente);
    if (desde) parametros.set("desde", desde);
    if (hasta) parametros.set("hasta", hasta);

    try {
        const datos = await fetchAutenticado("/api/ventas?" + parametros.toString());
        listado.replaceChildren();

        datos.items.forEach(venta => {
            const fila = document.createElement("tr");
            const valores = [
                "#" + venta.ventaId,
                formatearFechaToken(venta),
                venta.cliente || venta.clienteId || "—",
                venta.empleadoId ? "#" + venta.empleadoId : "Web",
                venta.items.map(i => `${i.producto} × ${i.cantidad}`).join(", ")
            ];

            valores.forEach(valor => {
                const celda = document.createElement("td");
                celda.textContent = valor;
                fila.appendChild(celda);
            });

            const total = document.createElement("td");
            total.className = "text-end fw-bold";
            total.textContent = money(venta.total);
            fila.appendChild(total);

            const acciones = document.createElement("td");
            const boton = document.createElement("button");
            boton.type = "button";
            boton.className = "btn btn-sm btn-outline-primary";
            boton.innerHTML = '<i class="bi bi-eye"></i>';
            boton.title = "Ver detalle";
            boton.addEventListener("click", () => mostrarDetalle(venta));
            acciones.appendChild(boton);
            fila.appendChild(acciones);

            listado.appendChild(fila);
        });

        document.getElementById("resumen").textContent =
            `Mostrando ${datos.items.length} de ${datos.total} ventas.`;
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

function mostrarDetalle(venta) {
    document.getElementById("detalleTitulo").textContent = "Venta #" + venta.ventaId;
    const contenedor = document.getElementById("detalleContenido");
    contenedor.replaceChildren();

    const lista = document.createElement("ul");
    lista.className = "list-unstyled mb-3";
    venta.items.forEach(item => {
        const elemento = document.createElement("li");
        elemento.textContent = `${item.producto} · ${item.cantidad} × ${money(item.precioUnitario)} = ${money(item.subtotal)}`;
        lista.appendChild(elemento);
    });

    const total = document.createElement("p");
    total.className = "fw-bold text-end mb-0";
    total.textContent = "Total: " + money(venta.total);

    contenedor.append(lista, total);
    modal.show();
}

document.getElementById("formFiltros").addEventListener("submit", event => {
    event.preventDefault();
    cargar();
});

cargar();
