# Car Transport database

The Docker Compose project starts a local SQL Server 2022 Developer instance, waits for it to accept connections, and runs the versioned schema initializer. SQL Server listens on loopback. A named volume retains the database when the containers stop.

```powershell
docker compose up -d
docker compose ps -a
docker compose logs db-init
```

The initializer should exit with code 0. The database is `CarTransport`. Connect to `localhost,1433` with SQL Server authentication and the local administrator password from `.env`. The host port can be changed with `SQLSERVER_PORT`. Enable **Trust server certificate** for this local instance. On a fresh checkout, copy `.env.example` to `.env` and set a strong, unique password before starting. Keep `.env` private.

Use `docker compose down` to stop the project and preserve its data. Schema version 1 is applied once. Add later schema changes as new migrations.

## Reading the schema

- Start with `Customer`, `Booking`, and `VehicleReservation`. One booking owns one or more reservations. Each row represents one requested car.
- `BookingSummary` derives the booking status and base balance. Payments linked to an extension are tracked separately from that base balance.
- `BookingSettings` starts at a 60% deposit and a 30-minute self-drive turnaround. The 30 minutes is an editable starting value. Schedule and custody timestamps use UTC.
- SQL constraints validate fields on a single row and keep related records in the same booking. The later C# service will enforce status transitions, concurrent scheduling, deposit and balance gates, and custody checks in its dispatch workflows.

## Run the MVC starter

From the project root, run:

```powershell
dotnet build .\CarTransport.slnx
dotnet run --project .\src\CarTransport.Web --launch-profile http
```

Open the localhost address displayed by .NET. The project is the standard ASP.NET Core MVC template targeting .NET 11. You can run it independently of Docker.

## Learn one feature at a time

### 1. Follow an MVC request

Open `src/CarTransport.Web/Program.cs` and find the default route. A request to `/` reaches `HomeController.Index()`. The `View()` call renders `Views/Home/Index.cshtml`. Put a breakpoint in the action, then load the home page.

Your first exercise is to add a `BookingsController` with an `Index` action and a matching `Views/Bookings/Index.cshtml`. Pass a typed view model with two sample reservations and show them at `/Bookings`. Check what happens with an empty list.

### 2. Read one existing SQL Server table

When you are ready to make the connection yourself:

1. Run `docker compose up -d` and `docker compose wait db-init` from the project root.
2. Add the SQL Server provider with `dotnet add .\src\CarTransport.Web package Microsoft.EntityFrameworkCore.SqlServer --version 11.0.0`.
3. Initialize development secrets with `dotnet user-secrets init --project .\src\CarTransport.Web`. Store the connection string under `ConnectionStrings:CarTransport` in User Secrets. Use the SQL Server port and password from your local `.env`. [Microsoft Learn guide to development secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-11.0).
4. Read the `dbo.BookingSettings` definition in the SQL schema. Create a C# model for its three columns and a `CarTransportDbContext`. Map the table, its primary key, and the deposit precision. Register the context with `AddDbContext` and `UseSqlServer` in `Program.cs`. [Microsoft Learn guide to configuring a DbContext](https://learn.microsoft.com/en-us/ef/core/miscellaneous/configuring-dbcontext).
5. Inject the context into a controller and write a read-only LINQ query for the row whose key is `1`. Render the returned deposit and turnaround on a Razor view. With the initial database defaults, expect 60% and 30 minutes.

Docker Compose applies the existing SQL schema. While using it as the schema source, map EF Core to the existing tables and leave database creation and migrations out of MVC startup.

### 3. Build the first booking workflow

Map `Customer`, `Booking`, and `VehicleReservation` and follow the two foreign keys in the SQL schema. Start with a read-only booking list. Then write a form that saves one draft booking with two reservations under a single booking reference. Verify both items are stored before moving on to assignment, confirmation, and payments.
