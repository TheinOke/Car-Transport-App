USE [CarTransport];
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersion WITH (UPDLOCK, HOLDLOCK) WHERE VersionNumber = 6)
BEGIN
    ALTER TABLE dbo.VehicleModel ADD IsActive bit NOT NULL
        CONSTRAINT DF_VehicleModel_IsActive DEFAULT 1;
    ALTER TABLE dbo.VehicleReservation ADD ModelDisplayName nvarchar(161) NULL;
    EXEC(N'UPDATE reservation SET ModelDisplayName = CONCAT(model.Brand, N'' '', model.Model)
        FROM dbo.VehicleReservation AS reservation
        JOIN dbo.VehicleModel AS model ON model.VehicleModelId = reservation.RequestedVehicleModelId;');

    INSERT dbo.SchemaVersion (VersionNumber) VALUES (6);
END;
COMMIT TRANSACTION;
