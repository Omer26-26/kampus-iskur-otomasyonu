-- Kişi/hesap seed'i yoktur. Mevcut Staff tablosu değiştirilmez.
IF OBJECT_ID(N'dbo.Staff',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Staff (
        Id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        Username nvarchar(150) NOT NULL UNIQUE,
        FullName nvarchar(200) NOT NULL,
        PasswordHash nvarchar(100) NOT NULL,
        PasswordSalt nvarchar(100) NOT NULL,
        Role nvarchar(20) NOT NULL CHECK(Role IN ('SUPER','SECRETARY','UNIT_RESPONSIBLE','RESPONSIBLE_STAFF','FACULTY','HEAD','ADVISOR')),
        Faculty nvarchar(200) NOT NULL,
        Department nvarchar(150) NOT NULL DEFAULT N'',
        IsActive bit NOT NULL DEFAULT 1
    );
END;
IF COL_LENGTH(N'dbo.Staff',N'Title') IS NULL
    ALTER TABLE dbo.Staff ADD Title nvarchar(40) NOT NULL CONSTRAINT DF_Staff_Title DEFAULT N'';
IF COL_LENGTH(N'dbo.Staff',N'PersonnelNumber') IS NULL
    ALTER TABLE dbo.Staff ADD PersonnelNumber nvarchar(30) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Staff') AND name = N'IX_Staff_PersonnelNumber')
    CREATE UNIQUE INDEX IX_Staff_PersonnelNumber ON dbo.Staff(PersonnelNumber) WHERE PersonnelNumber IS NOT NULL;
