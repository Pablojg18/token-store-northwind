# Token Store: autenticación, roles, ventas y seguridad

API ASP.NET Core (.NET 10) + EF Core + MySQL sobre Northwind. El mismo proyecto sirve el front HTML/JS desde `wwwroot`, así que **no hace falta Live Server**.

## Puesta en marcha (local)

1. MySQL en marcha con la base `nwind` y aplicar el script idempotente:

   ```powershell
   & "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe" -uroot -proot -D nwind -e "SOURCE sql/seguridad_ventas.sql"
   ```

   Crea `Usuarios`, agrega `Customers.Activo`, `products.ImageUrl` y deja la BD lista. Ya **no siembra administradores con contraseñas conocidas**.

2. Ejecutar la solución `APIWeb_Paginacion\APIWeb.slnx` desde Visual Studio (perfil **`https`**) o:

   ```powershell
   dotnet run --project APIWeb/APIWeb.csproj --launch-profile https
   ```

   - Front: `https://localhost:7214/`
   - Swagger (solo Development): `https://localhost:7214/swagger`
   - El certificado de desarrollo ya está confiado en este equipo. Si cambias de máquina: `dotnet dev-certs https --trust`.

3. Crear el primer administrador sin credenciales fijas: regístrate desde `registro.html` con tu correo real y, solo la primera vez, promuélvelo en MySQL:

   ```sql
   UPDATE Usuarios SET Rol = 'Admin' WHERE Email = 'tu-correo-real@dominio.com';
   ```

   Cierra sesión y vuelve a entrar para que el JWT incluya el rol nuevo. No existe endpoint público para crear admins.

> Si vienes de una base anterior, elimina el antiguo admin semilla (`admin@northwind.local`) antes de publicar.

## Configuración para publicar

`appsettings.json` **no contiene claves ni contraseñas**. En el servidor define secretos por variables de entorno (o gestor de secretos):

| Variable | Contenido |
|---|---|
| `Jwt__Key` | Cadena aleatoria de al menos 32 bytes. La API se niega a arrancar si falta. |
| `ConnectionStrings__ConexionMySQL` | Cadena de conexión real del MySQL de producción. |
| `Jwt__Issuer` / `Jwt__Audience` | Valores públicos coherentes con el despliegue. |
| `AllowedHosts` | Dominio real (ej. `tienda.ejemplo.com`), no `*`. |
| `Cors__Origenes__0` … | Solo si el front se sirve desde otro origen; por defecto **CORS cerrado**. |

Para trabajo local, copia `APIWeb_Paginacion/APIWeb/appsettings.Development.example.json` como `appsettings.Development.json` y rellena tus valores. Ese archivo está ignorado por Git y **no se sube al repositorio**.

En producción la API fuerza HTTPS, emite HSTS de 365 días y sirve todos los JS/CSS/fuentes desde `wwwroot/vendor` (sin CDN).

### Publicación en una máquina virtual de Azure

