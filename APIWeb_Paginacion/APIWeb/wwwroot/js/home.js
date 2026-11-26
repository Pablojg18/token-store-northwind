/*
 * Portada de Token Store: catálogo público con categorías, búsqueda, detalle
 * y carrito en sessionStorage. El pago sigue protegido por la API.
 */
"use strict";

const catalogo = document.getElementById("catalogo");
const estadoHome = document.getElementById("estadoHome");
const btnMas = document.getElementById("btnMas");
const resumenCatalogo = document.getElementById("resumenCatalogo");
const modalDetalle = new bootstrap.Modal(document.getElementById("detalleModal"));

let categoriaActiva = null;
let termino = "";
let pagina = 1;
let cargando = false;
let productoDetalle = null;
const tamanioPagina = 12;

function leerCarrito() {
    try {
        return JSON.parse(sessionStorage.getItem(CLAVE_CARRITO)) || [];
    } catch (error) {
        return [];
    }
}

function actualizarContador() {
    const contador = document.getElementById("cartCount");
    if (contador) contador.textContent = leerCarrito().reduce((suma, linea) => suma + linea.cantidad, 0);
}

function guardarCarrito(carrito) {
    sessionStorage.setItem(CLAVE_CARRITO, JSON.stringify(carrito));
    actualizarContador();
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
        mostrarMensaje("mensajeHome", error, "warning");
        notificarCarrito(error, "warning");
        return false;
    }
    if (linea) linea.cantidad += cantidad;
    else carrito.push({ productId: producto.productId, nombre: producto.productName,
        precio: Number(producto.unitPrice ?? 0), cantidad, stock });
    guardarCarrito(carrito);
    const aviso = `${cantidad} × ${producto.productName} agregado al carrito.`;
    mostrarMensaje("mensajeHome", aviso, "success");
    notificarCarrito(aviso);
    return true;
}

