/*
 * Carrito de Token Store. Los invitados pueden llenarlo; la sesión se pide
 * solo al confirmar la compra. Antes de registrar la venta se muestra un
 * resumen y una verificación, y al terminar se imprime un ticket.
 */
"use strict";

const catalogo = document.getElementById("catalogo");
const cuerpoCarrito = document.getElementById("carrito");
const botonComprar = document.getElementById("btnComprar");
const totalElemento = document.getElementById("total");
const checkConfirmar = document.getElementById("chkConfirmar");
const resumenDetalle = document.getElementById("resumenDetalle");
const avisoCompra = document.getElementById("avisoCompra");
const modalConfirmar = new bootstrap.Modal(document.getElementById("confirmarModal"));
const money = valor => "$" + Number(valor ?? 0).toFixed(2);

let productos = [];
let perfil = null;

function leerCarrito() {
    try {
        return JSON.parse(sessionStorage.getItem(CLAVE_CARRITO)) || [];
    } catch (error) {
        return [];
    }
}

function guardarCarrito(carrito) {
    sessionStorage.setItem(CLAVE_CARRITO, JSON.stringify(carrito));
    pintarCarrito();
}

function actualizarContador() {
    const contador = document.getElementById("cartCount");
    if (contador) contador.textContent = leerCarrito().reduce((suma, linea) => suma + linea.cantidad, 0);
}

function agregarAlCarrito(producto, cantidad = 1) {
    cantidad = Number(cantidad);
    const stock = producto.unitsInStock ?? 0;
    const carrito = leerCarrito();
    const linea = carrito.find(item => item.productId === producto.productId);
    let error = "";
    if (!Number.isInteger(cantidad) || cantidad < 1) error = "Elige una cantidad entera de al menos 1.";
    else if (producto.discontinued || stock <= 0) error = "Este producto no está disponible.";
    else if ((linea?.cantidad ?? 0) + cantidad > stock) {
        const disponibles = Math.max(0, stock - (linea?.cantidad ?? 0));
        const avisoStock = `Solo hay ${stock} unidades de ${producto.productName}.`;
        if (disponibles === 0) error = avisoStock;
        else {
            const aceptar = window.confirm(`${avisoStock}\n¿Quieres agregar las ${disponibles} unidades disponibles?`);
            if (!aceptar) return false;
            cantidad = disponibles;
        }
    }
    if (error) {
        mostrarMensaje("mensaje", error, "warning");
        notificarCarrito(error, "warning");
        return false;
    }
    if (linea) linea.cantidad += cantidad;
    else carrito.push({ productId: producto.productId, nombre: producto.productName,
        precio: Number(producto.unitPrice ?? 0), cantidad, stock });
    guardarCarrito(carrito);
    const aviso = `${cantidad} × ${producto.productName} agregado al carrito.`;
    mostrarMensaje("mensaje", aviso, "success");
    notificarCarrito(aviso);
    return true;
}

function crearBotonCatalogo(producto) {
    const boton = document.createElement("button");
    boton.type = "button";
    boton.className = "btn btn-outline-success btn-sm mt-auto";

    if (esPersonal()) {
        boton.textContent = "Editar producto";
        boton.className = "btn btn-outline-primary btn-sm mt-auto";
        boton.addEventListener("click", () => {
            window.location.href = "index.html?editar=" + encodeURIComponent(producto.productId);
        });
    } else {
        const grupo = document.createElement("div");
        grupo.className = "selector-cantidad";
        const cantidad = crearSelectorCantidad(producto);
        boton.textContent = "Agregar";
        boton.disabled = producto.discontinued || (producto.unitsInStock ?? 0) <= 0;
        boton.addEventListener("click", () => agregarAlCarrito(producto, cantidad.input.value));
        grupo.append(cantidad.etiqueta, boton);
        return grupo;
    }
    return boton;
}

function pintarCatalogo() {
    catalogo.replaceChildren();
    productos
        .filter(p => !p.discontinued && (p.unitsInStock ?? 0) > 0)
        .slice(0, 4)
        .forEach(producto => {
            const tarjeta = document.createElement("div");
            tarjeta.className = "card-producto";

            const titulo = document.createElement("h3");
            titulo.textContent = producto.productName;

            const meta = document.createElement("p");
            meta.className = "meta";
            meta.textContent = `Stock: ${producto.unitsInStock ?? 0}`;

            const precio = document.createElement("p");
            precio.className = "precio";
            precio.textContent = money(producto.unitPrice);

            tarjeta.append(titulo, meta, precio, crearBotonCatalogo(producto));
            catalogo.appendChild(tarjeta);
        });
}

function textoResumen() {
    const carrito = leerCarrito();
    if (!carrito.length) return "Agrega tesoros para ver el resumen.";
    const lineas = carrito.map(linea =>
        `${linea.cantidad} × ${linea.nombre} — ${money(linea.precio * linea.cantidad)}`);
    const total = carrito.reduce((suma, linea) => suma + linea.precio * linea.cantidad, 0);
    return `${lineas.join("\n")}\nTotal: ${money(total)}`;
}