1. Instala .NET 10 y MySQL en la VM; publica con `dotnet publish -c Release -o /var/www/tokenstore`.
2. Sirve la app con `systemd` detrás de un reverse proxy (Nginx/Caddy) o expón Kestrel directamente. El `ASPNETCORE_URLS` debe incluir solo HTTPS, por ejemplo `https://127.0.0.1:5001`.
3. Dominio y certificado: apunta el DNS a la IP pública de la VM y emite el certificado (Let's Encrypt/Certbot o un PFX corporativo). El reverse proxy termina TLS y reenvía a Kestrel; la API exige HTTPS y HSTS.
4. Variables de entorno del servicio (nunca dentro del repo): `Jwt__Key`, `ConnectionStrings__ConexionMySQL`, `AllowedHosts=<dominio>`, `Cors__Origenes__0=<https://dominio>` solo si el front se sirve aparte.
5. Cambia `AllowedHosts` de `localhost` al dominio real antes de arrancar. CORS queda cerrado si el front se sirve desde la propia API.
6. No existe administrador semilla: regístrate con un correo real y promuélvelo a `Admin` en MySQL; el resto del personal lo crea ese Admin desde `empleados.html`.

Para mover el dominio después, actualiza DNS, certificado, `AllowedHosts` y (si aplica) `Cors__Origenes__0`; no hay cambios de código.

## Roles y permisos

| Acción | Anónimo | Cliente | Empleado | Admin |
|---|---|---|---|---|
| Ver catálogo (`/api/products/buscar`, `/api/products/{id}`) | ✔ | ✔ | ✔ | ✔ |
| CRUD de productos/categorías/proveedores | ✘ | ✘ | ✔ | ✔ |
| Crear venta | ✘ | Propia | A nombre de cliente | ✔ |
| Ver ventas | ✘ | Solo `GET /api/ventas/mias` y su detalle | Todas | Todas |
| Listar/editar/dar de baja clientes | ✘ | Solo su propio perfil | ✔ | ✔ |
| Reactivar clientes / reset de password | ✘ | ✘ | ✘ | ✔ |
| Alta de empleados/admins | ✘ | ✘ | ✘ | ✔ |

## Endpoints principales

| Método | Ruta | Acceso |
|---|---|---|
| GET | `/api/auth/captcha` | Anónimo |
| POST | `/api/auth/registro` | Anónimo (siempre rol `Cliente`) |
| POST | `/api/auth/login` | Anónimo (captcha + 3 intentos → 15 min) |
| GET/PUT | `/api/auth/perfil` | Autenticado |
| POST | `/api/auth/perfil/password` | Autenticado (requiere la clave actual) |
| POST | `/api/auth/registro-empleado` · `/api/auth/registro-admin` | Admin |
| GET/POST/PUT/DELETE | `/api/products` · `/api/categories` · `/api/suppliers` | Lectura pública / escritura Empleado+ |
| POST | `/api/ventas` | Cliente / Empleado / Admin |
| GET | `/api/ventas/mias` | Cliente |
| GET | `/api/ventas` · `/api/ventas/{id}` | Empleado/Admin · dueño/personal |
| PATCH | `/api/clientes/{id}/reactivar` · `/api/clientes/{id}/password` | Admin |

## Decisiones de seguridad

- **HTTPS obligatorio** + HSTS en producción; el perfil de VS usa solo `https://localhost:7214`.
- **CSP estricta**: `script-src 'self'` sin `unsafe-inline` ni CDNs; `style-src 'self' 'unsafe-inline'` solo para estilos propios; fuentes y librerías locales en `vendor/`.
- **JWT HS256** con emisor/audiencia/firma/expiración y clave de ≥32 bytes configurable solo por entorno.
- **Contraseñas** con `PasswordHasher<Usuario>`; nunca se devuelven ni se registran.
- **Captcha** local de un solo uso, 3 min de validez; **3 fallos → bloqueo de 15 min** y rate limit en `AuthController`.
- **Roles forzados en servidor**: el registro público siempre crea `Cliente`; altas de personal solo Admin.
- **IDOR bloqueado**: cliente solo ve sus ventas/cliente; las acciones de personal exigen `Empleado`/`Admin`.
- **XSS**: DTOs con `[SinHtml]`, `textContent` en el front y cabeceras `X-Content-Type-Options`, `X-Frame-Options`, `Permissions-Policy`, COOP/CORP.
- **URLs de imagen** solo `https://`, validadas en servidor.
- **Ventas transaccionales**: precio, cliente y fecha los decide la API; stock con `UPDATE ... WHERE UnitsInStock >= cantidad`.
- **Errores uniformes** `{ exito, mensaje, primerError, errores: [{ campo, mensaje }] }` para marcar campos en el front.
- **Middleware global** de excepciones: respuestas 500 sin stack traces.

## Front

| Archivo | Función |
|---|---|
| `home.html` · `js/home.js` | Portada e-commerce: categorías, búsqueda, paginación y carrito |
| `index.html` · `js/crud.js` | CRUD protegido de productos, categorías y proveedores |
| `login.html` · `registro.html` · `perfil.html` | Acceso, autorregistro y edición de perfil/password |
| `buscar.html` · `carrito.html` · `mis-compras.html` | Catálogo y compra del cliente |
| `clientes.html` · `ventas.html` · `empleados.html` | Vistas de personal |

La protección de rutas del front es solo UX: la autoridad es la API, que responde `401`/`403` aunque se teclee la URL directamente.

## Pruebas rápidas

```powershell
Invoke-WebRequest https://localhost:7214/api/products/buscar?q=chai   # 200
Invoke-WebRequest https://localhost:7214/api/products                 # 401 sin token
```

La batería de pruebas (registro, roles, IDOR, ventas, baja lógica, bloqueo, XSS y cabeceras) se ejecutó contra esta implementación. El documento explicativo de seguridad se genera **fuera del repositorio**; no se incluyen reportes ni ZIP en el repo.
