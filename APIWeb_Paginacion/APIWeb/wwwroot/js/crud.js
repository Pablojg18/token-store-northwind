/*
 * CRUD de Token Store con token JWT (Empleado/Admin).
 * Mecanismos de asincronismo usados aquí:
 *   1) Promesas propias: ajaxPromesa() envuelve una petición XHR con new Promise.
 *   2) Callbacks: cargarCategorias(callback) -> cargarLista(clave, callback).
 *   3) fetch + .then()/.catch()/.finally(): DELETE de registros.
 * (El cuarto mecanismo, XHR directo, está en js/buscar.js para la paginación.)
 */
"use strict";

const API = window.API_BASE || "";

const entities = {
    products: {
        title: "Productos",
        subtitle: "Catálogo e inventario de la tienda",
        endpoint: "Products",
        key: ["productId"],
        allowDelete: true,
        fields: [
            { name: "productId", label: "ID", type: "number", auto: true },
            { name: "productName", label: "Producto", type: "text", required: true, maxLength: 40 },
            { name: "supplierId", label: "Proveedor", type: "select", fk: "suppliers", fkValue: "supplierId", fkNumber: true, fkLabel: r => r.companyName, empty: "— Sin proveedor —" },
            { name: "categoryId", label: "Categoría", type: "select", fk: "categories", fkValue: "categoryId", fkNumber: true, fkLabel: r => r.categoryName, empty: "— Sin categoría —" },
            { name: "quantityPerUnit", label: "Presentación", type: "text", maxLength: 20, table: false },
            { name: "imageUrl", label: "Imagen (enlace URL)", type: "url", maxLength: 500, table: false },
            { name: "unitPrice", label: "Precio", type: "number", step: "0.01", min: 0, render: v => money(v) },
            { name: "unitsInStock", label: "Existencias", type: "number", min: 0 },
            { name: "unitsOnOrder", label: "Unidades en pedido", type: "number", min: 0, table: false },
            { name: "reorderLevel", label: "Nivel de reposición (stock mínimo)", type: "number", min: 0, table: false },
            { name: "discontinued", label: "Descontinuado", type: "checkbox" }
        ]
    },
    categories: {
        title: "Categorías",
        subtitle: "Clasificación del catálogo",
        endpoint: "Categories",
        key: ["categoryId"],
        allowDelete: false,
        fields: [
            { name: "categoryId", label: "ID", type: "number", auto: true },
            { name: "categoryName", label: "Categoría", type: "text", required: true, maxLength: 15 },
            { name: "description", label: "Descripción", type: "textarea", maxLength: 300 }
        ]
    },
    suppliers: {
        title: "Proveedores",
        subtitle: "Quienes abastecen el tesoro",
        endpoint: "Suppliers",
        key: ["supplierId"],
        allowDelete: false,
        fields: [
            { name: "supplierId", label: "ID", type: "number", auto: true },
            { name: "companyName", label: "Proveedor", type: "text", required: true, maxLength: 40 },
            { name: "contactName", label: "Contacto", type: "text", maxLength: 30, table: false },
            { name: "contactTitle", label: "Cargo", type: "text", maxLength: 30, table: false },
            { name: "city", label: "Ciudad", type: "text", maxLength: 15 },
            { name: "country", label: "País", type: "text", maxLength: 15 },
            { name: "phone", label: "Teléfono", type: "text", maxLength: 24 },
            { name: "homePage", label: "Sitio web (opcional)", type: "text", website: true, placeholder: "https://empresa.com", help: "Dirección de la página del proveedor. Puedes escribir empresa.com o dejarlo vacío.", maxLength: 500, table: false }
        ]
    }
};

const menu = document.getElementById("menu");
const toastContainer = document.getElementById("toasts");
const modalElement = document.getElementById("entityModal");
const modal = new bootstrap.Modal(modalElement);
const form = document.getElementById("entityForm");
const formFields = document.getElementById("formFields");

let currentKey = "products";
let currentData = [];
let editingKey = null;
let tabla = null;
const optionsCache = {};

// Un proveedor/categoría recién creado debe aparecer en el selector de productos.
function invalidarOpciones(clave) {
    optionsCache[clave] = null;
}

const money = value => value == null ? "" : "$" + Number(value).toFixed(2);

