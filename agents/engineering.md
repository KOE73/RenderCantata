# Engineering

- Target .NET 11. Use DevExpress XPO with SQLite and nonvisual XAF Security. Do not use EF Core. One class or record per file, grouped by responsibility.
- The web host is in src/RenderCantata.Web. Keep the bundled TechnicalShell and RibbonKit project references relative to this tree. A checkout must build without adjacent repositories. Dependency feeds and credentials belong to the operator.
- Read docs/models/README.md, the model card, docs/models/parameters.md and docs/architecture.md. Update the model card before changing the catalog or workflow. Keep settings specific to a model and scenario. Distinguish node diagnostics from verified generation.
- Use an isolated database and loopback for tests. Never point local mode at a domain database. Test access control, gallery visibility, owner-only results, browser navigation and media playback. Check the published output contains the catalog, API templates, static assets and MCP bridge.
- All private configuration is external. Do not embed real prompts, credentials or uploaded assets in templates. Review third-party licensing separately.
- Build with StudioSecurity=true by default. StudioSecurity=false is a separate loopback-only binary with one local owner and no XAF Security or Negotiate. Never reuse the secured data directory. Verify both publish outputs independently.
