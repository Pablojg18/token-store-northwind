-- ============================================================
-- Northwind: usuarios, roles, baja lógica y soporte para ventas
-- Ejecutar sobre la base de datos nwind antes de arrancar la API.
-- ============================================================

-- 1) Baja lógica de clientes: Activo = 1 (activo), 0 (dado de baja).
SET @existeActivo = (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'customers' AND COLUMN_NAME = 'Activo'
);
SET @sqlAdd = IF(@existeActivo = 0,
    'ALTER TABLE customers ADD COLUMN Activo TINYINT(1) NOT NULL DEFAULT 1',
    'SELECT 1');
PREPARE stmtAdd FROM @sqlAdd;
EXECUTE stmtAdd;
DEALLOCATE PREPARE stmtAdd;

-- 1b) Imagen de producto por URL ( enlace HTTPS ). Se agrega solo si no existe.
SET @existeImagen = (
    SELECT COUNT(*) FROM information_schema.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'products' AND COLUMN_NAME = 'ImageUrl'
);
SET @sqlImagen = IF(@existeImagen = 0,
    'ALTER TABLE products ADD COLUMN ImageUrl VARCHAR(500) NULL',
    'SELECT 1');
PREPARE stmtImagen FROM @sqlImagen;
EXECUTE stmtImagen;
DEALLOCATE PREPARE stmtImagen;

-- 2) Tabla nueva de usuarios (contraseñas hasheadas, nunca texto plano).
CREATE TABLE IF NOT EXISTS Usuarios (
    Id INT NOT NULL AUTO_INCREMENT,
    Email VARCHAR(100) NOT NULL,
    PasswordHash VARCHAR(255) NOT NULL,
    Rol VARCHAR(20) NOT NULL,
    CustomerId VARCHAR(5) CHARACTER SET utf8 COLLATE utf8_general_ci NULL,
    EmployeeId INT NULL,
    Activo TINYINT(1) NOT NULL DEFAULT 1,
    IntentosFallidos INT NOT NULL DEFAULT 0,
    BloqueadoHasta DATETIME NULL,
    FechaCreacion DATETIME NOT NULL,
    PRIMARY KEY (Id),
    UNIQUE KEY IX_Usuarios_Email (Email),
    KEY IX_Usuarios_CustomerId (CustomerId),
    KEY IX_Usuarios_EmployeeId (EmployeeId),
    CONSTRAINT FK_Usuarios_Customers FOREIGN KEY (CustomerId) REFERENCES customers (CustomerID),
    CONSTRAINT FK_Usuarios_Employees FOREIGN KEY (EmployeeId) REFERENCES employees (EmployeeID)
) ENGINE=InnoDB;

-- 3) NO hay administrador semilla: no se publican correos ni hashes conocidos.
--    Regístrate desde la web con tu correo real y eleva ese usuario a administrador:
--      UPDATE Usuarios SET Rol = 'Admin' WHERE Email = 'tu-correo-real@dominio.com';
--    Cierra sesión y vuelve a entrar para que el JWT incluya el nuevo rol.

-- Verificación rápida
SELECT Id, Email, Rol, Activo FROM Usuarios ORDER BY Id;
