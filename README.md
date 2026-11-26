# Token Store · Northwind

Tienda y panel de gestión en ASP.NET Core 10, EF Core, MySQL y HTML/CSS/JavaScript. La API sirve también `wwwroot`; no uses Live Server.

## Ejecutar en este equipo

```powershell
Set-Location C:\Users\Marlon\Documents\7mo\proyect
dotnet run --project APIWeb_Paginacion/APIWeb/APIWeb.csproj --launch-profile https
```

Abre `https://localhost:7214/`. La configuración local privada y las cuentas de `usuarios.txt` se prepararon en este equipo; esos archivos están ignorados y no se publican. No copies sus contraseñas a Azure.

## Instalar en otro equipo

1. Instala .NET 10 y MySQL. Crea una base vacía `nwind` con UTF-8; no requiere un dump externo de Northwind para crear el esquema.
2. Copia `APIWeb_Paginacion/APIWeb/appsettings.Development.example.json` como `appsettings.Development.json`, y configura tu conexión y una clave JWT aleatoria de al menos 32 bytes.
3. Con una conexión de mantenimiento que tenga permisos DDL, ejecuta `--inicializar-bd`; crea tablas faltantes, agrega columnas de seguridad e índices únicos sin borrar datos. Si detecta nombres duplicados, detente y resuélvelos antes de continuar.
4. Crea el primer administrador mediante `--crear-admin`. Siempre se crea también su registro de empleado. No promuevas un cliente cambiando solamente `Rol` por SQL.
5. Usa un usuario MySQL de aplicación con `SELECT, INSERT, UPDATE` para el funcionamiento normal. Reserva la cuenta DDL para mantenimiento fuera de la web.

Desde `APIWeb_Paginacion/APIWeb` (tras `dotnet build -c Release`):

```powershell
$env:ConnectionStrings__ConexionMySQL = (New-Object System.Net.NetworkCredential('', (Read-Host 'Conexión de mantenimiento' -AsSecureString))).Password
dotnet .\bin\Release\net10.0\APIWeb.dll --inicializar-bd
# Opcional, solo añade productos si el catálogo está vacío:
dotnet .\bin\Release\net10.0\APIWeb.dll --datos-demo
$env:Bootstrap__Email = Read-Host 'Correo del primer administrador'
$env:Bootstrap__Nombre = Read-Host 'Nombre (hasta 10 caracteres)'
$env:Bootstrap__Apellido = Read-Host 'Apellido (hasta 20 caracteres)'
$env:Bootstrap__Password = (New-Object System.Net.NetworkCredential('', (Read-Host 'Contraseña del administrador' -AsSecureString))).Password
dotnet .\bin\Release\net10.0\APIWeb.dll --crear-admin
Remove-Item Env:\ConnectionStrings__ConexionMySQL, Env:\Bootstrap__Email, Env:\Bootstrap__Nombre, Env:\Bootstrap__Apellido, Env:\Bootstrap__Password
```

Los comandos fallan si no se cumple la política de contraseña, hay un correo ocupado por otro rol o ya existe un administrador vinculado. Un antiguo Admin sin empleado puede repararse usando su correo en este comando; se establece la nueva clave proporcionada y se invalidan sus sesiones. Los administradores y empleados posteriores se dan de alta exclusivamente desde el panel de un Admin.

## Controles de seguridad

- JWT HS256 con firma, emisor, audiencia y caducidad. Cada petición autenticada comprueba usuario activo, rol, vínculos y versión de sesión en BD. Baja, reactivación, logout y cambio/reset de clave invalidan tokens anteriores.
- La API exige Bearer. Una cookie `__Host-tokenstore` Secure/HttpOnly/SameSite=Strict permite navegar a HTML protegido; solo se lee en esas rutas GET/HEAD. Las operaciones de API no se autentican por cookie.
- Las URLs administrativas tienen autorización del servidor; la guardia JS también consulta el perfil real. Alterar `sessionStorage` no concede permisos.
- Registro público fuerza Cliente; alta de personal solo Admin y vinculada a Employees.
- Captcha local de un uso, tres minutos; tres contraseñas erróneas bloquean quince minutos, con bloqueo de fila para evitar carreras. Límite adicional de 60 peticiones/minuto por IP, mensajes 401/403/429 en JSON.
- Clientes con baja lógica; productos se descontinúan; categorías y proveedores no se eliminan. Ventas y stock en transacción. La API decide cliente, precio y fecha; rechaza cantidades inválidas, descontinuados, precio nulo/cero, stock insuficiente y productos repetidos.
- Índices únicos para correo y nombres de categorías, productos y proveedores; los conflictos concurrentes tienen respuestas controladas.
- DTOs, validadores de texto/URL, `textContent` y escape contextual para contenido dinámico. CSP, `X-Frame-Options: DENY`, `nosniff` y cabeceras conservadas también en errores.
- HTTPS y HSTS en producción, proxy limitado a loopback, secretos fuera de Git/publicación y respuestas autenticadas sin caché.
- Proveedores requieren personal; la API no devuelve contraseñas, hashes, versiones de sesión ni datos binarios de empleados/categorías.

El captcha aritmético no equivale a un servicio anti-bots avanzado; el control exigido de tres intentos se aplica además en el servidor. El captcha y el rate limiter están en memoria y esta configuración está diseñada para una sola instancia/VM. Antes de escalar a varias instancias se debe compartir ese estado.

## Validación

`tests/regression_http.py` ejecuta pruebas HTTP con la biblioteca estándar de Python. **Solo contra una BD desechable:** crea cuentas, productos y ventas. Requiere `TEST_BASE_URL`, `TEST_ADMIN_EMAIL` y `TEST_ADMIN_PASSWORD` en el entorno. TLS se valida por defecto; `--insecure-local` solo admite localhost. `--test-proxy` prueba el aislamiento de rate limit con un proxy local de confianza; no debe usarse como prueba de proxies externos.

La revisión local del 25/11/2026 pasó 81 comprobaciones HTTP, compilación Release y revisión de catálogo/carrito/rutas en navegador. La base parcial se actualizó después de probar el procedimiento sobre una copia y guardar un respaldo privado. La aplicación se desplegó posteriormente en Azure Windows Server con IIS, dominio propio y certificado HTTPS; se verificaron el catálogo, las rutas protegidas y los archivos actualizados desde el sitio público.

## Publicar en Azure Windows Server

Consulta `deploy/windows/Guia-Azure-Windows-Server.txt`. Incluye VM, NSG, IIS, Hosting Bundle, MySQL, dominio, win-acme, renovación, pruebas y mantenimiento. No requiere Linux.

```powershell
.\deploy\windows\Publicar-Windows.ps1 -OutputDirectory C:\Ruta\Nueva\tokenstore-windows
```

Genera una publicación `win-x64` y un ZIP; exige una carpeta vacía y excluye configuración privada y usuarios. Los scripts del paquete configuran IIS y solicitan las credenciales privadamente dentro de la VM. No publican ni compran recursos automáticamente. La instalación actual está publicada en https://memo67.xyz/ con IIS y certificado de Let's Encrypt gestionado por win-acme. Su base activa es nwind_completa. Los scripts de configuración inicial son para instalaciones nuevas; no deben repetirse sobre el servidor ya configurado. Los datos y secretos de esa instalación se conservan fuera de Git.
