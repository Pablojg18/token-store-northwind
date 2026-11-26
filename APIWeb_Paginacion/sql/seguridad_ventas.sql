-- Archivo legado conservado como referencia; ya no modifica el esquema.
-- El antiguo script suponía una Northwind completa y podía fallar en una BD parcial.
-- Desde APIWeb, con una conexión de mantenimiento, usa:
--   dotnet .\bin\Release\net10.0\APIWeb.dll --inicializar-bd
-- Para el primer administrador vinculado a Employees:
--   dotnet .\bin\Release\net10.0\APIWeb.dll --crear-admin
-- Configura Bootstrap__Email/Nombre/Apellido/Password de forma privada.
-- No cambies solo Rol por SQL ni incluyas contraseñas conocidas en este archivo.
SELECT 'Usa --inicializar-bd y --crear-admin; consulta README.md' AS Instruccion;
