:ON ERROR EXIT
USE [master];
GO
IF DB_ID(N'CarTransport') IS NULL
    CREATE DATABASE [CarTransport];
GO
USE [CarTransport];
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.SchemaVersion', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.SchemaVersion WHERE VersionNumber = 1)
    BEGIN
        PRINT 'Schema version 1 is already applied.';
        COMMIT TRANSACTION;
        RETURN;
    END;
    THROW 50001, 'SchemaVersion exists without the expected version.', 1;
END;

CREATE TABLE dbo.SchemaVersion
(
    VersionNumber int NOT NULL CONSTRAINT PK_SchemaVersion PRIMARY KEY,
    AppliedAtUtc datetime2(0) NOT NULL CONSTRAINT DF_SchemaVersion_AppliedAt DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.BookingSettings
(
    BookingSettingsId tinyint NOT NULL CONSTRAINT PK_BookingSettings PRIMARY KEY,
    DepositPercentage decimal(5,2) NOT NULL,
    SelfDriveTurnaroundMinutes smallint NOT NULL,
    CONSTRAINT CK_BookingSettings_SingleRow CHECK (BookingSettingsId = 1),
    CONSTRAINT CK_BookingSettings_Deposit CHECK (DepositPercentage > 0 AND DepositPercentage <= 100),
    CONSTRAINT CK_BookingSettings_Turnaround CHECK (SelfDriveTurnaroundMinutes >= 0)
);

INSERT dbo.BookingSettings (BookingSettingsId, DepositPercentage, SelfDriveTurnaroundMinutes)
VALUES (1, 60.00, 30);

CREATE TABLE dbo.Customer
(
    CustomerId int IDENTITY CONSTRAINT PK_Customer PRIMARY KEY,
    FullName nvarchar(160) NOT NULL,
    Phone nvarchar(40) NOT NULL,
    Email nvarchar(254) NULL
);

CREATE TABLE dbo.Branch
(
    BranchId int IDENTITY CONSTRAINT PK_Branch PRIMARY KEY,
    Name nvarchar(120) NOT NULL,
    Address nvarchar(300) NOT NULL,
    IsActive bit NOT NULL CONSTRAINT DF_Branch_IsActive DEFAULT 1
);

CREATE TABLE dbo.StaffMember
(
    StaffMemberId int IDENTITY CONSTRAINT PK_StaffMember PRIMARY KEY,
    FullName nvarchar(160) NOT NULL,
    IsActive bit NOT NULL CONSTRAINT DF_StaffMember_IsActive DEFAULT 1
);

CREATE TABLE dbo.VehicleType
(
    VehicleTypeId int IDENTITY CONSTRAINT PK_VehicleType PRIMARY KEY,
    Name nvarchar(80) NOT NULL CONSTRAINT UQ_VehicleType_Name UNIQUE
);

CREATE TABLE dbo.Vehicle
(
    VehicleId int IDENTITY CONSTRAINT PK_Vehicle PRIMARY KEY,
    VehicleTypeId int NOT NULL CONSTRAINT FK_Vehicle_VehicleType REFERENCES dbo.VehicleType(VehicleTypeId),
    BranchId int NOT NULL CONSTRAINT FK_Vehicle_Branch REFERENCES dbo.Branch(BranchId),
    RegistrationNumber nvarchar(40) NOT NULL CONSTRAINT UQ_Vehicle_Registration UNIQUE,
    PassengerCapacity tinyint NOT NULL CONSTRAINT CK_Vehicle_Capacity CHECK (PassengerCapacity > 0),
    IsActive bit NOT NULL CONSTRAINT DF_Vehicle_IsActive DEFAULT 1
);

CREATE TABLE dbo.Driver
(
    DriverId int IDENTITY CONSTRAINT PK_Driver PRIMARY KEY,
    FullName nvarchar(160) NOT NULL,
    Phone nvarchar(40) NOT NULL,
    IsActive bit NOT NULL CONSTRAINT DF_Driver_IsActive DEFAULT 1
);

CREATE TABLE dbo.Booking
(
    BookingId int IDENTITY CONSTRAINT PK_Booking PRIMARY KEY,
    BookingReference nvarchar(32) NOT NULL CONSTRAINT UQ_Booking_Reference UNIQUE,
    CustomerId int NOT NULL CONSTRAINT FK_Booking_Customer REFERENCES dbo.Customer(CustomerId),
    CurrencyCode char(3) NOT NULL,
    CreatedAtUtc datetime2(0) NOT NULL CONSTRAINT DF_Booking_CreatedAt DEFAULT SYSUTCDATETIME(),
    ConfirmedAtUtc datetime2(0) NULL,
    DepositPercentageAtConfirmation decimal(5,2) NULL,
    RequiredDepositAmount decimal(19,2) NULL,
    CONSTRAINT CK_Booking_DepositSnapshot CHECK
    (
        (ConfirmedAtUtc IS NULL AND DepositPercentageAtConfirmation IS NULL AND RequiredDepositAmount IS NULL)
        OR
        (ConfirmedAtUtc IS NOT NULL AND DepositPercentageAtConfirmation IS NOT NULL
            AND DepositPercentageAtConfirmation > 0 AND DepositPercentageAtConfirmation <= 100
            AND RequiredDepositAmount IS NOT NULL AND RequiredDepositAmount >= 0)
    )
);

CREATE TABLE dbo.VehicleReservation
(
    VehicleReservationId int IDENTITY CONSTRAINT PK_VehicleReservation PRIMARY KEY,
    BookingId int NOT NULL CONSTRAINT FK_Reservation_Booking REFERENCES dbo.Booking(BookingId),
    RequestedVehicleTypeId int NOT NULL CONSTRAINT FK_Reservation_RequestedVehicleType REFERENCES dbo.VehicleType(VehicleTypeId),
    VehicleId int NULL CONSTRAINT FK_Reservation_Vehicle REFERENCES dbo.Vehicle(VehicleId),
    DriverId int NULL CONSTRAINT FK_Reservation_Driver REFERENCES dbo.Driver(DriverId),
    BranchId int NULL CONSTRAINT FK_Reservation_Branch REFERENCES dbo.Branch(BranchId),
    ServiceType varchar(12) NOT NULL,
    ReservationStatus varchar(12) NOT NULL CONSTRAINT DF_Reservation_Status DEFAULT 'Draft',
    StartsAtUtc datetime2(0) NOT NULL,
    EndsAtUtc datetime2(0) NOT NULL,
    PickupAddress nvarchar(300) NULL,
    DestinationAddress nvarchar(300) NULL,
    PassengerCount tinyint NULL CONSTRAINT CK_Reservation_Passengers CHECK (PassengerCount > 0),
    BasePrice decimal(19,2) NOT NULL CONSTRAINT CK_Reservation_BasePrice CHECK (BasePrice >= 0),
    TurnaroundMinutes smallint NULL,
    StartedAtUtc datetime2(0) NULL,
    EndedAtUtc datetime2(0) NULL,
    ReadyAtUtc datetime2(0) NULL,
    ReadyByStaffId int NULL CONSTRAINT FK_Reservation_ReadyByStaff REFERENCES dbo.StaffMember(StaffMemberId),
    CONSTRAINT UQ_Reservation_BookingAndId UNIQUE (BookingId, VehicleReservationId),
    CONSTRAINT CK_Reservation_Window CHECK (StartsAtUtc < EndsAtUtc),
    CONSTRAINT CK_Reservation_Status CHECK
        (ReservationStatus IN ('Draft', 'Confirmed', 'Active', 'Completed', 'Cancelled')),
    CONSTRAINT CK_Reservation_ServiceDetails CHECK
    (
        (ServiceType = 'SelfDrive' AND BranchId IS NOT NULL AND DriverId IS NULL
            AND PickupAddress IS NULL AND DestinationAddress IS NULL)
        OR
        (ServiceType = 'Chauffeured' AND BranchId IS NULL AND PickupAddress IS NOT NULL
            AND DestinationAddress IS NOT NULL AND TurnaroundMinutes IS NULL
            AND ReadyAtUtc IS NULL AND ReadyByStaffId IS NULL)
    ),
    CONSTRAINT CK_Reservation_Assignment CHECK
    (
        (ReservationStatus NOT IN ('Confirmed', 'Active', 'Completed') OR VehicleId IS NOT NULL)
        AND
        (StartedAtUtc IS NULL OR (VehicleId IS NOT NULL AND (ServiceType = 'SelfDrive' OR DriverId IS NOT NULL)))
    ),
    CONSTRAINT CK_Reservation_Custody CHECK
    (
        (ReservationStatus NOT IN ('Draft', 'Confirmed') OR StartedAtUtc IS NULL)
        AND (ReservationStatus NOT IN ('Active', 'Completed') OR StartedAtUtc IS NOT NULL)
        AND (ReservationStatus <> 'Completed' OR EndedAtUtc IS NOT NULL)
        AND (EndedAtUtc IS NULL OR (StartedAtUtc IS NOT NULL AND EndedAtUtc >= StartedAtUtc))
    ),
    CONSTRAINT CK_Reservation_Turnaround CHECK
    (
        (TurnaroundMinutes IS NULL OR TurnaroundMinutes >= 0)
        AND
        (ServiceType <> 'SelfDrive' OR (ReservationStatus IN ('Draft', 'Cancelled') AND StartedAtUtc IS NULL)
            OR TurnaroundMinutes IS NOT NULL)
    ),
    CONSTRAINT CK_Reservation_ReadySignOff CHECK
    (
        (ReadyAtUtc IS NULL AND ReadyByStaffId IS NULL)
        OR
        (ServiceType = 'SelfDrive' AND EndedAtUtc IS NOT NULL AND TurnaroundMinutes IS NOT NULL
            AND ReadyByStaffId IS NOT NULL AND ReadyAtUtc IS NOT NULL
            AND ReadyAtUtc >= DATEADD(MINUTE, TurnaroundMinutes,
                CASE WHEN EndedAtUtc > EndsAtUtc THEN EndedAtUtc ELSE EndsAtUtc END))
    )
);

CREATE TABLE dbo.VehicleUnavailability
(
    VehicleUnavailabilityId int IDENTITY CONSTRAINT PK_VehicleUnavailability PRIMARY KEY,
    VehicleId int NOT NULL CONSTRAINT FK_VehicleUnavailability_Vehicle REFERENCES dbo.Vehicle(VehicleId),
    StartsAtUtc datetime2(0) NOT NULL,
    EndsAtUtc datetime2(0) NULL,
    IsUrgent bit NOT NULL CONSTRAINT DF_VehicleUnavailability_IsUrgent DEFAULT 0,
    Reason nvarchar(300) NOT NULL,
    CONSTRAINT CK_VehicleUnavailability_Window CHECK
        ((EndsAtUtc IS NOT NULL AND StartsAtUtc < EndsAtUtc) OR (IsUrgent = 1 AND EndsAtUtc IS NULL))
);

CREATE TABLE dbo.DriverUnavailability
(
    DriverUnavailabilityId int IDENTITY CONSTRAINT PK_DriverUnavailability PRIMARY KEY,
    DriverId int NOT NULL CONSTRAINT FK_DriverUnavailability_Driver REFERENCES dbo.Driver(DriverId),
    StartsAtUtc datetime2(0) NOT NULL,
    EndsAtUtc datetime2(0) NOT NULL,
    Reason nvarchar(300) NOT NULL,
    CONSTRAINT CK_DriverUnavailability_Window CHECK (StartsAtUtc < EndsAtUtc)
);

CREATE TABLE dbo.RentalExtension
(
    RentalExtensionId int IDENTITY CONSTRAINT PK_RentalExtension PRIMARY KEY,
    BookingId int NOT NULL,
    OriginalReservationId int NOT NULL,
    ReplacementReservationId int NULL,
    PreviousEndsAtUtc datetime2(0) NOT NULL,
    ExtendedUntilUtc datetime2(0) NOT NULL,
    BillingUnit varchar(4) NOT NULL CONSTRAINT CK_RentalExtension_BillingUnit CHECK (BillingUnit IN ('Hour', 'Day')),
    BillableQuantity decimal(9,2) NOT NULL CONSTRAINT CK_RentalExtension_Quantity CHECK (BillableQuantity > 0),
    AgreedUnitRate decimal(19,2) NOT NULL CONSTRAINT CK_RentalExtension_Rate CHECK (AgreedUnitRate >= 0),
    CONSTRAINT UQ_RentalExtension_BookingAndId UNIQUE (BookingId, RentalExtensionId),
    CONSTRAINT FK_RentalExtension_OriginalReservation FOREIGN KEY (BookingId, OriginalReservationId)
        REFERENCES dbo.VehicleReservation(BookingId, VehicleReservationId),
    CONSTRAINT FK_RentalExtension_ReplacementReservation FOREIGN KEY (BookingId, ReplacementReservationId)
        REFERENCES dbo.VehicleReservation(BookingId, VehicleReservationId),
    CONSTRAINT CK_RentalExtension_Window CHECK (PreviousEndsAtUtc < ExtendedUntilUtc),
    CONSTRAINT CK_RentalExtension_DifferentReservation CHECK (OriginalReservationId <> ReplacementReservationId)
);

CREATE TABLE dbo.Payment
(
    PaymentId int IDENTITY CONSTRAINT PK_Payment PRIMARY KEY,
    BookingId int NOT NULL CONSTRAINT FK_Payment_Booking REFERENCES dbo.Booking(BookingId),
    RentalExtensionId int NULL,
    EntryType varchar(8) NOT NULL CONSTRAINT CK_Payment_EntryType CHECK (EntryType IN ('Receipt', 'Refund')),
    Amount decimal(19,2) NOT NULL CONSTRAINT CK_Payment_Amount CHECK (Amount > 0),
    RecordedAtUtc datetime2(0) NOT NULL CONSTRAINT DF_Payment_RecordedAt DEFAULT SYSUTCDATETIME(),
    Reference nvarchar(120) NULL,
    CONSTRAINT FK_Payment_RentalExtension FOREIGN KEY (BookingId, RentalExtensionId)
        REFERENCES dbo.RentalExtension(BookingId, RentalExtensionId)
);

CREATE INDEX IX_Booking_Customer ON dbo.Booking(CustomerId, CreatedAtUtc);
CREATE INDEX IX_Reservation_Booking ON dbo.VehicleReservation(BookingId)
    INCLUDE (ReservationStatus, StartedAtUtc, BasePrice);
CREATE INDEX IX_Reservation_VehicleSchedule ON dbo.VehicleReservation(VehicleId, StartsAtUtc)
    INCLUDE (EndsAtUtc, TurnaroundMinutes, ReservationStatus, StartedAtUtc, EndedAtUtc, ReadyAtUtc)
    WHERE VehicleId IS NOT NULL;
CREATE INDEX IX_Reservation_DriverSchedule ON dbo.VehicleReservation(DriverId, StartsAtUtc)
    INCLUDE (EndsAtUtc, ReservationStatus, StartedAtUtc, EndedAtUtc)
    WHERE DriverId IS NOT NULL;
CREATE INDEX IX_VehicleUnavailability_Schedule ON dbo.VehicleUnavailability(VehicleId, StartsAtUtc)
    INCLUDE (EndsAtUtc, IsUrgent);
CREATE INDEX IX_DriverUnavailability_Schedule ON dbo.DriverUnavailability(DriverId, StartsAtUtc)
    INCLUDE (EndsAtUtc);
CREATE UNIQUE INDEX UX_RentalExtension_Replacement
    ON dbo.RentalExtension(ReplacementReservationId) WHERE ReplacementReservationId IS NOT NULL;
CREATE INDEX IX_Payment_BookingAndExtension ON dbo.Payment(BookingId, RentalExtensionId)
    INCLUDE (EntryType, Amount);

EXEC(N'CREATE VIEW dbo.BookingSummary AS
    SELECT b.BookingId,
           CASE
               WHEN r.ReservationCount = 0 THEN ''Draft''
               WHEN r.CancelledCount = r.ReservationCount THEN ''Cancelled''
               WHEN r.CompletedCount + r.CancelledCount = r.ReservationCount THEN ''Completed''
               WHEN r.StartedCount > 0 THEN ''Active''
               WHEN r.ConfirmedCount > 0 THEN ''Confirmed''
               ELSE ''Draft''
           END AS BookingStatus,
           COALESCE(r.BaseTotal, 0) AS BaseTotal,
           COALESCE(p.BasePaid, 0) AS BasePaid,
           CAST(COALESCE(r.BaseTotal, 0) AS decimal(28,2))
               - CAST(COALESCE(p.BasePaid, 0) AS decimal(28,2)) AS BaseBalance
    FROM dbo.Booking AS b
    CROSS APPLY
    (
        SELECT COUNT_BIG(*) AS ReservationCount,
               COUNT_BIG(CASE WHEN ReservationStatus = ''Cancelled'' THEN 1 END) AS CancelledCount,
               COUNT_BIG(CASE WHEN ReservationStatus = ''Completed'' THEN 1 END) AS CompletedCount,
               COUNT_BIG(CASE WHEN ReservationStatus = ''Confirmed'' THEN 1 END) AS ConfirmedCount,
               COUNT_BIG(StartedAtUtc) AS StartedCount,
               SUM(CASE WHEN ReservationStatus <> ''Cancelled'' THEN BasePrice ELSE 0 END) AS BaseTotal
        FROM dbo.VehicleReservation AS vr
        WHERE vr.BookingId = b.BookingId
    ) AS r
    CROSS APPLY
    (
        SELECT SUM(CASE WHEN EntryType = ''Receipt'' THEN Amount ELSE -Amount END) AS BasePaid
        FROM dbo.Payment AS p
        WHERE p.BookingId = b.BookingId AND p.RentalExtensionId IS NULL
    ) AS p;');

INSERT dbo.SchemaVersion (VersionNumber) VALUES (1);
COMMIT TRANSACTION;
PRINT 'Applied CarTransport schema version 1.';
