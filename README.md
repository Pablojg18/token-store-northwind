# Token Store · Northwind

Tienda e-commerce y panel de administración construidos con **ASP.NET Core 10 + EF Core + MySQL**. La API sirve también el front (`wwwroot`): no se necesita Live Server. Incluye autenticación JWT, roles, captcha, ventas, baja lógica de clientes y reglas de negocio.

**Proyecto principal:** [`APIWeb_Paginacion/`](APIWeb_Paginacion/) · [Guía completa, seguridad y despliegue en Azure](APIWeb_Paginacion/README.md)

## Ejecutar en local

1. Crea la base `nwind` y aplica [`sql/seguridad_ventas.sql`](APIWeb_Paginacion/sql/seguridad_ventas.sql).
2. Copia `APIWeb_Paginacion/APIWeb/appsettings.Development.example.json` como `appsettings.Development.json` y rellena tu conexión MySQL y una clave JWT de al menos 32 bytes. Ese archivo está ignorado por Git.
3. Abre la solución `APIWeb_Paginacion/APIWeb.slnx` en Visual Studio y ejecuta con el perfil **`https`**, o:

   ```powershell
   dotnet run --project APIWeb_Paginacion/APIWeb/APIWeb.csproj --launch-profile https
   ```

4. Entra en `https://localhost:7214/`. Si el certificado no está confiado: `dotnet dev-certs https --trust`.

No hay administrador semilla. Regístrate con tu correo real desde `registro.html` y promuélvelo una sola vez:

```sql
UPDATE Usuarios SET Rol = 'Admin' WHERE Email = 'tu-correo-real@dominio.com';
```

Cierra sesión y vuelve a entrar para que el JWT incluya el nuevo rol. El resto del personal lo da de alta ese administrador desde `empleados.html`.

## Seguridad en poco espacio

- **JWT HS256** con emisor, audiencia, firma y caducidad validados en cada petición; roles `Cliente`, `Empleado` y `Admin`.
- **Captcha** local de un solo uso (3 min) + **3 intentos fallidos → 15 min de bloqueo** + límite de peticiones.
- **Autorización real en la API** (`401`/`403`/`404` según el caso); la guardia de URL del front es solo experiencia de usuario.
- **Reglas de negocio**: precio tomado de la BD, sin compra de descontinuados, sin duplicados, sin borrado físico de clientes ni catálogo, ventas transaccionales con control de stock.
- **Anti-XSS / anti-clickjacking**: DTOs con validadores, `textContent` en el front, CSP y `X-Frame-Options: DENY`.
- **Secretos fuera del repo** y HTTPS + HSTS en producción.

## Publicación

El documento `Documento_Seguridad_Token_Store.pdf` explica el despliegue en una VM de Azure, dominio, certificado TLS y cada control de seguridad. Se entregó por separado y **no está incluido en este repositorio**. La configuración para producción se resume en la [guía completa](APIWeb_Paginacion/README.md#configuración-para-publicar).
