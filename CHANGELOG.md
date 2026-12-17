# Endringslogg

Hver oppføring forklarer *hvorfor* ting er som de er.

## 0.1.0 – runde 1: hele veien med `get_revit_status`

- **Named pipe i stedet for HTTP.** Ingen åpen port og ingenting å sikre mot nettverket.
  `PipeOptions.CurrentUserOnly` gjør at bare innlogget bruker kan koble til.
- **Pipenavnet inneholder Revit-år og prosess-id**, så flere Revit-vinduer kan være åpne samtidig.
  Hvis flere vinduer er åpne og du ikke har valgt ett, bruker broen det Revit-vinduet som sist var
  øverst på skjermen. Det finner den ut fra rekkefølgen Windows lister vinduene i.
- **Én tilkobling per kall** fra broen. En omstart av Revit etterlater da aldri en død forbindelse.
- **«Hello» besvares på pipe-tråden**, uten å vente på Revit. Da kan broen liste øktene selv når
  Revit er opptatt med en lang jobb.
- **`ExternalEvent` + kø.** Pipe-tråden rører aldri Revit-API-et. `TaskCompletionSource` bruker
  `RunContinuationsAsynchronously`, så koden som venter på svaret ikke fortsetter på Revit sin tråd.
- **Lasteren laster fra versjonsmapper.** Revit låser addin-DLL-en mens programmet er åpent, så det
  forrige oppsettet feilet når vi bygde mens Revit var åpen. Nå får hvert bygg en ny mappe, og den
  nyeste lastes ved neste oppstart. Lasteren selv kopieres bare når innholdet er endret (hash-sjekk).
- **Lastekonteksten til lasteren gjenbrukes**, så addinen fungerer også om Revit 2026+ isolerer addins.
- **Broen bruker .NET 10.** Den kjører i egen prosess, og støtten for .NET 8 sluttet i november 2026.
  Addinen følger Revit: .NET 8 for 2025/2026 (lastes også når Autodesk flytter dem til .NET 10),
  .NET 10 for 2027.
- **Tidsavbrudd 10 minutter**, og tidsbruk sendes med i hvert svar. Prøvekjøringer har tatt over
  30 s. Med for kort tidsavbrudd kjørte Claude samme jobb på nytt. Ved tidsavbrudd ber broen Claude
  sjekke status i stedet for å prøve igjen.
- **MCP skrevet for hånd** (initialize, ping, tools/list, tools/call). Dette er en liten del av
  protokollen, og vi slipper en ekstra avhengighet.
- **JSON uten unødvendig escaping**, så æøå i modellnavn kommer fram som de står og koster færre tokens.
- **Referansepakker fra NuGet når Revit ikke er installert**, så alt kan bygges og testes på en
  byggeserver.