function escapeHtml(value) {
    return String(value ?? "")
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#039;");
}

function mostrarToast(mensaje, tipo = "success") {
    const id = "toast-" + Date.now() + Math.random().toString(16).slice(2);
    toastContainer.insertAdjacentHTML("beforeend", `
        <div id="${id}" class="toast align-items-center text-bg-${tipo} border-0" role="alert">
            <div class="d-flex">
                <div class="toast-body">${escapeHtml(mensaje)}</div>
                <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button>
            </div>
        </div>`);
    const elemento = document.getElementById(id);
    const toast = new bootstrap.Toast(elemento, { delay: 3200 });
    elemento.addEventListener("hidden.bs.toast", () => elemento.remove());
    toast.show();
}

/* ---- Mecanismo 1: promesa propia sobre XMLHttpRequest ---- */
function ajaxPromesa(url, metodo = "GET", cuerpo = null) {
    return new Promise((resolve, reject) => {
        const xhr = new XMLHttpRequest();
        xhr.open(metodo, API + url, true);
        if (cuerpo !== null) xhr.setRequestHeader("Content-Type", "application/json");
        const token = obtenerToken();
        if (token) xhr.setRequestHeader("Authorization", "Bearer " + token);

        xhr.onload = () => {
            if (xhr.status === 401) {
                cerrarSesion();
                reject(new Error("Inicia sesión para continuar."));
                return;
            }
            if (xhr.status < 200 || xhr.status >= 300) {
                let mensaje = "No se pudo completar la operación (HTTP " + xhr.status + ").";
                try { mensaje = JSON.parse(xhr.responseText).mensaje || mensaje; } catch (_) {}
                reject(new Error(mensaje));
                return;
            }
            try {
                resolve(xhr.responseText ? JSON.parse(xhr.responseText) : null);
            } catch (error) {
                reject(new Error("La respuesta del servidor no es JSON válido."));
            }
        };
        xhr.onerror = () => reject(new Error("Error de red al llamar a " + url));
        xhr.send(cuerpo === null ? null : JSON.stringify(cuerpo));
    });
}

/* ---- Mecanismo 2: callbacks encadenados ---- */
function cargarCategorias(callback, forzar = false) {
    if (!forzar && optionsCache.categories) {
        if (callback) callback(optionsCache.categories);
        return Promise.resolve(optionsCache.categories);
    }
    return ajaxPromesa("/api/categories")
        .then(data => {
            optionsCache.categories = data;
            if (callback) callback(data);
            return data;
        })
        .catch(error => {
            optionsCache.categories = null;
            mostrarToast(error.message, "danger");
            if (callback) callback([]);
            return [];
        });
}

function cargarProveedores(callback, forzar = false) {
    if (!forzar && optionsCache.suppliers) {
        if (callback) callback(optionsCache.suppliers);
        return Promise.resolve(optionsCache.suppliers);
    }
    return ajaxPromesa("/api/suppliers")
        .then(data => {
            optionsCache.suppliers = data;
            if (callback) callback(data);
            return data;
        })
        .catch(error => {
            optionsCache.suppliers = null;
            mostrarToast(error.message, "danger");
            if (callback) callback([]);
            return [];
        });
}

function cargarLista(clave, callback) {
    ajaxPromesa("/api/" + entities[clave].endpoint)
        .then(data => callback(data))
        .catch(error => {
            mostrarToast(error.message, "danger");
            callback([]);
        });
}

function etiquetaFk(field, value) {
    const lista = optionsCache[field.fk] || [];
    const item = lista.find(o => String(o[field.fkValue]) === String(value));
    return item ? field.fkLabel(item) : "";
}

function celda(field, value, row) {
    if (field.fk && value != null) return escapeHtml(etiquetaFk(field, value) || value);
    if (typeof field.render === "function") return field.render(value, row);
    if (field.type === "checkbox") {
        return value
            ? '<span class="badge text-bg-success">Sí</span>'
            : '<span class="badge text-bg-secondary">No</span>';
    }
    if (value === null || value === undefined || value === "") return '<span class="text-muted">—</span>';
    return escapeHtml(value);
}

