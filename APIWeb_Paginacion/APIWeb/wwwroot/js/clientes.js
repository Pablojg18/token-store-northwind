"use strict";

const listado = document.getElementById("listado");
const modal = new bootstrap.Modal(document.getElementById("editarModal"));
const modalPassword = new bootstrap.Modal(document.getElementById("passwordModal"));
let idEditando = null;
let idPassword = null;

function crearBoton(clase, icono, titulo, alPulsar) {
    const boton = document.createElement("button");
    boton.type = "button";
    boton.className = "btn btn-sm " + clase;
    boton.title = titulo;
    boton.innerHTML = `<i class="bi ${icono}"></i>`;
    boton.addEventListener("click", alPulsar);
    return boton;
}

async function cargar() {
    const q = document.getElementById("txtBuscar").value.trim();
    const activos = !document.getElementById("chkInactivos").checked;

    try {
        const datos = await fetchAutenticado(
            `/api/clientes?q=${encodeURIComponent(q)}&activos=${activos}&p=1&size=50`);
        listado.replaceChildren();

        datos.items.forEach(cliente => {
            const fila = document.createElement("tr");
            const valores = [cliente.customerId, cliente.companyName, cliente.contactName || "—",
                cliente.city || "—"];
            valores.forEach(valor => {
                const celda = document.createElement("td");
                celda.textContent = valor;
                fila.appendChild(celda);
            });

            const estado = document.createElement("td");
            const insignia = document.createElement("span");
            insignia.className = "badge " + (cliente.activo ? "text-bg-success" : "text-bg-secondary");
            insignia.textContent = cliente.activo ? "Activo" : "Inactivo";
            estado.appendChild(insignia);
            fila.appendChild(estado);

            const acciones = document.createElement("td");
            acciones.className = "text-end";
            acciones.appendChild(crearBoton("btn-outline-primary me-1", "bi-pencil", "Editar",
                () => abrirEdicion(cliente.customerId)));

            if (cliente.activo) {
                acciones.appendChild(crearBoton("btn-outline-danger me-1", "bi-person-dash", "Dar de baja",
                    () => darDeBaja(cliente)));
            } else if (obtenerRol() === "Admin") {
                acciones.appendChild(crearBoton("btn-outline-success me-1", "bi-person-check", "Reactivar",
                    () => reactivar(cliente)));
            }
            if (obtenerRol() === "Admin") {
                acciones.appendChild(crearBoton("btn-outline-warning", "bi-key", "Restablecer contraseña",
                    () => abrirPassword(cliente)));
            }
            fila.appendChild(acciones);
            listado.appendChild(fila);
        });
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

async function abrirEdicion(id) {
    try {
        const cliente = await fetchAutenticado(`/api/clientes/${encodeURIComponent(id)}`);
        idEditando = id;
        document.getElementById("empresa").value = cliente.companyName;
        document.getElementById("email").value = cliente.email || "";
        document.getElementById("contacto").value = cliente.contactName || "";
        document.getElementById("cargo").value = cliente.contactTitle || "";
        document.getElementById("direccion").value = cliente.address || "";
        document.getElementById("ciudad").value = cliente.city || "";
        document.getElementById("pais").value = cliente.country || "";
        document.getElementById("telefono").value = cliente.phone || "";
        document.getElementById("fax").value = cliente.fax || "";
        modal.show();
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

document.getElementById("formEditar").addEventListener("submit", async event => {
    event.preventDefault();
    const boton = document.getElementById("btnGuardarCliente");
    boton.disabled = true;

    const cuerpo = {
        companyName: document.getElementById("empresa").value.trim(),
        email: document.getElementById("email").value.trim() || null,
        contactName: document.getElementById("contacto").value.trim() || null,
        contactTitle: document.getElementById("cargo").value.trim() || null,
        address: document.getElementById("direccion").value.trim() || null,
        city: document.getElementById("ciudad").value.trim() || null,
        country: document.getElementById("pais").value.trim() || null,
        phone: document.getElementById("telefono").value.trim() || null,
        fax: document.getElementById("fax").value.trim() || null
    };

    try {
        await fetchAutenticado(`/api/clientes/${encodeURIComponent(idEditando)}`, {
            method: "PUT",
            body: JSON.stringify(cuerpo)
        });
        modal.hide();
        mostrarMensaje("mensaje", "Cliente actualizado correctamente.", "success");
        cargar();
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger", error.errores, event.target);
    } finally {
        boton.disabled = false;
    }
});

function abrirPassword(cliente) {
    idPassword = cliente.customerId;
    document.getElementById("passwordCliente").textContent =
        `${cliente.companyName} (${cliente.customerId})`;
    document.getElementById("txtNuevaPassword").value = "";
    document.getElementById("formPassword").classList.remove("was-validated");
    mostrarMensaje("mensajePassword", "");
    modalPassword.show();
}

document.getElementById("formPassword").addEventListener("submit", async event => {
    event.preventDefault();
    const formulario = event.target;
    if (!formulario.checkValidity()) {
        formulario.classList.add("was-validated");
        return;
    }
    const boton = document.getElementById("btnRestablecer");
    boton.disabled = true;
    try {
        await fetchAutenticado(`/api/clientes/${encodeURIComponent(idPassword)}/password`, {
            method: "PATCH",
            body: JSON.stringify({ password: document.getElementById("txtNuevaPassword").value })
        });
        modalPassword.hide();
        mostrarMensaje("mensaje", "Contraseña restablecida y cuenta desbloqueada.", "success");
    } catch (error) {
        mostrarMensaje("mensajePassword", error.message, "danger", error.errores, formulario);
    } finally {
        boton.disabled = false;
    }
});

async function darDeBaja(cliente) {
    if (!confirm(`¿Dar de baja a ${cliente.companyName}? Sus ventas se conservarán.`)) return;
    try {
        await fetchAutenticado(`/api/clientes/${encodeURIComponent(cliente.customerId)}`, { method: "DELETE" });
        mostrarMensaje("mensaje", "Cliente dado de baja. Sus ventas se conservan.", "success");
        cargar();
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

async function reactivar(cliente) {
    try {
        await fetchAutenticado(`/api/clientes/${encodeURIComponent(cliente.customerId)}/reactivar`,
            { method: "PATCH" });
        mostrarMensaje("mensaje", "Cliente reactivado.", "success");
        cargar();
    } catch (error) {
        mostrarMensaje("mensaje", error.message, "danger");
    }
}

document.getElementById("formBuscar").addEventListener("submit", event => {
    event.preventDefault();
    cargar();
});

cargar();
