# Fjæremtools

En Revit-addin som lar Claude (Claude Desktop og Claude Code) lese og endre den åpne Revit-modellen.
Claude og Revit snakker sammen over en lokal *named pipe*. Det er ingen nettverksserver, ingen åpen port og ingen sky.

> Alt her er et utkast som skal gjennomgås før det tas i bruk.

## Arkitektur

```
Claude Desktop / Claude Code
      │  stdio (JSON-RPC, MCP)
Fjaeremtools.Bridge.exe  (konsoll-app, .NET 10, startes av Claude)
      │  named pipe "Fjaeremtools.Revit.<år>.<prosess-id>", bare for innlogget bruker
Fjaeremtools.Loader.dll  (i Revit sin Addins-mappe)
      │  laster nyeste versjonsmappe
Fjaeremtools.Addin.dll   pipe-lytter → ExternalEvent → Revit-API
```

| Prosjekt | Hva | Rammeverk |
|---|---|---|
| `Fjaeremtools.Protocol` | Verktøydefinisjoner, JSON-skjema, meldinger, pipe-lytter og pipe-klient. Ingen Revit-referanse. | net8.0 |
| `Fjaeremtools.Bridge` | MCP over stdio → pipe. Velger hvilket Revit-vindu kallene går til. | net10.0 |
| `Fjaeremtools.Loader` | Liten laster i Addins-mappen. Endres nesten aldri. | som Revit |
| `Fjaeremtools.Addin` | Pipe-lytter, `ExternalEvent` og verktøyene. | som Revit |
| `Fjaeremtools.Tests` | xUnit-tester for alt som går uten Revit, også ekte pipe-kall. | net10.0 |

Viktige regler i koden:

- **Bare Revit sin tråd rører API-et.** Pipen tar imot forespørselen og legger den i en kø.
  `RevitDispatcher` kjører den i `IExternalEventHandler.Execute`.
- **Ett pipenavn per Revit-prosess**, så flere Revit-vinduer kan være åpne. Broen bruker vinduet du
  valgte med `select_revit_session`. Hvis du ikke har valgt, bruker den det eneste vinduet, eller det
  Revit-vinduet som sist var øverst på skjermen.
- **`readOnlyHint`** er satt på verktøy som bare leser. Da kan du i Claude velge «Tillat alltid» for dem,
  mens verktøy som endrer modellen fortsatt spør første gang.
- **Tidsbruk sendes med** i hvert svar (`queue_ms`, `revit_ms`, `total_ms`).
- **Tidsavbrudd** i broen er 10 minutter (`FJAEREMTOOLS_TIMEOUT_S` overstyrer).
- Alle lengder i svar er i **mm**.

## Bygge (Windows)

Krever [.NET 10 SDK](https://dotnet.microsoft.com/download) (den bygger også .NET 8-prosjektene).
Visual Studio 2026 kan åpne `Fjaeremtools.sln`. Kommandolinjen holder også.

```powershell
dotnet build -c Release
dotnet test tests/Fjaeremtools.Tests
```

Bygget gjør dette på Windows:

1. Lasteren og `Fjaeremtools.addin` kopieres til `%APPDATA%\Autodesk\Revit\Addins\2025\`, men bare hvis
   innholdet er endret. Er fila låst fordi Revit er åpen, blir det en advarsel og ikke en feil.
2. Addinen kopieres til en **ny** mappe `%LOCALAPPDATA%\Fjaeremtools\Revit2025\versions\<tidsstempel>_<versjon>`.
   Derfor går det an å bygge mens Revit er åpen. Den nye versjonen tas i bruk neste gang Revit starter.
   Lasteren rydder bort gamle mapper og beholder de tre nyeste.
3. For å gå tilbake til en eldre versjon: skriv mappenavnet i `versions\pinned.txt`.

`-p:DeployToRevit=false` hopper over kopieringen.

Uten Revit installert (byggeserver, Linux) brukes referansepakkene `Nice3point.Revit.Api.*` fra NuGet.
De brukes bare til kompilering og kopieres aldri ut.

## Koble til Claude (for hånd, runde 1)

1. Lukk Claude Desktop. Kjør `scripts\publish-bridge.ps1`. Den legger broen i
   `%LOCALAPPDATA%\Fjaeremtools\bridge\Fjaeremtools.Bridge.exe`.
2. Start Revit 2025 og åpne en modell. Test broen uten Claude:
   ```powershell
   & "$env:LOCALAPPDATA\Fjaeremtools\bridge\Fjaeremtools.Bridge.exe" --status
   ```
   Du skal se Revit-versjonen og det aktive dokumentet.
3. **Claude Desktop:** åpne `claude_desktop_config.json` og legg inn `revit` under `mcpServers`
   (se [docs/claude_desktop_config.eksempel.json](docs/claude_desktop_config.eksempel.json)).
   Andre servere i fila skal stå urørt. Fila ligger i én av disse:
   - `%APPDATA%\Claude\claude_desktop_config.json`
   - `%LOCALAPPDATA%\Packages\Claude_*\LocalCache\Roaming\Claude\claude_desktop_config.json` (Microsoft Store-utgaven)

   Start Claude Desktop på nytt, og spør: «Hva er status i Revit?»
4. **Claude Code:**
   ```powershell
   claude mcp add revit -- "$env:LOCALAPPDATA\Fjaeremtools\bridge\Fjaeremtools.Bridge.exe"
   ```

## Feilsøking

- Addinens logg: `%LOCALAPPDATA%\Fjaeremtools\logs\addin-2025-<dato>.log`
- Broens logg: `%LOCALAPPDATA%\Fjaeremtools\logs\bridge-<dato>.log`
- Claude Desktop sin logg for serveren: `%APPDATA%\Claude\logs\mcp-server-revit.log`
- `--status` viser `sessions: []`: addinen er ikke lastet. Sjekk addinens logg og at
  `Fjaeremtools.addin` ligger i Addins-mappen for riktig Revit-år.

## Ny Revit-versjon

1. Sjekk hvilket .NET versjonen krever (Autodesk «What's New» for API-et), og oppdater `build/Revit.props`.
2. Bygg med `-p:RevitVersion=2026` (eller endre standarden i `Directory.Build.props`).
3. API-kall som er ulike mellom versjoner, ligger i `src/Fjaeremtools.Addin/RevitCompat.cs`.

## Verktøy

| Verktøy | Leser bare | Status |
|---|---|---|
| `get_revit_status` | ja | runde 1 |
| `select_revit_session` | ja (endrer bare broen) | runde 1 |

Navnene følger [mcp-server-for-revit-python](https://github.com/mcp-servers-for-revit/mcp-server-for-revit-python).
Se [NOTICE.md](NOTICE.md).
