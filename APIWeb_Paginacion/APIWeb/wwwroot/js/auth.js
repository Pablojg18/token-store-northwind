/*
 * Módulo de autenticación del front de Token Store.
 * Guarda el JWT en sessionStorage, protege rutas por rol y centraliza fetch.
 * La seguridad real está en la API: esto solo mejora la experiencia de usuario.
 */
"use strict";

// Respaldo anti-clickjacking: las cabeceras HTTP son la defensa principal.
if (window.top === window.self) {
    document.documentElement.style.display = "block";
} else {
    window.top.location = window.self.location;
}

// Las claves se conservan para no perder la sesión de versiones anteriores.
const CLAVE_TOKEN = "northwind_token";
const CLAVE_ROL = "northwind_rol";
const CLAVE_NOMBRE = "northwind_nombre";
const CLAVE_RETORNO = "northwind_retorno";
const CLAVE_CARRITO = "northwind_carrito";

function apiBase() {
    return window.API_BASE || "";
}

function guardarSesion(datos) {
    sessionStorage.setItem(CLAVE_TOKEN, datos.token);
    sessionStorage.setItem(CLAVE_ROL, datos.rol || "");
    sessionStorage.setItem(CLAVE_NOMBRE, datos.nombre || "");
}

function obtenerToken() {
    return sessionStorage.getItem(CLAVE_TOKEN);
}

function obtenerRol() {
    return sessionStorage.getItem(CLAVE_ROL) || "";
}

function obtenerNombre() {
    return sessionStorage.getItem(CLAVE_NOMBRE) || "";
}

async function cerrarSesion(conConfirmacion = false) {
    if (conConfirmacion && !confirm("¿Abandonar el barco? Cerraremos tu sesión actual.")) return;
    const token = obtenerToken();
    if (token) {
        try { await fetch(apiBase() + "/api/auth/logout", { method: "POST", headers: { Authorization: "Bearer " + token } }); }
        catch { /* La cookie de navegación también caduca y se valida en el servidor. */ }
    }
    [CLAVE_TOKEN, CLAVE_ROL, CLAVE_NOMBRE].forEach(c => sessionStorage.removeItem(c));
    window.location.href = "home.html";
}