function crearBotonAccion(producto) {
    const boton = document.createElement("button");
    boton.type = "button";
    boton.className = "btn btn-brand btn-sm";

    if (esPersonal()) {
        boton.textContent = "Editar producto";
        boton.title = "Abrir este producto en la gestión del catálogo";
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

function crearTarjeta(producto) {
    const tarjeta = document.createElement("article");
    tarjeta.className = "card-producto";

    if (producto.imageUrl) {
        const imagen = document.createElement("img");
        imagen.className = "imagen-tesoro";
        imagen.src = producto.imageUrl;
        imagen.alt = "";
        imagen.loading = "lazy";
        tarjeta.appendChild(imagen);
    } else {
        const sinImagen = document.createElement("div");
        sinImagen.className = "sin-imagen";
        sinImagen.textContent = "🗝️";
        tarjeta.appendChild(sinImagen);
    }

    const titulo = document.createElement("h3");
    titulo.textContent = producto.productName;
    tarjeta.appendChild(titulo);

    const meta = document.createElement("p");
    meta.className = "meta small";
    meta.textContent = [producto.categoria, producto.quantityPerUnit].filter(Boolean).join(" · ") || "Sin presentación";
    tarjeta.appendChild(meta);

    const stock = document.createElement("p");
    stock.className = "meta small mb-1";
    stock.textContent = producto.discontinued ? "No disponible" : `${producto.unitsInStock ?? 0} unidades`;
    tarjeta.appendChild(stock);

    const precio = document.createElement("p");
    precio.className = "precio";
    precio.textContent = "$" + Number(producto.unitPrice ?? 0).toFixed(2);
    tarjeta.appendChild(precio);

    const acciones = document.createElement("div");
    acciones.className = "d-flex gap-2";

    const ver = document.createElement("button");
    ver.type = "button";
    ver.className = "btn btn-outline-secondary btn-sm";
    ver.textContent = "Ver";
    ver.addEventListener("click", () => abrirDetalle(producto.productId));

    acciones.append(ver, crearBotonAccion(producto));
    tarjeta.appendChild(acciones);
    return tarjeta;
}

async function abrirDetalle(id) {
    try {
        const producto = await fetchPublico("/api/products/" + encodeURIComponent(id));
        productoDetalle = producto;
        document.getElementById("detalleTitulo").textContent = producto.productName;
        document.getElementById("detalleNombre").textContent = producto.productName;
        document.getElementById("detalleCategoria").textContent = producto.categoria || "—";
        document.getElementById("detalleProveedor").textContent = producto.proveedor || "—";
        document.getElementById("detallePresentacion").textContent = producto.quantityPerUnit || "—";
        document.getElementById("detalleDescripcion").textContent = producto.descripcionCategoria || "Sin descripción";
        document.getElementById("detallePrecio").textContent = "$" + Number(producto.unitPrice ?? 0).toFixed(2);
        document.getElementById("detalleStock").textContent = producto.discontinued ? "No disponible" : (producto.unitsInStock ?? 0);

        const imagen = document.getElementById("detalleImagen");
        if (producto.imageUrl) {
            imagen.src = producto.imageUrl;
            imagen.hidden = false;
        } else {
            imagen.removeAttribute("src");
            imagen.hidden = true;
        }

        const botonDetalle = document.getElementById("btnAgregarDetalle");
        botonDetalle.textContent = esPersonal() ? "Editar producto" : "Agregar al carrito";
        botonDetalle.disabled = !esPersonal() &&
            (producto.discontinued || (producto.unitsInStock ?? 0) <= 0);
        const cantidadDetalle = document.getElementById("cantidadDetalle");
        cantidadDetalle.value = "1";
        cantidadDetalle.max = String(Math.max(1, producto.unitsInStock ?? 0));
        cantidadDetalle.parentElement.hidden = esPersonal();
        modalDetalle.show();
    } catch (error) {
        mostrarMensaje("mensajeHome", error.message, "danger");
    }
}

async function cargarCategorias() {
    const contenedor = document.getElementById("categorias");
    try {
        const categorias = await fetchPublico("/api/categories");
        contenedor.replaceChildren();

        const todas = document.createElement("button");
        todas.type = "button";
        todas.className = "cat-chip activa";
        todas.textContent = "Todo el botín";
        todas.addEventListener("click", () => seleccionarCategoria(null, null, todas));
        contenedor.appendChild(todas);

        categorias.forEach(categoria => {
            const boton = document.createElement("button");
            boton.type = "button";
            boton.className = "cat-chip";
            boton.textContent = categoria.categoryName;
            boton.title = categoria.description || "";
            boton.addEventListener("click", () => seleccionarCategoria(categoria.categoryId, categoria.categoryName, boton));
            contenedor.appendChild(boton);
        });
    } catch (error) {
        contenedor.textContent = "No se pudieron cargar las categorías.";
    }
}

function seleccionarCategoria(id, nombre, boton) {
    categoriaActiva = id;
    termino = nombre || "";
    document.getElementById("txtBuscarHome").value = "";
    document.querySelectorAll("#categorias .cat-chip").forEach(chip => chip.classList.remove("activa"));
    boton?.classList.add("activa");
    document.getElementById("tituloCatalogo").textContent = nombre ? `Tesoros de ${nombre}` : "Tesoros destacados";
    cargarProductos(true);
}

async function cargarProductos(reiniciar = false) {
    if (cargando) return;
    if (reiniciar) {
        pagina = 1;
        catalogo.replaceChildren();
    }

    cargando = true;
    estadoHome.textContent = "Cargando tesoros…";
    btnMas.hidden = true;

    try {
        const consulta = new URLSearchParams({ p: String(pagina), size: String(tamanioPagina) });
        if (termino.trim()) consulta.set("q", termino.trim());

        const datos = await fetchPublico("/api/products/buscar?" + consulta.toString());
        (datos.items || []).forEach(producto => catalogo.appendChild(crearTarjeta(producto)));

        if (!catalogo.childElementCount) {
            estadoHome.textContent = "No hay tesoros con esos criterios. Prueba otra búsqueda.";
        } else {
            estadoHome.textContent = "";
        }

        const total = datos.total ?? catalogo.childElementCount;
        resumenCatalogo.textContent = `${total} ${total === 1 ? "tesoro encontrado" : "tesoros encontrados"}`;
        pagina++;
        btnMas.hidden = !datos.hasMore;
    } catch (error) {
        estadoHome.textContent = error.message;
    } finally {
        cargando = false;
    }
}

document.getElementById("formBusquedaHome").addEventListener("submit", event => {
    event.preventDefault();
    termino = document.getElementById("txtBuscarHome").value.trim();
    categoriaActiva = null;
    document.querySelectorAll("#categorias .cat-chip").forEach((chip, indice) =>
        chip.classList.toggle("activa", indice === 0));
    document.getElementById("tituloCatalogo").textContent = "Resultados de la búsqueda";
    cargarProductos(true);
});

document.getElementById("btnLimpiarHome").addEventListener("click", () => {
    document.getElementById("txtBuscarHome").value = "";
    seleccionarCategoria(null, null, document.querySelector("#categorias .cat-chip"));
});

btnMas.addEventListener("click", () => cargarProductos());

document.getElementById("btnAgregarDetalle").addEventListener("click", () => {
    if (!productoDetalle) return;
    if (esPersonal()) {
        window.location.href = "index.html?editar=" + encodeURIComponent(productoDetalle.productId);
        return;
    }
    if (agregarAlCarrito(productoDetalle, document.getElementById("cantidadDetalle").value)) modalDetalle.hide();
});

actualizarContador();
cargarCategorias();
cargarProductos();
