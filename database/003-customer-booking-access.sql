USE [CarTransport];
GO
SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.SchemaVersion WITH (UPDLOCK, HOLDLOCK) WHERE VersionNumber = 3)
BEGIN
    ALTER TABLE dbo.Booking ADD CustomerAccessId uniqueidentifier NULL;
    EXEC(N'CREATE INDEX IX_Booking_CustomerAccess ON dbo.Booking(CustomerAccessId, CreatedAtUtc);');
    INSERT dbo.SchemaVersion (VersionNumber) VALUES (3);
END;
COMMIT TRANSACTION;