function tokenVencido() {
    const token = obtenerToken();
    if (!token) return true;
    try {
        const payload = JSON.parse(atob(token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/")));
        return !payload.exp || payload.exp * 1000 <= Date.now();
    } catch (error) {
        return true;
    }
}

/** Devuelve false y redirige si la página requiere otro rol. */
async function protegerPagina(rolesPermitidos = []) {
    // "Invitado" permite entrar sin sesión; la compra sigue exigiendo login.
    const permiteInvitado = rolesPermitidos.includes("Invitado");
    const sinSesion = tokenVencido();

    if (sinSesion && !permiteInvitado) {
        const vuelta = window.location.pathname.split("/").pop() + window.location.search;
        sessionStorage.setItem(CLAVE_RETORNO, vuelta);
        window.location.href = "login.html";
        return false;
    }

    let rol = "";
    if (!sinSesion) {
        try {
            const respuesta = await fetch(apiBase() + "/api/auth/perfil", { headers: headersAutenticados() });
            if (!respuesta.ok) { await cerrarSesion(); return false; }
            const perfil = await respuesta.json();
            rol = perfil.rol;
            sessionStorage.setItem(CLAVE_ROL, rol);
            sessionStorage.setItem(CLAVE_NOMBRE, perfil.nombre || "");
        } catch { window.location.href = "login.html"; return false; }
    }
    if (rolesPermitidos.length && !permiteInvitado && !rolesPermitidos.includes(rol)) {
        window.location.href = "acceso-denegado.html";
        return false;
    }

    configurarMenu(rol);
    return true;
}

function headersAutenticados(extra = {}) {
    const cabeceras = { ...extra };
    const token = obtenerToken();
    if (token) cabeceras["Authorization"] = "Bearer " + token;
    return cabeceras;
}

async function leerRespuesta(respuesta) {
    const texto = await respuesta.text();
    if (!texto) return null;
    try {
        return JSON.parse(texto);
    } catch (error) {
        return { mensaje: texto };
    }
}

/** Normaliza los errores de validación para mostrar campo + mensaje. */
function errorDe(respuesta, datos) {
    const lista = (datos?.errores || []).map(item =>
        typeof item === "string"
            ? { campo: "", mensaje: item }
            : { campo: item.campo || "", mensaje: item.mensaje || "" }
    ).filter(e => e.mensaje);

    const mensaje = datos?.primerError || lista[0]?.mensaje || datos?.mensaje || datos?.message ||
        "No se pudo completar la operación.";
    return Object.assign(new Error(mensaje), {
        status: respuesta.status,
        datos,
        errores: lista
    });
}

/** Marca el input correspondiente a cada campo devuelto por la API. */
function aplicarErrores(errores = [], formulario = null) {
    const ambito = formulario || document;
    ambito.querySelectorAll(".is-invalid").forEach(input => input.classList.remove("is-invalid"));
    ambito.querySelectorAll(".error-campo").forEach(feedback => feedback.remove());

    const alias = {
        CaptchaRespuesta: "txtCaptcha", CaptchaId: "captchaId",
        Email: "txtEmail", Password: "txtPassword", PasswordActual: "txtPasswordActual",
        Empresa: "txtEmpresa", Contacto: "txtContacto", Direccion: "txtDireccion",
        Ciudad: "txtCiudad", Pais: "txtPais", Telefono: "txtTelefono",
        Nombre: "txtNombre", Apellido: "txtApellido", Titulo: "txtTitulo",
        TelefonoEmpleado: "txtTelefonoEmpleado",
        companyName: "empresa", contactName: "contacto", address: "direccion",
        city: "ciudad", country: "pais", phone: "telefono"
    };

    errores.forEach(error => {
        const campo = error.campo || "";
        const nombre = campo.split(".").pop();
        const mayuscula = nombre.charAt(0).toUpperCase() + nombre.slice(1);
        const miniscula = mayuscula.charAt(0).toLowerCase() + mayuscula.slice(1);
        const ids = [alias[campo], alias[nombre], nombre, "txt" + mayuscula,
            "campo-" + nombre, "campo-" + miniscula, "sel" + mayuscula,
            "txt" + nombre, "txtNueva" + mayuscula, "txt" + mayuscula + "Nueva"].filter(Boolean);
        const input = ids.map(id => ambito.querySelector("#" + id)).find(Boolean) ||
            ambito.querySelector(`[name="${nombre}"]`) ||
            ambito.querySelector(`[name="${miniscula}"]`);
        if (!input) return;

        input.classList.add("is-invalid");
        const contenedor = input.parentElement;
        if (!contenedor) return;
        let feedback = contenedor.querySelector(".invalid-feedback");
        if (!feedback) {
            feedback = document.createElement("div");
            feedback.className = "invalid-feedback error-campo";
            contenedor.appendChild(feedback);
        }
        feedback.textContent = error.mensaje;
    });
}

/** Llamadas públicas (login, registro, captcha). */
async function fetchPublico(url, opciones = {}) {
    const respuesta = await fetch(apiBase() + url, opciones);
    const datos = await leerRespuesta(respuesta);
    if (!respuesta.ok) throw errorDe(respuesta, datos);
    return datos;
}

/** Llamadas protegidas: agrega Bearer y trata 401/403. */
async function fetchAutenticado(url, opciones = {}) {
    const opcionesCopia = { ...opciones, headers: headersAutenticados(opciones.headers || {}) };
    if (opcionesCopia.body && !opcionesCopia.headers["Content-Type"]) {
        opcionesCopia.headers["Content-Type"] = "application/json";
    }

    const respuesta = await fetch(apiBase() + url, opcionesCopia);
    const datos = await leerRespuesta(respuesta);

    if (respuesta.status === 401) {
        cerrarSesion();
        throw new Error("Inicia sesión para continuar.");
    }
    if (respuesta.status === 403) {
        throw Object.assign(new Error("No tienes permiso para realizar esta acción."),
            { status: 403, datos });
    }
    if (!respuesta.ok) throw errorDe(respuesta, datos);
    return datos;
}

/** Muestra u oculta enlaces según el rol; "Invitado" aparece solo sin sesión. */
function configurarMenu(rol) {
    const menu = document.getElementById("menu");
    if (menu && !menu.querySelector('[data-entity="categories"]')) {
        const referencia = menu.querySelector('a[href="index.html"]');
        let anterior = referencia;
        for (const [entidad, titulo, icono] of [
            ["categories", "Categorías", "bi-tags"],
            ["suppliers", "Proveedores", "bi-truck"]
        ]) {
            const enlace = document.createElement("a");
            enlace.href = "index.html?entidad=" + entidad;
            enlace.className = "nav-link";
            enlace.dataset.roles = "Admin";
            enlace.hidden = true;
            const imagen = document.createElement("i");
            imagen.className = "bi " + icono;
            const texto = document.createElement("span");
            texto.textContent = titulo;
            enlace.append(imagen, texto);
            if (anterior) anterior.after(enlace);
            else menu.appendChild(enlace);
            anterior = enlace;
        }
    }
    const haySesion = Boolean(obtenerToken());
    document.querySelectorAll("body *[data-roles]").forEach(elemento => {
        const permitidos = (elemento.dataset.roles || "").split(",").map(r => r.trim()).filter(Boolean);
        if (permitidos.includes("Invitado")) elemento.hidden = haySesion;
        else elemento.hidden = permitidos.length > 0 && !permitidos.includes(rol);
    });

    const botonSalir = document.getElementById("btnCerrarSesion");
    if (botonSalir && !botonSalir.dataset.salidaConfigurada) {
        botonSalir.dataset.salidaConfigurada = "1";
        botonSalir.addEventListener("click", () => cerrarSesion(true));
    }

    const nombre = document.getElementById("nombreUsuario");
    if (nombre) nombre.textContent = obtenerNombre() || rol || "Invitado";
    marcarPaginaActiva();
}

/** Resalta el enlace del sidebar que coincide con la página actual. */
function marcarPaginaActiva() {
    const actual = window.location.pathname.split("/").pop() || "home.html";
    document.querySelectorAll(".sidebar .nav-link").forEach(link => {
        const destino = (link.getAttribute("href") || "").split("/").pop();
        const esGestion = actual === "index.html" && link.dataset.entity === "products";
        link.classList.toggle("active", esGestion || (destino && destino === actual));
    });
}

/** Escribe mensajes usando textContent: nunca HTML con datos del servidor. */
function mostrarMensaje(id, mensaje, tipo = "danger", errores = null, formulario = null) {
    const elemento = document.getElementById(id);
    if (!elemento) return;
    elemento.textContent = mensaje || "";
    elemento.className = `alert alert-${tipo} py-2 px-3 small`;
    elemento.hidden = !mensaje;
    if (errores) aplicarErrores(errores, formulario);
}

function irAlInicioSegunRol() {
    return "home.html";
}

/** Empleados y administradores gestionan la tienda; no compran en el carrito. */
function esPersonal() {
    return ["Empleado", "Admin"].includes(obtenerRol());
}

/** Fecha de venta en hora de CDMX, con textual del servidor cuando viene. */
function formatearFechaToken(venta) {
    if (!venta) return "—";
    if (venta.fechaTexto && venta.fechaTexto !== "—") return venta.fechaTexto;
    if (!venta.fecha) return "—";
    return new Intl.DateTimeFormat("es-MX", {
        timeZone: "America/Mexico_City",
        day: "2-digit", month: "2-digit", year: "numeric",
        hour: "2-digit", minute: "2-digit"
    }).format(new Date(venta.fecha));
}

/** Los invitados pueden llenar el carrito; la sesión se pide solo al pagar. */
function exigirSesionParaComprar(retorno = "carrito.html") {
    if (obtenerToken() && !tokenVencido()) return true;
    sessionStorage.setItem(CLAVE_RETORNO, retorno);
    window.location.href = "login.html";
    return false;
}

// Mostrar/ocultar contraseñas. Delegación externa: la CSP prohíbe onclick inline.
document.addEventListener("click", event => {
    const boton = event.target.closest("button[data-password-target]");
    if (!boton) return;
    const input = document.getElementById(boton.dataset.passwordTarget);
    if (!input) return;
    const visible = input.type === "password";
    input.type = visible ? "text" : "password";
    const icono = boton.querySelector("i");
    if (icono) icono.className = visible ? "bi bi-eye-slash" : "bi bi-eye";
    boton.setAttribute("aria-label", visible ? "Ocultar contraseña" : "Mostrar contraseña");
    boton.setAttribute("aria-pressed", String(visible));
});

// Menú móvil compartido por todas las páginas con sidebar.
document.addEventListener("click", event => {
    const boton = event.target.closest("#btnMenu");
    if (!boton) return;
    event.preventDefault();
    document.getElementById("sidebar")?.classList.toggle("open");
});

window.AuthTokenStore = {
    CLAVE_CARRITO, guardarSesion, obtenerToken, obtenerRol, obtenerNombre, cerrarSesion,
    protegerPagina, headersAutenticados, fetchPublico, fetchAutenticado,
    configurarMenu, aplicarErrores, mostrarMensaje, irAlInicioSegunRol,
    esPersonal, formatearFechaToken, exigirSesionParaComprar
};


// Controles compartidos del carrito: cantidades explícitas y confirmación visible.
function crearSelectorCantidad(producto) {
    const etiqueta = document.createElement("label");
    etiqueta.textContent = "Cantidad ";
    const input = document.createElement("input");
    input.type = "number";
    input.className = "form-control form-control-sm";
    input.min = "1";
    input.max = String(Math.max(1, producto.unitsInStock ?? 0));
    input.step = "1";
    input.value = "1";
    input.required = true;
    input.setAttribute("aria-label", "Cantidad de " + producto.productName);
    etiqueta.appendChild(input);
    return { etiqueta, input };
}

function notificarCarrito(texto, tipo = "success") {
    let aviso = document.getElementById("avisoCarritoGlobal");
    if (!aviso) {
        aviso = document.createElement("div");
        aviso.id = "avisoCarritoGlobal";
        aviso.setAttribute("role", "status");
        aviso.setAttribute("aria-live", "polite");
        document.body.appendChild(aviso);
    }
    aviso.className = "alert aviso-carrito alert-" + tipo;
    aviso.textContent = texto;
    aviso.hidden = false;
    clearTimeout(notificarCarrito.temporizador);
    notificarCarrito.temporizador = setTimeout(() => { aviso.hidden = true; }, 4500);
}
