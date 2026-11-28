

-- (Auth.Api)
CREATE DATABASE AuthDB;
GO
USE AuthDB;
GO

GO

--  (Usuarios.Api)
CREATE DATABASE UsuariosDB;
GO
USE UsuariosDB;
GO
CREATE TABLE dbo.PerfilesUsuario (
    IdPerfil           INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UsuarioId          NVARCHAR(450)     NOT NULL,
    NombreCompleto     NVARCHAR(150)     NOT NULL,
    Correo             NVARCHAR(256)     NOT NULL,
    Telefono           NVARCHAR(30)      NULL,
    Ciudad             NVARCHAR(100)     NULL,
    Direccion          NVARCHAR(250)     NULL,
    FechaCreacion      DATETIME2         NOT NULL DEFAULT GETDATE(),
    FechaActualizacion DATETIME2         NULL
);
CREATE UNIQUE INDEX IX_PerfilesUsuario_UsuarioId ON dbo.PerfilesUsuario(UsuarioId);
CREATE UNIQUE INDEX IX_PerfilesUsuario_Correo ON dbo.PerfilesUsuario(Correo);
GO

--  (Notificaciones.Api)
CREATE DATABASE NotificacionesDB;
GO
USE NotificacionesDB;
GO
CREATE TABLE dbo.EnviosCorreo (
    IdEnvio      INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    UsuarioId    NVARCHAR(450)     NULL,
    Destinatario NVARCHAR(256)     NOT NULL,
    Asunto       NVARCHAR(200)     NOT NULL,
    Tipo         NVARCHAR(50)      NOT NULL, -- 'Bienvenida', 'Recuperacion', 'AvisoPerfil'
    Estado       NVARCHAR(30)      NOT NULL, -- 'Enviado', 'Fallido'
    DetalleError NVARCHAR(MAX)     NULL,
    FechaEnvio   DATETIME2         NOT NULL DEFAULT GETDATE()
);
GO
