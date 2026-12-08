USE [CarTransport];
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersion WITH (UPDLOCK, HOLDLOCK) WHERE VersionNumber = 5)
BEGIN
    CREATE TABLE dbo.VehicleModel
    (
        VehicleModelId int IDENTITY CONSTRAINT PK_VehicleModel PRIMARY KEY,
        VehicleTypeId int NOT NULL CONSTRAINT FK_VehicleModel_Type REFERENCES dbo.VehicleType(VehicleTypeId),
        Brand nvarchar(80) NOT NULL,
        Model nvarchar(80) NOT NULL,
        HourlyRate decimal(19,2) NOT NULL,
        DailyRate decimal(19,2) NOT NULL,
        CONSTRAINT UQ_VehicleModel_BrandAndModel UNIQUE (Brand, Model),
        CONSTRAINT UQ_VehicleModel_TypeAndModel UNIQUE (VehicleTypeId, VehicleModelId),
        CONSTRAINT CK_VehicleModel_PositiveRates CHECK (HourlyRate > 0 AND DailyRate > 0)
    );

    ALTER TABLE dbo.Vehicle ADD VehicleModelId int NULL;
    ALTER TABLE dbo.VehicleReservation ADD RequestedVehicleModelId int NULL,
        BillingUnit varchar(4) NULL, BillableUnits int NULL, UnitRate decimal(19,2) NULL;

    EXEC(N'ALTER TABLE dbo.Vehicle ADD CONSTRAINT FK_Vehicle_VehicleModel
        FOREIGN KEY (VehicleTypeId, VehicleModelId) REFERENCES dbo.VehicleModel(VehicleTypeId, VehicleModelId);
    ALTER TABLE dbo.VehicleReservation ADD CONSTRAINT FK_Reservation_VehicleModel
        FOREIGN KEY (RequestedVehicleTypeId, RequestedVehicleModelId) REFERENCES dbo.VehicleModel(VehicleTypeId, VehicleModelId);
    ALTER TABLE dbo.VehicleReservation ADD CONSTRAINT CK_Reservation_RateSnapshot CHECK
    (
        (RequestedVehicleModelId IS NULL AND BillingUnit IS NULL AND BillableUnits IS NULL AND UnitRate IS NULL)
        OR (RequestedVehicleModelId IS NOT NULL AND BillingUnit IS NOT NULL AND BillingUnit IN (''Hour'', ''Day'')
            AND BillableUnits IS NOT NULL AND BillableUnits > 0 AND UnitRate IS NOT NULL AND UnitRate > 0
            AND BasePrice = BillableUnits * UnitRate)
    );');

    INSERT dbo.SchemaVersion (VersionNumber) VALUES (5);
END;
COMMIT TRANSACTION;
