"use strict";

const formPerfil = document.getElementById("formPerfil");
const formPassword = document.getElementById("formPassword");
let perfilActual = null;

function asignar(id, valor) {
    const elemento = document.getElementById(id);
    if (elemento) elemento.value = valor ?? "";
}

function marcarErrores(error, formulario) {
    const errores = (error.errores || []).map(item => {
        if (item.campo === "Telefono" && perfilActual?.rol !== "Cliente") {
            return { ...item, campo: "TelefonoEmpleado" };
        }
        return item;
    });
    aplicarErrores(errores, formulario);
}

async function cargarPerfil() {
    try {
        perfilActual = await fetchAutenticado("/api/auth/perfil");
        asignar("txtEmail", perfilActual.email);
        asignar("txtRol", perfilActual.rol);
        asignar("txtNombre", perfilActual.nombreEmpleado);
        asignar("txtApellido", perfilActual.apellidoEmpleado);
        asignar("txtTitulo", perfilActual.titulo);
        asignar("txtTelefonoEmpleado", perfilActual.telefono);
        asignar("txtEmpresa", perfilActual.empresa);
        asignar("txtContacto", perfilActual.contacto);
        asignar("txtDireccion", perfilActual.direccion);
        asignar("txtCiudad", perfilActual.ciudad);
        asignar("txtPais", perfilActual.pais);
        asignar("txtTelefono", perfilActual.telefono);

        const esCliente = perfilActual.rol === "Cliente";
        document.querySelectorAll("[data-perfil]").forEach(seccion => {
            seccion.hidden = seccion.dataset.perfil !== (esCliente ? "cliente" : "empleado");
        });
    } catch (error) {
        mostrarMensaje("mensajePerfil", error.message, "danger");
    }
}

formPerfil.addEventListener("submit", async event => {
    event.preventDefault();
    if (!formPerfil.checkValidity()) {
        formPerfil.classList.add("was-validated");
        return;
    }

    const cuerpo = { email: document.getElementById("txtEmail").value.trim() };
    if (perfilActual?.rol === "Cliente") {
        Object.assign(cuerpo, {
            empresa: document.getElementById("txtEmpresa").value.trim(),
            contacto: document.getElementById("txtContacto").value.trim() || null,
            direccion: document.getElementById("txtDireccion").value.trim() || null,
            ciudad: document.getElementById("txtCiudad").value.trim() || null,
            pais: document.getElementById("txtPais").value.trim() || null,
            telefono: document.getElementById("txtTelefono").value.trim() || null
        });
    } else {
        Object.assign(cuerpo, {
            nombre: document.getElementById("txtNombre").value.trim() || null,
            apellido: document.getElementById("txtApellido").value.trim() || null,
            titulo: document.getElementById("txtTitulo").value.trim() || null,
            telefono: document.getElementById("txtTelefonoEmpleado").value.trim() || null
        });
    }

    const boton = document.getElementById("btnGuardarPerfil");
    boton.disabled = true;
    mostrarMensaje("mensajePerfil", "");
    aplicarErrores([], formPerfil);

    try {
        const datos = await fetchAutenticado("/api/auth/perfil", {
            method: "PUT",
            body: JSON.stringify(cuerpo)
        });
        sessionStorage.setItem(CLAVE_NOMBRE, datos.perfil?.nombre || perfilActual.nombre);
        configurarMenu(datos.perfil?.rol || perfilActual.rol);
        mostrarMensaje("mensajePerfil", datos.mensaje, "success");
        await cargarPerfil();
    } catch (error) {
        mostrarMensaje("mensajePerfil", error.message, "danger");
        marcarErrores(error, formPerfil);
    } finally {
        boton.disabled = false;
    }
});

formPassword.addEventListener("submit", async event => {
    event.preventDefault();
    if (!formPassword.checkValidity()) {
        formPassword.classList.add("was-validated");
        return;
    }

    const cuerpo = {
        passwordActual: document.getElementById("txtPasswordActual").value,
        password: document.getElementById("txtPasswordNueva").value
    };

    const boton = document.getElementById("btnCambiarPassword");
    boton.disabled = true;
    mostrarMensaje("mensajePassword", "");
    aplicarErrores([], formPassword);

    try {
        const datos = await fetchAutenticado("/api/auth/perfil/password", {
            method: "POST",
            body: JSON.stringify(cuerpo)
        });
        formPassword.reset();
        formPassword.classList.remove("was-validated");
        mostrarMensaje("mensajePassword", datos.mensaje, "success");
        await cerrarSesion();
    } catch (error) {
        mostrarMensaje("mensajePassword", error.message, "danger");
        marcarErrores(error, formPassword);
    } finally {
        boton.disabled = false;
    }
});

cargarPerfil();
