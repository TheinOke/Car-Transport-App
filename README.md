# Car Transport database

The Docker Compose project starts a local SQL Server 2022 Developer instance, waits for it to accept connections, and runs the versioned schema initializer. SQL Server listens on loopback. A named volume retains the database when the containers stop.

```powershell
docker compose up -d
docker compose ps -a
docker compose logs db-init
```

The initializer should exit with code 0. The database is `CarTransport`. Connect to `localhost,1433` with SQL Server authentication and the local administrator password from `.env`. The host port can be changed with `SQLSERVER_PORT`. Enable **Trust server certificate** for this local instance. On a fresh checkout, copy `.env.example` to `.env` and set a strong, unique password before starting. Keep `.env` private.

Use `docker compose down` to stop the project and preserve its data. The initializer applies each SQL script once and records the version in dbo.SchemaVersion.

## Reading the schema

- Start with `Customer`, `Booking`, and `VehicleReservation`. One booking owns one or more reservations. Each row represents one requested car.
- `BookingSummary` derives the booking status and base balance. Payments linked to an extension are tracked separately from that base balance.
- `BookingSettings` starts at a 60% deposit and a 30-minute self-drive turnaround. The 30 minutes is an editable starting value. Schedule and custody timestamps use UTC.
- SQL constraints validate fields on a single row and keep related records in the same booking. The later C# service will enforce status transitions, concurrent scheduling, deposit and balance gates, and custody checks in its dispatch workflows.

## Run the customer site and staff portal

From the project root, run:

```powershell
docker compose up -d
docker compose wait db-init
dotnet build .\CarTransport.slnx
dotnet run --project .\src\CarTransport.Web --launch-profile http
```

Open the localhost address displayed by .NET. The customer site uses `/` and the staff portal uses the Admin MVC area at `/Admin`. Both run in the same application and use the same SQL Server database.

Set a local staff password before signing in. The default username is `admin`; set `Admin:Username` to choose a different name.

```powershell
$staffPassword = Read-Host 'Choose a local staff password' -MaskInput
@{ 'Admin:Password' = $staffPassword } | ConvertTo-Json -Compress |
    dotnet user-secrets set --project .\src\CarTransport.Web
Remove-Variable staffPassword
```

The staff portal uses a single configuration-backed account for local development. Open `/Admin` directly in a staff browser session. The customer site has no staff link, and a signed-in customer receives HTTP 403 at staff URLs.

## Learn one feature at a time

### 1. Follow an MVC request

Open `src/CarTransport.Web/Program.cs` and find the default route. A request to `/` reaches `HomeController.Index()`. The `View()` call renders `Views/Home/Index.cshtml`. Put a breakpoint in the action, then load the home page.

The Bookings controller now demonstrates the full route, controller, and view flow with data from SQL Server.

### 2. Read booking settings from SQL Server

Run `docker compose up -d` and `docker compose wait db-init` from the project root. The project includes the EF Core SQL Server provider and a User Secrets ID.

Set `ConnectionStrings:CarTransport` in the web project's development User Secrets using the local password and port from `.env`:

```powershell
dotnet user-secrets set --project .\src\CarTransport.Web 'ConnectionStrings:CarTransport' 'Server=127.0.0.1,1433;Database=CarTransport;User ID=sa;Password=<local password>;Encrypt=True;TrustServerCertificate=True'
```

After signing in to `/Admin`, use the Booking settings link. The action reads row 1 from `dbo.BookingSettings`. With the initial database defaults, the view displays a 60% deposit and a 30-minute self-drive turnaround.

### 3. Create a draft booking

Register at `/Account/Register` with full name, NRC number, phone, email, address, and a password. Sign in by email and password. The app hashes the password and protects the NRC with ASP.NET Core Data Protection. Preserve the app's Data Protection keys when moving the local database and app together.

Open `/Bookings`, then choose **Request a booking**. Start with one car and use **Add another car** for each extra reservation. Choose a car model, hourly or daily pricing, and pickup and return times in Myanmar time. The application converts times to UTC when storing them and displays Myanmar time on the customer and staff screens. Self-drive requires an active pickup branch. Service with a driver requires pickup and destination addresses.

The booking and reservations are saved together as a draft under the current account. My Bookings shows the live status derived from the reservation statuses. Old guest bookings can be picked up by the same browser when its original booking cookie is present and the booking contact matches the account. Staff can still view all older bookings.

### 4. Assign a reservation

Open **Car models and rates** at `/Admin/CarModels` to add a brand, model, car type, and both rates in MMK. Add the cars in `/Admin/Fleet` using those models. Use **Link car model** on existing fleet cars so they can fulfill new model-specific requests.

The hourly rate applies per started hour. The daily rate applies per started 24-hour period. For example, a 90-minute hourly rental bills two hours. SQL Server stores the selected rate, quantity, and total on each reservation, so editing the catalog rate only affects future requests.

Open a booking in `/Admin`, select **Assign**, and pick a compatible car. The assignment screen shows the pickup and destination for a chauffeured trip, or the pickup and return branch for self-drive. A chauffeured driver can be assigned later. Older category-only drafts can still use the manual quote field.

Use **Add car type** to extend the catalog. The migration adds Hatchback, MPV, Minivan, Pickup truck, and Luxury sedan alongside the existing types.

Cars, drivers, and models have **Edit** and **Delete** actions. The app deletes unused records and archives records needed for booking or schedule history. Archived items can be restored. Cars and drivers assigned to confirmed or active reservations must be reassigned or cleared through the dispatch workflow before deletion. Editing a model preserves the model name and rate saved on prior booking requests.

## Load the local demo fleet

The optional seed adds seven model examples with sample MMK rates, seven cars with registrations `DEMO-001` through `DEMO-007`, and four fictional drivers. It keeps existing records and rates. Run it after the schema initializer completes.

```powershell
docker compose run --rm db-init -S sqlserver -U sa -C -b -i /database/seed-demo-fleet.sql
```

The demo rows appear in **Fleet and drivers** and **Car models and rates**.

Assignment validates schedule overlaps, vehicle maintenance, driver time off, and self-drive turnaround time. A draft assignment is tentative.

### 5. Update booking status

On the staff booking details page, record the actual deposit received. **Confirm booking** confirms all remaining draft reservations when their cars are available and the required deposit is recorded. Record the full base balance before the first departure or handover. Then start, complete, or cancel individual reservations from that page.

Cancelling an active reservation preserves physical custody. Record the return or trip end separately. For self-drive, staff can mark the car ready only after the turnaround window ends.