function botonesAccion(entity, row) {
    const key = {};
    entity.key.forEach(k => key[k] = row[k]);
    const encoded = encodeURIComponent(JSON.stringify(key));
    const borrar = entity.allowDelete
        ? `<button type="button" class="btn btn-outline-danger btn-action" data-action="delete" data-key="${encoded}" title="Dar de baja"><i class="bi bi-trash"></i></button>`
        : "";
    return `
        <div class="d-flex justify-content-end gap-1">
            <button type="button" class="btn btn-outline-primary btn-action" data-action="edit" data-key="${encoded}" title="Editar"><i class="bi bi-pencil"></i></button>
            ${borrar}
        </div>`;
}

function columnasDeEntidad(entity) {
    const columnas = entity.fields
        .filter(f => f.table !== false)
        .map(f => ({ title: f.label, data: f.name, render: (value, type, row) => celda(f, value, row) }));

    columnas.push({
        title: "", data: null, orderable: false, searchable: false, className: "text-end",
        render: (value, type, row) => botonesAccion(entity, row)
    });
    return columnas;
}

function pintarTabla(entity, data) {
    const anterior = document.getElementById("dataTable");
    if (anterior && $.fn.DataTable.isDataTable(anterior)) $(anterior).DataTable().destroy();

    // Se reemplaza la tabla: DataTables conserva el <thead> anterior y falla
    // al cambiar entre entidades con distinto número de columnas.
    const nueva = document.createElement("table");
    nueva.id = "dataTable";
    nueva.className = "table table-hover align-middle w-100";
    if (anterior && anterior.parentNode) anterior.parentNode.replaceChild(nueva, anterior);

    tabla = $(nueva).DataTable({
        data,
        columns: columnasDeEntidad(entity),
        order: [],
        pageLength: 10,
        language: {
            emptyTable: "No hay registros",
            info: "Mostrando _START_ a _END_ de _TOTAL_ registros",
            infoEmpty: "Sin registros",
            lengthMenu: "Mostrar _MENU_ registros",
            search: "Buscar:",
            zeroRecords: "No se encontraron coincidencias",
            paginate: { previous: "Anterior", next: "Siguiente" }
        },
        dom: "<'row mb-2'<'col-sm-12 col-md-6'l><'col-sm-12 col-md-6'f>>" +
            "<'row'<'col-sm-12'tr>>" +
            "<'row mt-3'<'col-sm-12 col-md-5'i><'col-sm-12 col-md-7'p>>"
    });
}

function mostrarEntidad(clave, despues = null) {
    currentKey = clave;
    const entity = entities[clave];
    document.getElementById("pageTitle").textContent = entity.title;
    document.getElementById("pageSubtitle").textContent = entity.subtitle;
    document.querySelectorAll("#menu .nav-link[data-entity]").forEach(link =>
        link.classList.toggle("active", link.dataset.entity === clave));
    document.getElementById("sidebar").classList.remove("open");

    const pintar = data => {
        if (currentKey !== clave) return;
        currentData = data;
        pintarTabla(entity, data);
        if (typeof despues === "function") despues(data);
    };

    // Para productos se cargan primero los catálogos de llaves foráneas.
    if (clave === "products") {
        cargarCategorias(() => cargarProveedores(() => cargarLista(clave, pintar)));
    } else cargarLista(clave, pintar);
}

function opcionesSelect(field) {
    const lista = optionsCache[field.fk] || [];
    const vacio = `<option value="">${escapeHtml(field.empty || "— Sin selección —")}</option>`;
    return vacio + lista.map(item =>
        `<option value="${escapeHtml(item[field.fkValue])}">${escapeHtml(field.fkLabel(item))}</option>`
    ).join("");
}

