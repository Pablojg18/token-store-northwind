"use strict";

const formLogin = document.getElementById("formLogin");
const botonEntrar = document.getElementById("btnEntrar");
const htmlBoton = botonEntrar.innerHTML;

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

formLogin.addEventListener("submit", async event => {
    event.preventDefault();
    if (!formLogin.checkValidity()) {
        formLogin.classList.add("was-validated");
        mostrarMensaje("mensaje", "Completa los campos obligatorios y la verificación antes de continuar.", "warning");
        formLogin.querySelector(":invalid")?.focus();
        return;
    }

    const cuerpo = {
        email: document.getElementById("txtEmail").value.trim(),
        password: document.getElementById("txtPassword").value,
        captchaId: document.getElementById("captchaId").value,
        captchaRespuesta: document.getElementById("txtCaptcha").value.trim()
    };

    botonEntrar.disabled = true;
    botonEntrar.textContent = "Entrando…";
    mostrarMensaje("mensaje", "");
    aplicarErrores([], formLogin);

    try {
        const datos = await fetchPublico("/api/auth/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(cuerpo)
        });

        guardarSesion(datos);
        const retorno = sessionStorage.getItem(CLAVE_RETORNO) || "";
        sessionStorage.removeItem(CLAVE_RETORNO);
        window.location.href = retorno || irAlInicioSegunRol();
    } catch (error) {
        const mensaje = error.message;
        mostrarMensaje("mensaje", mensaje, "danger", error.errores, formLogin);
        // El captcha es de un solo uso: se renueva tras cualquier intento fallido.
        if ([400, 401, 423, 429].includes(error.status)) await cargarCaptcha();
    } finally {
        botonEntrar.disabled = false;
        botonEntrar.innerHTML = htmlBoton;
    }
});

if (new URLSearchParams(window.location.search).has("registro")) {
    mostrarMensaje("mensaje", "Cuenta creada correctamente. Ya puedes entrar.", "success");
}

cargarCaptcha();
