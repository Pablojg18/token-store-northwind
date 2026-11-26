"use strict";

const listado = document.getElementById("listado");
const botonCrear = document.getElementById("btnCrear");
const htmlBoton = botonCrear.innerHTML;
const panelAlta = document.getElementById("formularioAlta");
let editandoId = null;

/** El mismo panel sirve para alta y para edición (solo Admin). */
function mostrarAlta(visible, empleado = null) {
    editandoId = empleado ? empleado.employeeId : null;
    panelAlta.hidden = !visible;

    document.getElementById("tituloFormulario").textContent =
        editandoId ? "Editar tripulante" : "Alta de usuario interno";
    document.getElementById("labelPassword").textContent =
        editandoId ? "Contraseña (vacío para no cambiarla)" : "Contraseña inicial";

    const password = document.getElementById("txtPassword");
    password.required = !editandoId;
    password.value = "";

    const rol = document.getElementById("selRol");
    rol.disabled = Boolean(editandoId);
    rol.value = editandoId ? (empleado.rol || "Empleado") : "Empleado";

    if (empleado) {
        document.getElementById("txtNombre").value = empleado.nombreEmpleado || "";
        document.getElementById("txtApellido").value = empleado.apellidoEmpleado || "";
        document.getElementById("txtEmail").value = empleado.email || "";
        document.getElementById("txtTitulo").value = empleado.title || "";
        document.getElementById("txtTelefono").value = empleado.homePhone || "";
    } else {
        document.getElementById("formEmpleado").reset();
        rol.value = "Empleado";
    }

    botonCrear.innerHTML = editandoId
        ? '<i class="bi bi-check2 me-1"></i>Guardar cambios'
        : htmlBoton;
    document.getElementById("formEmpleado").classList.remove("was-validated");
    aplicarErrores([], document.getElementById("formEmpleado"));
    if (visible) document.getElementById("txtNombre").focus();
}

document.getElementById("btnMostrarFormulario").addEventListener("click", () => mostrarAlta(true));
document.getElementById("btnOcultarFormulario").addEventListener("click", () => mostrarAlta(false));

async function cargar() {
    try {
        const empleados = await fetchAutenticado("/api/empleados");
        listado.replaceChildren();
        if (!empleados.length) {
            const fila = document.createElement("tr");
            const celda = document.createElement("td");
            celda.colSpan = 6;
            celda.className = "text-muted small py-3";
            celda.textContent = "Todavía no hay empleados registrados.";
            fila.appendChild(celda);
            listado.appendChild(fila);
            return;
        }

        empleados.forEach(empleado => {
            const fila = document.createElement("tr");
            [empleado.employeeId, empleado.nombre, empleado.title || "—",
                empleado.email || "—", empleado.homePhone || "—"]
                .forEach(valor => {
                    const celda = document.createElement("td");
                    celda.textContent = valor;
                    fila.appendChild(celda);
                });

            const acciones = document.createElement("td");
            if (obtenerRol() === "Admin") {
                const editar = document.createElement("button");
                editar.type = "button";
                editar.className = "btn btn-sm btn-outline-primary";
                editar.textContent = "Editar";
                editar.setAttribute("aria-label", `Editar a ${empleado.nombre}`);
                editar.addEventListener("click", () => {
                    mostrarAlta(true, empleado);
                    panelAlta.scrollIntoView({ behavior: "smooth", block: "start" });
                });
                acciones.appendChild(editar);
            } else {
                acciones.textContent = "—";
            }
            fila.appendChild(acciones);
            listado.appendChild(fila);
        });
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

document.getElementById("formEmpleado").addEventListener("submit", async event => {
    event.preventDefault();
    const formulario = event.target;
    if (!formulario.checkValidity()) {
        formulario.classList.add("was-validated");
        return;
    }

    const datosComunes = {
        nombre: document.getElementById("txtNombre").value.trim(),
        apellido: document.getElementById("txtApellido").value.trim(),
        email: document.getElementById("txtEmail").value.trim(),
        titulo: document.getElementById("txtTitulo").value.trim() || null,
        telefono: document.getElementById("txtTelefono").value.trim() || null
    };

    botonCrear.disabled = true;
    botonCrear.textContent = editandoId ? "Guardando…" : "Creando…";

    try {
        let datos;
        if (editandoId) {
            // El rol y la contraseña NO se envían: el endpoint de Admin solo
            // acepta datos personales y el id viene de la ruta.
            datos = await fetchAutenticado(`/api/auth/empleados/${editandoId}/perfil`, {
                method: "PUT",
                body: JSON.stringify(datosComunes)
            });
            const nuevaPassword = document.getElementById("txtPassword").value;
            if (nuevaPassword) {
                await fetchAutenticado(`/api/auth/empleados/${editandoId}/password`, {
                    method: "PATCH", body: JSON.stringify({ password: nuevaPassword })
                });
            }
        } else {
            const rol = document.getElementById("selRol").value;
            datos = await fetchAutenticado(
                rol === "Admin" ? "/api/auth/registro-admin" : "/api/auth/registro-empleado", {
                    method: "POST",
                    body: JSON.stringify({
                        ...datosComunes,
                        password: document.getElementById("txtPassword").value
                    })
                });
        }

        mostrarAlta(false);
        mostrarMensaje("mensaje", datos.mensaje, "success");
        await cargar();
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger", error.errores, formulario);
    } finally {
        botonCrear.disabled = false;
        botonCrear.innerHTML = editandoId
            ? '<i class="bi bi-check2 me-1"></i>Guardar cambios'
            : htmlBoton;
    }
});

cargar();