function campoFormulario(field) {
    if (field.auto) return "";
    const id = "campo-" + field.name;
    const requerido = field.required ? "required" : "";
    const label = `<label class="form-label" for="${id}">${escapeHtml(field.label)}${field.required ? " *" : ""}</label>`;
    let control = "";
    let claseCol = "col-md-6";

    if (field.type === "textarea") {
        claseCol = "col-12";
        control = `<textarea class="form-control" id="${id}" name="${field.name}" rows="3" ${requerido} ${field.maxLength ? `maxlength="${field.maxLength}"` : ""}></textarea>`;
    } else if (field.type === "select") {
        control = `<select class="form-select" id="${id}" name="${field.name}" ${requerido}>${opcionesSelect(field)}</select>`;
    } else if (field.type === "checkbox") {
        return `
            <div class="${claseCol}">
                <div class="form-check form-switch mt-4">
                    <input class="form-check-input" type="checkbox" role="switch" id="${id}" name="${field.name}">
                    <label class="form-check-label" for="${id}">${escapeHtml(field.label)}</label>
                </div>
            </div>`;
    } else {
        const attrs = [
            `type="${field.type}"`, 'class="form-control"', `id="${id}"`, `name="${field.name}"`,
            requerido,
            field.maxLength ? `maxlength="${field.maxLength}"` : "",
            field.step ? `step="${field.step}"` : "",
            field.placeholder ? `placeholder="${escapeHtml(field.placeholder)}"` : "",
            field.min !== undefined ? `min="${field.min}"` : ""
        ].filter(Boolean).join(" ");
        control = `<input ${attrs}>`;
    }

    return `<div class="${claseCol}">${label}${control}${field.help ? `<div class="form-text">${escapeHtml(field.help)}</div>` : ""}<div class="invalid-feedback">${field.website ? "Escribe un sitio web válido, como https://empresa.com, o deja el campo vacío." : "Completa este campo correctamente."}</div></div>`;
}

function abrirModal(keys = null) {
    const entity = entities[currentKey];
    editingKey = keys;

    const preparar = () => {
        if (currentKey === "products" && (!Array.isArray(optionsCache.suppliers) || !Array.isArray(optionsCache.categories))) {
            mostrarToast("No se pudieron cargar proveedores o categorías. No se abrió la edición para evitar perder la relación del producto. Intenta de nuevo.", "danger");
            return;
        }
        document.getElementById("modalTitle").textContent =
            keys ? "Editar · " + entity.title : "Nuevo · " + entity.title;
        formFields.innerHTML = entity.fields.map(campoFormulario).join("");
        form.classList.remove("was-validated");

        entity.fields.forEach(field => {
            if (field.auto) return;
            const input = form.elements[field.name];
            if (!input) return;

            let value = keys ? currentData.find(row =>
                entity.key.every(k => String(row[k]) === String(keys[k]))
            )?.[field.name] : undefined;

            if (field.type === "select" && value != null && !Array.from(input.options).some(o => o.value === String(value))) {
                input.add(new Option("Selección actual (#" + value + ")", String(value)));
            }
            if (field.type === "checkbox") input.checked = Boolean(value);
            else if (field.type === "date") input.value = value ? String(value).substring(0, 10) : "";
            else input.value = value ?? "";

            if (keys && field.key) input.disabled = true;
        });
        modal.show();
    };

    if (currentKey === "products") {
        // Siempre frescos: un proveedor dado de alta hace minutos debe estar en el select.
        cargarCategorias(() => cargarProveedores(preparar, true), true);
    } else preparar();
}

function construirPayload(entity) {
    const payload = {};
    entity.fields.forEach(field => {
        if (field.auto) {
            if (editingKey) payload[field.name] = editingKey[field.name];
            return;
        }
        const input = form.elements[field.name];
        if (!input) return;

        if (field.type === "checkbox") payload[field.name] = input.checked;
        else if (field.type === "number") payload[field.name] = input.value === "" ? null : Number(input.value);
        else if (field.type === "select") payload[field.name] = input.value === "" ? null : (field.fkNumber ? Number(input.value) : input.value);
        else payload[field.name] = input.value === "" ? null : input.value;
    });
    return payload;
}

function urlElemento(entity, keys) {
    return "/api/" + entity.endpoint + "/" + entity.key.map(k => encodeURIComponent(keys[k])).join("/");
}

