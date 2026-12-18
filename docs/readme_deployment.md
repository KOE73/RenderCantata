# Deployment

From the repository root with .NET 11 SDK and an authorized NuGet source, run:

```powershell
dotnet build RenderCantata.slnx
dotnet publish src/RenderCantata.Web -c Release -o $env:STUDIO_APP
```

Choose an empty absolute STUDIO_APP directory outside the checkout. Start the executable from that directory. Keep operator settings, credentials, logs, databases and user content outside the app and source trees. Configure ComfyUI:BaseUrl for the engine. The default is loopback port 8188. Check the guide and diagnostics before starting a job.

## Single user

The default mode listens on loopback port 5296. Local:Port, Local:Root and Local:MediaRoot are optional. A separate local database is required. The local owner has administrator privileges. Do not forward this listener.

## Domain

Pass an absolute path to an external JSON file with `--StudioConfig`. Set Security:Mode to Domain. Set Domain:Name, Domain:AdministratorSid, PublicUrl, Storage:Root, Storage:MediaRoot and ComfyUI:BaseUrl. Configure Kestrel:Endpoints for HTTPS with Http1, a trusted certificate and a dedicated port. Register the HTTP SPN for the identity running the service. Do not store certificate secrets in the repository. Storage:BackendInput and Storage:BackendOutput are optional administrative paths. Gallery:Attempts maps model IDs to existing comparison attempts. Publishing other portfolio entries is an administrator action in history.

Keep SQLite local. To move the media root, drain the queue, stop only this app, back up the database, copy the media tree unchanged and verify files and read/write rights for the process identity. Set Storage:MediaRoot to the new absolute location, restart, and test both a previous result and a new upload. Retain the previous copy until verified.

## Standalone build without sign-in

```powershell
dotnet publish src/RenderCantata.Web -c Release -p:StudioSecurity=false -o ./artifacts/standalone
cd ./artifacts/standalone
.\RenderCantata.Web.exe
```

Use a fresh output directory. This loopback-only build excludes Windows Negotiate, XAF Security, user management and the Windows MCP bridge. It retains XPO and XAF data access components. All local processes can access generation, storage and MCP. Do not forward the port.

Storage defaults to `%LOCALAPPDATA%/RenderCantata.Web/Standalone`. Use `--Local:Root` for a dedicated empty directory. This build uses a single owner record. It rejects databases from the secured build, domain configuration and additional Kestrel endpoints. Omit StudioSecurity for the regular build with Local and Domain modes.
