-- Personel yetkisi ve fakültesi bu tablodan okunur.
IF DB_ID(N'IskurOtomasyonuDb') IS NULL CREATE DATABASE [IskurOtomasyonuDb];
GO
USE [IskurOtomasyonuDb];
GO
IF OBJECT_ID(N'dbo.Staff', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Staff (
        Id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        Username nvarchar(150) NOT NULL UNIQUE,
        FullName nvarchar(200) NOT NULL,
        PasswordHash nvarchar(100) NOT NULL,
        PasswordSalt nvarchar(100) NOT NULL,
        Role nvarchar(20) NOT NULL CHECK (Role IN ('SUPER', 'FACULTY')),
        Faculty nvarchar(200) NOT NULL,
        IsActive bit NOT NULL DEFAULT 1
    );
END;
GO
-- İlk hesabı tools/New-StaffAccount.ps1 ile oluşturun. Örnek hesap kaldırıldı.
