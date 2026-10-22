-- ==================================================================================
-- SELÇUK ÜNİVERSİTESİ İŞKUR GENÇLİK PORTALI - MSSQL VERİTABANI ŞEMASI (T-SQL)
-- SQL Server 2017+ / Azure SQL Database Uyumlu
-- ==================================================================================

-- 1. VERİTABANI OLUŞTURMA (Gerekiyorsa)
IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'IskurOtomasyonuDb')
BEGIN
    CREATE DATABASE [IskurOtomasyonuDb]
    COLLATE Turkish_CI_AS;
END
GO

USE [IskurOtomasyonuDb];
GO

-- ==================================================================================
-- 2. TABLOLARIN TEMİZLENMESİ (Yeniden Kurulum İçin - İhtiyaç Halinde)
-- ==================================================================================
/*
IF OBJECT_ID('dbo.ApplicationDocuments', 'U') IS NOT NULL DROP TABLE dbo.ApplicationDocuments;
IF OBJECT_ID('dbo.Applications', 'U') IS NOT NULL DROP TABLE dbo.Applications;
IF OBJECT_ID('dbo.Students', 'U') IS NOT NULL DROP TABLE dbo.Students;
IF OBJECT_ID('dbo.Units', 'U') IS NOT NULL DROP TABLE dbo.Units;
*/