function pintarCarrito() {
    const carrito = leerCarrito();
    cuerpoCarrito.replaceChildren();

    let total = 0;
    carrito.forEach(linea => {
        const fila = document.createElement("tr");
        const nombre = document.createElement("td");
        nombre.textContent = linea.nombre;

        const cantidad = document.createElement("td");
        cantidad.className = "text-center";
        const menos = document.createElement("button");
        menos.type = "button";
        menos.className = "btn btn-sm btn-light me-1";
        menos.textContent = "−";
        menos.addEventListener("click", () => cambiarCantidad(linea.productId, -1));
        const numero = document.createElement("span");
        numero.textContent = " " + linea.cantidad + " ";
        const mas = document.createElement("button");
        mas.type = "button";
        mas.className = "btn btn-sm btn-light ms-1";
        mas.textContent = "+";
        mas.addEventListener("click", () => cambiarCantidad(linea.productId, 1));
        cantidad.append(menos, numero, mas);

        const subtotal = document.createElement("td");
        subtotal.textContent = money(linea.precio * linea.cantidad);

        const quitar = document.createElement("td");
        const botonQuitar = document.createElement("button");
        botonQuitar.type = "button";
        botonQuitar.className = "btn btn-sm btn-outline-danger";
        botonQuitar.textContent = "×";
        botonQuitar.setAttribute("aria-label", `Quitar ${linea.nombre}`);
        botonQuitar.addEventListener("click", () =>
            guardarCarrito(carrito.filter(item => item.productId !== linea.productId)));
        quitar.appendChild(botonQuitar);

        fila.append(nombre, cantidad, subtotal, quitar);
        cuerpoCarrito.appendChild(fila);
        total += linea.precio * linea.cantidad;
    });

    totalElemento.textContent = "Total: " + money(total);
    resumenDetalle.textContent = textoResumen().replaceAll("\n", " · ");
    resumenDetalle.style.whiteSpace = "normal";

    if (esPersonal()) {
        avisoCompra.textContent = "Tu rol es de gestión. El carrito es para clientes; usa Ventas para registrar una compra.";
    } else if (!obtenerToken()) {
        avisoCompra.textContent = "Puedes llenar el carrito como invitado. Te pediremos iniciar sesión al pagar.";
    } else {
        avisoCompra.textContent = "";
    }

    botonComprar.disabled = !carrito.length || !checkConfirmar.checked || esPersonal();
    actualizarContador();
}

function cambiarCantidad(productId, delta) {
    const carrito = leerCarrito();
    const linea = carrito.find(item => item.productId === productId);
    if (!linea) return;

    linea.cantidad += delta;
    if (linea.cantidad <= 0) {
        guardarCarrito(carrito.filter(item => item.productId !== productId));
        return;
    }
    if (linea.cantidad > linea.stock) {
        mostrarMensaje("mensaje", `Solo hay ${linea.stock} unidades de ${linea.nombre}.`, "warning");
        return;
    }
    guardarCarrito(carrito);
}

async function cargarProductos() {
    try {
        const datos = await fetchPublico("/api/products/buscar?p=1&size=48");
        productos = datos.items || [];
        pintarCatalogo();
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

async function cargarPerfil() {
    if (!obtenerToken()) return;
    try {
        perfil = await fetchAutenticado("/api/auth/perfil");
    } catch (error) {
        perfil = null;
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
        ["Correo", venta.correo || "—"],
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

botonComprar.addEventListener("click", () => {
    const carrito = leerCarrito();
    if (!carrito.length || esPersonal() || !checkConfirmar.checked) return;
    if (!exigirSesionParaComprar("carrito.html")) return;

    const resumen = document.getElementById("confirmarResumen");
    resumen.replaceChildren();
    const parrafo = document.createElement("p");
    parrafo.className = "mb-2";
    parrafo.textContent = "Revisa tu pedido antes de registrarlo:";
    const detalle = document.createElement("div");
    detalle.className = "p-3 rounded resumen-compra";
    detalle.textContent = textoResumen();
    detalle.style.whiteSpace = "pre-line";
    resumen.append(parrafo, detalle);
    modalConfirmar.show();
});

document.getElementById("btnConfirmarCompra").addEventListener("click", async () => {
    const carrito = leerCarrito();
    if (!carrito.length || esPersonal()) return;

    const boton = document.getElementById("btnConfirmarCompra");
    boton.disabled = true;
    boton.textContent = "Procesando…";
    document.getElementById("resultado").hidden = true;

    try {
        const datos = await fetchAutenticado("/api/ventas", {
            method: "POST",
            body: JSON.stringify({
                items: carrito.map(linea => ({ productId: linea.productId, cantidad: linea.cantidad }))
            })
        });

        guardarCarrito([]);
        checkConfirmar.checked = false;
        modalConfirmar.hide();

        const venta = datos.venta;
        const resultado = document.getElementById("resultado");
        resultado.textContent = `Venta #${venta.ventaId} registrada. Total: ${money(venta.total)}`;
        resultado.hidden = false;
        mostrarMensaje("mensaje", datos.mensaje, "success");
        mostrarTicket(venta);
        await cargarProductos();
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
        modalConfirmar.hide();
    } finally {
        boton.innerHTML = '<i class="bi bi-bag-check me-1"></i>Sí, confirmar compra';
        boton.disabled = false;
        pintarCarrito();
    }
});

checkConfirmar.addEventListener("change", pintarCarrito);

pintarCarrito();
cargarProductos();
cargarPerfil();
