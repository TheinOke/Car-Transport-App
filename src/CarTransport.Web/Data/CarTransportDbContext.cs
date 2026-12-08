using CarTransport.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CarTransport.Web.Data;

public sealed class CarTransportDbContext(DbContextOptions<CarTransportDbContext> options)
    : DbContext(options)
{
    public DbSet<BookingSettings> BookingSettings => Set<BookingSettings>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<VehicleType> VehicleTypes => Set<VehicleType>();
    public DbSet<VehicleModel> VehicleModels => Set<VehicleModel>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<VehicleReservation> VehicleReservations => Set<VehicleReservation>();
    public DbSet<VehicleUnavailability> VehicleBlocks => Set<VehicleUnavailability>();
    public DbSet<DriverUnavailability> DriverBlocks => Set<DriverUnavailability>();
    public DbSet<CustomerAccount> CustomerAccounts => Set<CustomerAccount>();
    public DbSet<BookingSummaryRow> BookingSummaries => Set<BookingSummaryRow>();
    public DbSet<BookingPayment> Payments => Set<BookingPayment>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("dbo");

        modelBuilder.Entity<BookingSettings>(settings =>
        {
            settings.ToTable("BookingSettings");
            settings.HasKey(row => row.BookingSettingsId);
            settings.Property(row => row.BookingSettingsId).ValueGeneratedNever();
            settings.Property(row => row.DepositPercentage).HasPrecision(5, 2);
        });

        modelBuilder.Entity<Customer>(customer =>
        {
            customer.ToTable("Customer");
            customer.Property(row => row.FullName).HasMaxLength(160);
            customer.Property(row => row.Phone).HasMaxLength(40);
            customer.Property(row => row.Email).HasMaxLength(254);
        });

        modelBuilder.Entity<CustomerAccount>(account =>
        {
            account.ToTable("CustomerAccount");
            account.HasKey(row => row.CustomerId);
            account.HasOne(row => row.Customer).WithOne().HasForeignKey<CustomerAccount>(row => row.CustomerId);
            account.Property(row => row.NormalizedEmail).HasMaxLength(254);
            account.Property(row => row.PasswordHash).HasMaxLength(512);
            account.Property(row => row.ProtectedNrc).HasMaxLength(512);
            account.Property(row => row.Address).HasMaxLength(300);
        });

        modelBuilder.Entity<BookingSummaryRow>().HasNoKey().ToView("BookingSummary");
        modelBuilder.Entity<BookingPayment>().ToTable("Payment").HasKey(row => row.PaymentId);
        modelBuilder.Entity<BookingPayment>().Property(row => row.Amount).HasPrecision(19, 2);
        modelBuilder.Entity<BookingPayment>().Property(row => row.RecordedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        modelBuilder.Entity<BookingPayment>().Property(row => row.EntryType).HasColumnType("varchar(8)");
        modelBuilder.Entity<StaffMember>().ToTable("StaffMember").Property(row => row.FullName).HasMaxLength(160);

        modelBuilder.Entity<Booking>(booking =>
        {
            booking.ToTable("Booking");
            booking.Property(row => row.BookingReference).HasMaxLength(32);
            booking.Property(row => row.CurrencyCode).HasColumnType("char(3)");
            booking.Property(row => row.CreatedAtUtc).HasPrecision(0).HasDefaultValueSql("SYSUTCDATETIME()");
            booking.Property(row => row.DepositPercentageAtConfirmation).HasPrecision(5, 2);
            booking.Property(row => row.RequiredDepositAmount).HasPrecision(19, 2);
            booking.HasOne(row => row.Customer).WithMany().HasForeignKey(row => row.CustomerId);
            booking.HasMany(row => row.Reservations).WithOne().HasForeignKey(row => row.BookingId);
        });

        modelBuilder.Entity<VehicleReservation>(reservation =>
        {
            reservation.ToTable("VehicleReservation");
            reservation.Property(row => row.ServiceType).HasColumnType("varchar(12)");
            reservation.Property(row => row.ReservationStatus).HasColumnType("varchar(12)");
            reservation.Property(row => row.StartsAtUtc).HasPrecision(0);
            reservation.Property(row => row.EndsAtUtc).HasPrecision(0);
            reservation.Property(row => row.PickupAddress).HasMaxLength(300);
            reservation.Property(row => row.DestinationAddress).HasMaxLength(300);
            reservation.Property(row => row.BasePrice).HasPrecision(19, 2);
            reservation.Property(row => row.UnitRate).HasPrecision(19, 2);
            reservation.Property(row => row.BillingUnit).HasColumnType("varchar(4)");
            reservation.Property(row => row.ModelDisplayName).HasMaxLength(161);
            reservation.HasOne(row => row.RequestedVehicleModel).WithMany()
                .HasForeignKey(row => row.RequestedVehicleModelId);
            reservation.HasOne(row => row.RequestedVehicleType).WithMany()
                .HasForeignKey(row => row.RequestedVehicleTypeId);
            reservation.HasOne<Branch>().WithMany().HasForeignKey(row => row.BranchId);
            reservation.HasOne(row => row.Vehicle).WithMany().HasForeignKey(row => row.VehicleId);
            reservation.HasOne(row => row.Driver).WithMany().HasForeignKey(row => row.DriverId);
            reservation.HasOne(row => row.ReadyByStaff).WithMany().HasForeignKey(row => row.ReadyByStaffId);
        });

        modelBuilder.Entity<Vehicle>(vehicle =>
        {
            vehicle.ToTable("Vehicle");
            vehicle.Property(row => row.RegistrationNumber).HasMaxLength(40);
        });

        modelBuilder.Entity<VehicleModel>(model =>
        {
            model.ToTable("VehicleModel");
            model.Property(row => row.Brand).HasMaxLength(80);
            model.Property(row => row.Model).HasMaxLength(80);
            model.Property(row => row.HourlyRate).HasPrecision(19, 2);
            model.Property(row => row.DailyRate).HasPrecision(19, 2);
        });

        modelBuilder.Entity<Driver>(driver =>
        {
            driver.ToTable("Driver");
            driver.Property(row => row.FullName).HasMaxLength(160);
            driver.Property(row => row.Phone).HasMaxLength(40);
        });

        modelBuilder.Entity<VehicleUnavailability>().ToTable("VehicleUnavailability");
        modelBuilder.Entity<DriverUnavailability>().ToTable("DriverUnavailability");

        modelBuilder.Entity<VehicleType>(vehicleType =>
        {
            vehicleType.ToTable("VehicleType");
            vehicleType.Property(row => row.Name).HasMaxLength(80);
        });

        modelBuilder.Entity<Branch>(branch =>
        {
            branch.ToTable("Branch");
            branch.Property(row => row.Name).HasMaxLength(120);
        });
    }
}