-- ==================================================================================
-- 3. BİRİMLER TABLOSU (Units)
-- Üniversite bünyesindeki görev alanları ve kontenjanları
-- ==================================================================================
IF OBJECT_ID('dbo.Units', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Units (
        [Id] UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Units_Id DEFAULT NEWSEQUENTIALID(),
        [Name] NVARCHAR(200) NOT NULL,
        [Code] NVARCHAR(50) NOT NULL,
        [Category] NVARCHAR(100) NOT NULL,
        [FacultyScope] NVARCHAR(200) NOT NULL CONSTRAINT DF_Units_FacultyScope DEFAULT N'GENEL',
        [TotalQuota] INT NOT NULL CONSTRAINT DF_Units_TotalQuota DEFAULT 10,
        [AssignedCount] INT NOT NULL CONSTRAINT DF_Units_AssignedCount DEFAULT 0,
        [SupervisorName] NVARCHAR(150) NOT NULL,
        [SupervisorTitle] NVARCHAR(100) NOT NULL,
        [SupervisorEmail] NVARCHAR(150) NOT NULL,
        [SupervisorPhone] NVARCHAR(30) NOT NULL,
        [WorkLocation] NVARCHAR(300) NOT NULL,
        [Description] NVARCHAR(MAX) NULL,
        [IsActive] BIT NOT NULL CONSTRAINT DF_Units_IsActive DEFAULT 1,
        [CreatedAt] DATETIME2(7) NOT NULL CONSTRAINT DF_Units_CreatedAt DEFAULT GETUTCDATE(),

        CONSTRAINT PK_Units PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT UQ_Units_Code UNIQUE ([Code]),
        CONSTRAINT CK_Units_Quota CHECK ([AssignedCount] <= [TotalQuota])
    );

    CREATE NONCLUSTERED INDEX IX_Units_IsActive ON dbo.Units ([IsActive]);
    CREATE NONCLUSTERED INDEX IX_Units_Category ON dbo.Units ([Category]);
    CREATE NONCLUSTERED INDEX IX_Units_FacultyScope ON dbo.Units ([FacultyScope]);
END
GO

-- ==================================================================================
-- 4. BAŞVURULAR TABLOSU (Applications)
-- Öğrencilerin İŞKUR çalışma başvuruları
-- ==================================================================================
IF OBJECT_ID('dbo.Applications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Applications (
        [Id] UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Applications_Id DEFAULT NEWSEQUENTIALID(),
        [TcNo] NVARCHAR(11) NOT NULL,
        [FirstName] NVARCHAR(100) NOT NULL,
        [LastName] NVARCHAR(100) NOT NULL,
        [Phone] NVARCHAR(20) NOT NULL,
        [Email] NVARCHAR(150) NOT NULL,
        [StudentNo] NVARCHAR(30) NOT NULL,
        [Faculty] NVARCHAR(150) NOT NULL,
        [Department] NVARCHAR(150) NOT NULL,
        [Iban] NVARCHAR(34) NOT NULL,
        [ApplicationType] NVARCHAR(50) NOT NULL,
        [Status] NVARCHAR(30) NOT NULL CONSTRAINT DF_Applications_Status DEFAULT N'BEKLEMEDE',
        [TrackingCode] NVARCHAR(30) NOT NULL,
        [AdminNotes] NVARCHAR(MAX) NULL,
        [AssignedUnitId] UNIQUEIDENTIFIER NULL,
        [AssignedUnitName] NVARCHAR(300) NULL,
        [AssignmentDate] DATETIME2(7) NULL,
        [AssignmentNotes] NVARCHAR(MAX) NULL,
        [WorkStartDate] DATETIME2(7) NULL,
        [CreatedAt] DATETIME2(7) NOT NULL CONSTRAINT DF_Applications_CreatedAt DEFAULT GETUTCDATE(),
        [UpdatedAt] DATETIME2(7) NOT NULL CONSTRAINT DF_Applications_UpdatedAt DEFAULT GETUTCDATE(),

        CONSTRAINT PK_Applications PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT UQ_Applications_TrackingCode UNIQUE ([TrackingCode]),
        CONSTRAINT FK_Applications_Units FOREIGN KEY ([AssignedUnitId]) 
            REFERENCES dbo.Units ([Id]) ON DELETE SET NULL,
        CONSTRAINT CK_Applications_Status CHECK ([Status] IN (N'BEKLEMEDE', N'ONAYLANDI', N'REDDEDILDI', N'BIRIM_ATANDI', N'TAMAMLANDI'))
    );

    CREATE NONCLUSTERED INDEX IX_Applications_TcNo ON dbo.Applications ([TcNo]);
    CREATE NONCLUSTERED INDEX IX_Applications_Status ON dbo.Applications ([Status]);
    CREATE NONCLUSTERED INDEX IX_Applications_Faculty ON dbo.Applications ([Faculty]);
    CREATE NONCLUSTERED INDEX IX_Applications_CreatedAt ON dbo.Applications ([CreatedAt] DESC);
    CREATE NONCLUSTERED INDEX IX_Applications_AssignedUnitId ON dbo.Applications ([AssignedUnitId]);
END
GO

-- ==================================================================================
-- 5. BAŞVURU BELGELERİ TABLOSU (ApplicationDocuments)
-- Öğrenci Belgesi, Taahhütname, SGK Dökümü vb.
-- ==================================================================================
IF OBJECT_ID('dbo.ApplicationDocuments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ApplicationDocuments (
        [Id] UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_AppDocs_Id DEFAULT NEWSEQUENTIALID(),
        [ApplicationId] UNIQUEIDENTIFIER NOT NULL,
        [DocumentCategory] NVARCHAR(100) NOT NULL,
        [DocumentName] NVARCHAR(255) NOT NULL,
        [FileName] NVARCHAR(255) NOT NULL,
        [FilePath] NVARCHAR(MAX) NOT NULL,
        [FileSize] BIGINT NOT NULL CONSTRAINT DF_AppDocs_FileSize DEFAULT 0,
        [ContentType] NVARCHAR(100) NULL,
        [CreatedAt] DATETIME2(7) NOT NULL CONSTRAINT DF_AppDocs_CreatedAt DEFAULT GETUTCDATE(),

        CONSTRAINT PK_ApplicationDocuments PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT FK_AppDocs_Applications FOREIGN KEY ([ApplicationId])
            REFERENCES dbo.Applications ([Id]) ON DELETE CASCADE
    );

    CREATE NONCLUSTERED INDEX IX_AppDocs_ApplicationId ON dbo.ApplicationDocuments ([ApplicationId]);
    CREATE NONCLUSTERED INDEX IX_AppDocs_Category ON dbo.ApplicationDocuments ([DocumentCategory]);
END
GO

-- ==================================================================================
-- 6. ÖĞRENCİ KULLANICILARI TABLOSU (Students)
-- @ogr.selcuk.edu.tr kurumsal giriş hesapları
-- ==================================================================================
IF OBJECT_ID('dbo.Students', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Students (
        [Id] UNIQUEIDENTIFIER NOT NULL CONSTRAINT DF_Students_Id DEFAULT NEWSEQUENTIALID(),
        [StudentEmail] NVARCHAR(150) NOT NULL,
        [Password] NVARCHAR(255) NOT NULL,
        [FirstName] NVARCHAR(100) NOT NULL,
        [LastName] NVARCHAR(100) NOT NULL,
        [TcNo] NVARCHAR(11) NOT NULL,
        [StudentNo] NVARCHAR(30) NOT NULL,
        [Faculty] NVARCHAR(150) NOT NULL,
        [Department] NVARCHAR(150) NOT NULL,
        [Grade] NVARCHAR(50) NOT NULL CONSTRAINT DF_Students_Grade DEFAULT N'1. Sınıf',
        [Phone] NVARCHAR(30) NOT NULL,
        [CreatedAt] DATETIME2(7) NOT NULL CONSTRAINT DF_Students_CreatedAt DEFAULT GETUTCDATE(),
        [LastLogin] DATETIME2(7) NULL,

        CONSTRAINT PK_Students PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT UQ_Students_Email UNIQUE ([StudentEmail]),
        CONSTRAINT UQ_Students_TcNo UNIQUE ([TcNo]),
        CONSTRAINT UQ_Students_StudentNo UNIQUE ([StudentNo])
    );

    CREATE NONCLUSTERED INDEX IX_Students_Email ON dbo.Students ([StudentEmail]);
    CREATE NONCLUSTERED INDEX IX_Students_Faculty ON dbo.Students ([Faculty]);
END
GO

-- ==================================================================================
-- 7. BAŞLANGIÇ VERİLERİ (SEED DATA)
-- Görev birimleri ve sahaları
-- ==================================================================================
-- Örnek birim/kişi verileri dağıtım kopyasından çıkarıldı.
