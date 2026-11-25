"use strict";

// Páginas públicas: solo personalizamos el menú; la API sigue siendo la frontera de seguridad.
if (tokenVencido()) {
    sessionStorage.removeItem(CLAVE_TOKEN);
    sessionStorage.removeItem(CLAVE_ROL);
    sessionStorage.removeItem(CLAVE_NOMBRE);
    configurarMenu("");
} else {
    configurarMenu(obtenerRol());
}
