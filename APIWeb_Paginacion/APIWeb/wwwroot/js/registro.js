"use strict";

const formRegistro = document.getElementById("formRegistro");
const botonRegistrar = document.getElementById("btnRegistrar");
const htmlBoton = botonRegistrar.innerHTML;

async function cargarCaptcha() {
    try {
        const datos = await fetchPublico("/api/auth/captcha");
        document.getElementById("captchaId").value = datos.captchaId;
        document.getElementById("captchaPregunta").textContent = datos.pregunta;
        document.getElementById("txtCaptcha").value = "";
    } catch (error) {
        mostrarMensaje("mensaje", "No se pudo cargar la verificación. Recarga la página.", "danger");
    }
}

formRegistro.addEventListener("submit", async event => {
    event.preventDefault();
    if (!formRegistro.checkValidity()) {
        formRegistro.classList.add("was-validated");
        mostrarMensaje("mensaje", "Completa los campos obligatorios y la verificación antes de continuar.", "warning");
        formRegistro.querySelector(":invalid")?.focus();
        return;
    }

    const cuerpo = {
        empresa: document.getElementById("txtEmpresa").value.trim(),
        contacto: document.getElementById("txtContacto").value.trim() || null,
        email: document.getElementById("txtEmail").value.trim(),
        password: document.getElementById("txtPassword").value,
        direccion: document.getElementById("txtDireccion").value.trim() || null,
        ciudad: document.getElementById("txtCiudad").value.trim() || null,
        pais: document.getElementById("txtPais").value.trim() || null,
        telefono: document.getElementById("txtTelefono").value.trim() || null,
        captchaId: document.getElementById("captchaId").value,
        captchaRespuesta: document.getElementById("txtCaptcha").value.trim()
    };

    botonRegistrar.disabled = true;
    botonRegistrar.textContent = "Registrando…";
    mostrarMensaje("mensaje", "");
    aplicarErrores([], formRegistro);

    try {
        await fetchPublico("/api/auth/registro", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(cuerpo)
        });
        window.location.href = "login.html?registro=ok";
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger", error.errores, formRegistro);
        // El captcha se consume antes de validar duplicados: siempre se renueva.
        await cargarCaptcha();
    } finally {
        botonRegistrar.disabled = false;
        botonRegistrar.innerHTML = htmlBoton;
    }
});

cargarCaptcha();
