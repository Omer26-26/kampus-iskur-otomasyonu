-- Kişi/hesap seed'i yoktur. Mevcut Staff tablosu değiştirilmez.
IF OBJECT_ID(N'dbo.Staff',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Staff (
        Id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        Username nvarchar(150) NOT NULL UNIQUE,
        FullName nvarchar(200) NOT NULL,
        PasswordHash nvarchar(100) NOT NULL,
        PasswordSalt nvarchar(100) NOT NULL,
        Role nvarchar(20) NOT NULL CHECK(Role IN ('SUPER','FACULTY','HEAD','ADVISOR')),
        Faculty nvarchar(200) NOT NULL,
        Department nvarchar(150) NOT NULL DEFAULT N'',
        IsActive bit NOT NULL DEFAULT 1
    );
END;
IF COL_LENGTH(N'dbo.Staff',N'Title') IS NULL
    ALTER TABLE dbo.Staff ADD Title nvarchar(40) NOT NULL CONSTRAINT DF_Staff_Title DEFAULT N'';
