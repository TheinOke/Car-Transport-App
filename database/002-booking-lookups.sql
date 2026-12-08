USE [CarTransport];
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

-- Serialize initializers before checking and recording the schema version.
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersion WITH (UPDLOCK, HOLDLOCK) WHERE VersionNumber = 2)
BEGIN
    INSERT dbo.VehicleType (Name)
    SELECT defaults.Name
    FROM (VALUES (N'Sedan'), (N'SUV')) AS defaults(Name)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.VehicleType AS existing WHERE existing.Name = defaults.Name);

    IF NOT EXISTS (SELECT 1 FROM dbo.Branch)
        INSERT dbo.Branch (Name, Address) VALUES (N'Yangon pickup branch', N'Yangon');

    INSERT dbo.SchemaVersion (VersionNumber) VALUES (2);
END;

COMMIT TRANSACTION;
