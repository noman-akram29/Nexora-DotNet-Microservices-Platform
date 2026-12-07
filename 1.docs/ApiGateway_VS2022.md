# Guide: Recreating the API Gateway with Visual Studio 2022

This guide is for cases where you need to delete the old directory or want to recreate the `.NET 8` API Gateway completely from scratch directly in **Visual Studio 2022**. This project structure will remain unchanged from the existing standard (with the `Config/` directory already configured and using `ocelot.json`).

---

## Step 1: Create the Project in Visual Studio

1. Open **Visual Studio 2022**.
2. Click **Create a new project**.
3. In the search box, enter `ASP.NET Core Empty` and select this template (the *Empty* template is optimal because it does not generate extra controller files, keeping the project as lightweight as `dotnet new web`). Click **Next**.
4. Configure the project details:
   - **Project Name**: `ApiGateway`
   - **Location**: Point to `t:\TryHard_IT_Project\Intern\MicroserviceShop\`.
     > 💡 *Note: If the old ApiGateway directory still exists, rename it to `ApiGateway_Old` so Visual Studio does not report a folder conflict that has not been deleted.*
5. Select the **.NET 8.0 (Long Term Support)** framework (or the version corresponding to the old configuration file).
6. Clear the **Configure for HTTPS** and **Do not use top-level statements** checkboxes. This configuration keeps `Program.cs` extremely clean and simple.
7. Click **Create**.

---

## Step 2: Install the Core Libraries (NuGet Packages)

1. Right-click **Dependencies** (inside the `ApiGateway` project in the *Solution Explorer* pane).
2. Select **Manage NuGet Packages...**
3. Switch to the **Browse** tab and install the following two main packages in order:
   - `Ocelot` (the latest version that supports .NET 8, for example `23.4.2`) - **Routing configuration framework**.
   - `Microsoft.AspNetCore.Authentication.JwtBearer` - **Authentication at the Gateway**.
4. Click **Install**, then click **I Accept** in the license terms window to begin downloading the libraries.

---

## Step 3: Restore the Ocelot.json Routing Configuration

1. Create the configuration file for Ocelot:
   - After the libraries finish downloading, right-click an empty area in `ApiGateway` in Solution Explorer > Select **Add** > **New Item...**
   - Click the **Web** format branch (or search for `json`) and select **JSON File**. The required name is `ocelot.json`.
   - Copy the configuration content (*routes list and up/downstream paths*) from the old `ocelot.json` file and paste it here.
2. 🚨 **[EXTREMELY IMPORTANT - THIS ERROR IS OFTEN MISSED]**:
   - Right-click the newly created `ocelot.json` file > Select **Properties** at the bottom of the dropdown.
   - In the properties pane, find **Copy to Output Directory**. Change it from `Do not copy` to **`Copy if newer`** (or `Copy always`).
   - *This instructs the compiler to copy the file to the output directory when the app runs; otherwise, Ocelot cannot read the Routes.*

---

## Step 4: Transfer the Helper Configuration Data

This API Gateway has a relatively clean structure because `Jwt`, `Cors`, and `Error Middleware` are separated into a **Config** directory. Repeat the manual steps:

1. Add a folder: Right-click the `ApiGateway` project > **Add** > **New Folder**, and rename the new folder to `Config`.
2. Copy the previous code files (from Windows Explorer): `CorsConfiguration.cs`, `JwtConfiguration.cs`, and `OcelotErrorResponseMiddleware.cs` into this `Config` folder.
3. Replace the contents of the new project's `appsettings.json` with the old file contents, including the Token, Base Logging:
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Jwt": { ... Issuer/Audience and SecretKey information ...}
}
```

---

## Step 5: Update the `Program.cs` Pipeline File

Open the main gateway entry file, `Program.cs`, delete the default code (`app.MapGet("/", () => "Hello World")`), and enter the source-code skeleton for the current template:

```csharp
using ApiGateway.Config;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

// 1. Load the Ocelot JSON configuration file (loaded on the Host)
builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);

// 2. Add JWT token verification through your helper file - Config/JwtConfiguration.cs
builder.Services.AddAppJwt(builder.Configuration);

// 3. Add the CORS policy through your helper file - Config/CorsConfiguration.cs
builder.Services.AddAppCors();

// 4. Enable API mode for Controllers and HttpClientFactory
builder.Services.AddControllers();
builder.Services.AddHttpClient();

// 5. Add the core Ocelot service to this project module
builder.Services.AddOcelot();

var app = builder.Build();

/* ================ PROCESSING PIPELINE MODULE ================ */

// The UseCors -> UseAuth order is VERY IMPORTANT
app.UseCors(CorsConfiguration.PolicyName);
app.UseAuthentication();
app.UseAuthorization();

// Middleware that converts an empty Ocelot response into the project's formatted JSON
app.UseMiddleware<OcelotErrorResponseMiddleware>();

// Route to custom Controller structures (for example: Profile statistics or a local Test Route for this Gateway)
app.MapControllers();

// The final endpoint accepted by the Pipeline sends requests to the Ocelot Route proxy service
await app.UseOcelot();

// Start the server listening ports
app.Run();
```

---

## Step 6: Testing (Test & Run)

1. Right-click `ApiGateway` and select **Set as Startup Project**.
2. At the top toolbar, there is a green ▶ Web Run icon. Open the dropdown and select `http`, changing the environment from `IIS Express` to **`ApiGateway (http)`** so the black Kestrel Console Panel opens separately for easier log monitoring.
3. Press **F5** to build and run the code. If Ocelot displays _"Ocelot is running"_, congratulations—your API Gateway has been recreated successfully in Visual Studio!