async function guardar(event) {
    event.preventDefault();
    entities[currentKey].fields.filter(f => f.website).forEach(field => {
        const input = form.elements[field.name];
        input.setCustomValidity("");
        let value = input.value.trim();
        if (!value) return;
        if (!/^[a-z][a-z0-9+.-]*:/i.test(value)) value = "https://" + value;
        try {
            const url = new URL(value);
            if (!["http:", "https:"].includes(url.protocol) || !url.hostname.includes(".") || url.username || url.password) throw new Error();
            input.value = url.href;
        } catch (_) {
            input.setCustomValidity("Escribe un sitio web válido, como https://empresa.com, o deja el campo vacío.");
        }
    });
    if (!form.checkValidity()) {
        form.classList.add("was-validated");
        return;
    }

    const entity = entities[currentKey];
    const payload = construirPayload(entity);
    const boton = document.getElementById("btnGuardar");
    boton.disabled = true;

    try {
        const url = editingKey ? urlElemento(entity, editingKey) : "/api/" + entity.endpoint;
        const response = await fetch(API + url, {
            method: editingKey ? "PUT" : "POST",
            headers: headersAutenticados({ "Content-Type": "application/json" }),
            body: JSON.stringify(payload)
        });
        const datos = await leerRespuesta(response);
        if (response.status === 401) {
            cerrarSesion();
            return;
        }
        if (!response.ok) {
            const error = errorDe(response, datos);
            aplicarErrores(error.errores, form);
            throw error;
        }

        if (currentKey === "suppliers" || currentKey === "categories") {
            invalidarOpciones(currentKey);
        }
        modal.hide();
        mostrarToast(currentKey === "suppliers" && !editingKey
            ? "Proveedor agregado. Ya puedes elegirlo al crear un producto."
            : editingKey ? "Registro actualizado" : "Registro creado");
        mostrarEntidad(currentKey);
    } catch (error) {
        mostrarToast(error.message, "danger");
    } finally {
        boton.disabled = false;
    }
}

/* ---- Mecanismo 3: fetch + .then()/.catch()/.finally() ---- */
function eliminar(keys) {
    const entity = entities[currentKey];
    const pregunta = currentKey === "products"
        ? "¿Dar de baja este producto? Quedará descontinuado y no se podrá vender."
        : "¿Eliminar este registro? Esta acción no se puede deshacer.";
    if (!confirm(pregunta)) return;

    return fetch(API + urlElemento(entity, keys), { method: "DELETE", headers: headersAutenticados() })
        .then(async response => {
            const datos = await leerRespuesta(response);
            if (response.status === 401) {
                cerrarSesion();
                return null;
            }
            if (!response.ok) throw errorDe(response, datos);
            return datos;
        })
        .then(datos => {
            if (currentKey === "suppliers" || currentKey === "categories") {
                invalidarOpciones(currentKey);
            }
            mostrarToast(datos?.mensaje || "Registro actualizado");
            mostrarEntidad(currentKey);
        })
        .catch(error => mostrarToast(error.message, "danger"))
        .finally(() => {
            document.querySelectorAll('#dataTable button[data-action="delete"]').forEach(b => b.disabled = false);
        });
}

/* ---- Arranque ---- */
document.querySelectorAll("#menu .nav-link[data-entity]").forEach(link => {
    link.addEventListener("click", event => {
        event.preventDefault();
        mostrarEntidad(link.dataset.entity);
    });
});

document.getElementById("btnNuevo").addEventListener("click", () => abrirModal());

// Delegación: la tabla se recrea en cada render.
document.querySelector(".card-table").addEventListener("click", event => {
    const boton = event.target.closest("button[data-action]");
    if (!boton || !boton.closest("#dataTable")) return;
    const keys = JSON.parse(decodeURIComponent(boton.dataset.key));
    if (boton.dataset.action === "edit") abrirModal(keys);
    if (boton.dataset.action === "delete") {
        boton.disabled = true;
        eliminar(keys);
    }
});

form.addEventListener("submit", guardar);
form.addEventListener("input", event => { event.target.setCustomValidity?.(""); });

// La portada puede abrir directamente un producto en edición (?editar=ID).
const parametrosGestion = new URLSearchParams(window.location.search);
const idProductoEditar = parametrosGestion.get("editar");
const entidadSolicitada = parametrosGestion.get("entidad");
const entidadInicial = !idProductoEditar && ["categories", "suppliers"].includes(entidadSolicitada)
    ? entidadSolicitada : "products";
mostrarEntidad(entidadInicial, datos => {
    if (!idProductoEditar) return;
    const existe = datos.some(row => String(row.productId) === String(idProductoEditar));
    if (existe) abrirModal({ productId: Number(idProductoEditar) });
    else mostrarToast("No se encontró el producto solicitado.", "danger");
});
