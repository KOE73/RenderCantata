# RenderCantata

[Русская версия](README.ru.md) · [Model guide](docs/models/README.md) · [Deployment](docs/readme_deployment.md)

A self-hosted studio for people sharing a ComfyUI installation. Pick a workflow, describe a change, attach references and compare variations in one conversation. The interface is in Russian.

- **Create** images, transparent cutouts, music, sound effects and short videos. Each workflow declares its own controls.
- **Compare** attempts across models, reuse a seed, annotate a reference or compose a layout.
- **Share** selected results through the portfolio. Keep personal history and editorial conversations separate.
- **Operate** a shared queue with timing, access control, storage management and an MCP endpoint.

## Run on a trusted Windows workstation

Use the .NET 11 SDK and a NuGet source with the DevExpress packages listed in the [project](src/RenderCantata.Web/RenderCantata.Web.csproj). Start ComfyUI separately. Set up ffprobe on PATH for audio and video.

```powershell
dotnet run --project src/RenderCantata.Web --no-launch-profile
```

Open [the local studio](http://127.0.0.1:5296/). The default is single-user loopback with full administrator privileges. Do not expose this mode through a proxy. Local processes can use the same privileges. For a shared server follow the [domain deployment guide](docs/readme_deployment.md).

Use **Проверить модели** to identify missing nodes and weights. The repository includes workflow templates, no model weights. The [catalog](src/RenderCantata.Web/Catalog/models.json) describes the available modes. Review each model’s license before use.

[Build without sign-in](docs/readme_deployment.md#standalone-build-without-sign-in) · `dotnet publish src/RenderCantata.Web -c Release -p:StudioSecurity=false -o ./artifacts/standalone`. For one trusted workstation only.

## Author

[KOE73](https://github.com/KOE73) also builds [SPLA](https://github.com/KOE73/SPLA), a local AI assistant that can use this studio through MCP, and [SeMaps](https://github.com/KOE73/SeMaps), a tool for exploring software architecture.

[Architecture](docs/architecture.md) · [Storage](docs/storage.md) · [Third-party materials](docs/readme_dependencies.md)
