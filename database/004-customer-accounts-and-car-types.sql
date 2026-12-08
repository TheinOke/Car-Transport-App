USE [CarTransport];
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersion WITH (UPDLOCK, HOLDLOCK) WHERE VersionNumber = 4)
BEGIN
    CREATE TABLE dbo.CustomerAccount
    (
        CustomerId int NOT NULL CONSTRAINT PK_CustomerAccount PRIMARY KEY
            CONSTRAINT FK_CustomerAccount_Customer REFERENCES dbo.Customer(CustomerId),
        NormalizedEmail nvarchar(254) NOT NULL CONSTRAINT UQ_CustomerAccount_Email UNIQUE,
        PasswordHash nvarchar(512) NOT NULL,
        ProtectedNrc nvarchar(512) NOT NULL,
        Address nvarchar(300) NOT NULL
    );

    ALTER TABLE dbo.Payment ADD SubmissionId uniqueidentifier NULL;
    EXEC(N'CREATE UNIQUE INDEX UX_Payment_SubmissionId ON dbo.Payment(SubmissionId) WHERE SubmissionId IS NOT NULL;');

    INSERT dbo.VehicleType (Name)
    SELECT defaults.Name
    FROM (VALUES (N'Hatchback'), (N'MPV'), (N'Minivan'), (N'Pickup truck'), (N'Luxury sedan')) AS defaults(Name)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.VehicleType AS existing WHERE existing.Name = defaults.Name);

    INSERT dbo.SchemaVersion (VersionNumber) VALUES (4);
END;
COMMIT TRANSACTION;
