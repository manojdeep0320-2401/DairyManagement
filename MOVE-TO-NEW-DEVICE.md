# Move DairyFlow to another Windows device

This repository includes the source code, EF Core migrations, and a SQL Server backup of the `DairyManagement` LocalDB database. Keep the GitHub repository **private** because the database contains account records and application data.

## On the new device

1. Install the .NET 10 SDK and SQL Server Express LocalDB. Install `sqlcmd` if it is not included with your SQL Server tools.
2. Clone the private GitHub repository:

   ```powershell
   git clone https://github.com/manojdeep0320-2401/DairyManagement.git
   cd DairyManagement
   ```
3. From the repository folder, restore the database:

   ```powershell
   .\scripts\Restore-DairyManagement.ps1
   ```

   The script stops if a database named `DairyManagement` already exists; it does not overwrite an existing database.
   The restored `.mdf` and `.ldf` files are placed in the repository's `Database` folder.

4. Restore packages and start the web app:

   ```powershell
   dotnet restore .\DairyManagement.slnx
   dotnet run --project .\src\DairyManagement.Web
   ```

5. Sign in with an existing application account. The database backup preserves password hashes, but it does not reveal or reset account passwords.

## Secrets

ASP.NET Core User Secrets are kept outside the repository and are not copied to the new device. If the app needs a local-only setting, configure it there with `dotnet user-secrets set --project <project-path> "Section:Key" "value"`. Never commit passwords, API keys, or `.env` files.

## Updating the backup before moving again

Create a fresh SQL Server backup before pushing later changes to GitHub. Do not add raw `.mdf` or `.ldf` files; use a consistent `.bak` created by SQL Server. Keep the repository private whenever it includes a database backup.
