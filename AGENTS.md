# RenderCantata contributor instructions

Read [engineering](agents/engineering.md), [requirements](docs/requirements.ru.md) and [UI rules](docs/ui-principles.md) before editing. Work only inside this application. Never include operator scripts, machine paths, credentials, domain names, private data, rendered media, database files or build output in source. Do not depend on a sibling checkout.

Keep both README editions aligned. Agent instructions and source identifiers use English. The UI and model documentation use Russian. Document each scenario before implementation. Keep owner attribution and third-party notices accurate. Do not publish or initialize a repository without an explicit request.

## Unicode and JSON

Use UTF-8 for every language throughout the application. Use StudioJson for JSON text, including nested model instructions, API data and persisted settings. Never turn a serialized JSON string into an unescaped string with replacements. Preserve literal backslashes. Keep HTML encoding at the rendering boundary.
