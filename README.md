# DWCC ParkSys

A prototype ASP.NET Core MVC parking-management application for Divine Word College of Calapan.

## Run locally

Requires the .NET 10 SDK.

```sh
dotnet run
```

Open the local URL printed by the command. On first start, the app creates 24 parking slots and two demo accounts:

| Role | Username | Password |
| --- | --- | --- |
| Administrator | `admin@dwcc.edu.ph` | `Admin123!` |
| Security | `security@dwcc.edu.ph` | `Security123!` |

Passwords are stored as hashes. The demo credentials are for local testing only; replace them before any shared or production deployment.

The first run also creates dummy vehicle records, five currently occupied parking slots, and completed sample visits. All names and plate numbers are sample data intended for interface and workflow testing.

## Included workflows

- Role-protected sign-in and sign-out.
- Dashboard with capacity, availability, occupancy, registered vehicles, and recent movement.
- Vehicle registration, search, and update, with duplicate plate validation.
- Parking slot overview and administrator slot management.
- Vehicle check-in and check-out with concurrent-state validation and automatic slot updates.
- Administrator daily/monthly reports and CSV download.
- Administrator creation of Admin and Security accounts.
- A privacy notice and local-only prototype warning.

## Prototype data and privacy

The app stores records in `App_Data/parksys-data.json` and creates the folder/file on first run. This is a simple single-instance development store, not a production database. Use dummy data only. Before real campus use, replace it with an institution-approved database and hosting setup; complete privacy, retention, access, backup, monitoring, and security reviews with the school and its Data Protection Officer. The prototype is not a determination of compliance with Republic Act No. 10173.

The app collects only a plate number, vehicle type, owner name, campus category, parking timestamps/slot, and operator account information needed for the prototype workflows.
