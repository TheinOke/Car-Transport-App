USE [CarTransport];
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

BEGIN TRANSACTION;
DECLARE @BranchId int = (SELECT TOP (1) BranchId FROM dbo.Branch WHERE IsActive = 1 ORDER BY BranchId);
IF @BranchId IS NULL
    THROW 50006, 'Add an active branch before loading the demo fleet.', 1;

DECLARE @DemoFleet TABLE
(
    VehicleType nvarchar(80), Brand nvarchar(80), Model nvarchar(80),
    HourlyRate decimal(19,2), DailyRate decimal(19,2), Registration nvarchar(40), Seats tinyint
);
INSERT @DemoFleet VALUES
    (N'Sedan', N'Toyota', N'Corolla', 12000, 85000, N'DEMO-001', 4),
    (N'SUV', N'Toyota', N'Fortuner', 18000, 135000, N'DEMO-002', 6),
    (N'Hatchback', N'Honda', N'Fit', 9500, 65000, N'DEMO-003', 4),
    (N'MPV', N'Toyota', N'Innova', 15500, 110000, N'DEMO-004', 6),
    (N'Minivan', N'Nissan', N'NV350', 19000, 145000, N'DEMO-005', 9),
    (N'Pickup truck', N'Ford', N'Ranger', 17500, 130000, N'DEMO-006', 4),
    (N'Luxury sedan', N'Lexus', N'ES 300h', 25000, 185000, N'DEMO-007', 4);

INSERT dbo.VehicleType (Name)
SELECT DISTINCT sample.VehicleType
FROM @DemoFleet AS sample
WHERE NOT EXISTS (SELECT 1 FROM dbo.VehicleType WHERE Name = sample.VehicleType);

INSERT dbo.VehicleModel (VehicleTypeId, Brand, Model, HourlyRate, DailyRate)
SELECT category.VehicleTypeId, sample.Brand, sample.Model, sample.HourlyRate, sample.DailyRate
FROM @DemoFleet AS sample
JOIN dbo.VehicleType AS category ON category.Name = sample.VehicleType
WHERE NOT EXISTS (SELECT 1 FROM dbo.VehicleModel WHERE Brand = sample.Brand AND Model = sample.Model);
DECLARE @ModelsAdded int = @@ROWCOUNT;

INSERT dbo.Vehicle (VehicleTypeId, VehicleModelId, BranchId, RegistrationNumber, PassengerCapacity)
SELECT model.VehicleTypeId, model.VehicleModelId, @BranchId, sample.Registration, sample.Seats
FROM @DemoFleet AS sample
JOIN dbo.VehicleModel AS model ON model.Brand = sample.Brand AND model.Model = sample.Model
WHERE model.IsActive = 1
    AND NOT EXISTS (SELECT 1 FROM dbo.Vehicle WHERE RegistrationNumber = sample.Registration);
DECLARE @CarsAdded int = @@ROWCOUNT;

INSERT dbo.Driver (FullName, Phone)
SELECT sample.FullName, sample.Phone
FROM (VALUES (N'Demo Driver 01', N'000-000-0001'), (N'Demo Driver 02', N'000-000-0002'),
    (N'Demo Driver 03', N'000-000-0003'), (N'Demo Driver 04', N'000-000-0004')) AS sample(FullName, Phone)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Driver WHERE FullName = sample.FullName);
DECLARE @DriversAdded int = @@ROWCOUNT;

COMMIT TRANSACTION;
SELECT @ModelsAdded AS ModelsAdded, @CarsAdded AS CarsAdded, @DriversAdded AS DriversAdded;
