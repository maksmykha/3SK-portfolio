# Automatisierte Tests

Die mit `UserStory=SimilarityVisualization` markierten Tests unterstützen
folgende User Story:

> Als professioneller Musikproduzent möchte ich die berücksichtigten
> Ähnlichkeitskriterien nachvollziehbar visualisieren lassen, um verschiedene
> Sound-Alternativen präzise zu vergleichen.

Die Abgrenzung ist bewusst auf User Story 1.2 ausgerichtet: Feature-Gewichtung
und die separate Nachbarsuche sind nicht Teil dieser Testgruppe. Der UI-Test
prüft, dass berechnete Koordinaten als Sample-Punkte auf der Karte dargestellt
werden.

## Testarten und Technologien

Alle Tests sind mit **xUnit v3** geschrieben. `Microsoft.Testing.Platform`
führt die Tests aus; es ist der Test-Runner und kein weiteres Testframework.
`Avalonia.Headless` stellt die Laufzeitumgebung für UI-Komponententests bereit.
Es gibt in dieser Auswahl keine MSTest-Tests.

- **Unit-Tests:** Die sechs Klassen unter `analysis/audio_features/` testen
  jeweils die Berechnung eines Audio-Features. Drei ausgewählte Fälle in
  `PlotCalculationTests` testen die 2D-Projektion isoliert.
- **UI-Komponententest:** Ein ausgewählter Fall in `CenterArea2DPlotTests`
  prüft headless, dass Sample-Koordinaten als Punkte auf der Karte erscheinen.
- **Integrationstest:** Ein ausgewählter Fall in `DataControlTests` schickt
  simulierte Analyseergebnisse für zwei Samples durch `DataControl` bis zur
  Plotberechnung. Der Analyseworker wird dabei durch einen Test-Dummy ersetzt;
  es ist kein vollständiger End-to-End-Test der Oberfläche.

## Eingabewertgruppen und Testfälle

| Testklasse | Testart | Eingabewertgruppen und Testfälle |
|---|---|---|
| `ShortTimeFourierTransformTests` | Unit-Test | Leere und stille Signale, konstante Signale, Frequenzen innerhalb und außerhalb des hörbaren Bereichs, Mel-Bin-Grenzen, gerade/ungerade Sample-Anzahlen, ungleichmäßige Zeitsegmente sowie ungültige Eingaben und Auflösungen |
| `DiscreteWaveletTransformTests` | Unit-Test | Leere und Null-Signale, verschiedene Transformationsauflösungen, unvollständige Snippets, ungleichmäßige Snippet-Gruppen, mit Nullen aufgefüllte Gruppen sowie ungültige Metadaten und Dimensionen |
| `AmplitudeProfileDiscretizationTests` | Unit-Test | Leere und Null-Signale, positive und negative Samples, unterschiedliche Profilauflösungen, ungleichmäßige Sample-Gruppen sowie ungültige Dimensionen |
| `DominantPitchDetectionTests` | Unit-Test | Leere und stille Signale, verfügbare und fehlende Frequenz-Bins, Sortierung nach Magnitude, Gleichstände, gerade/ungerade Sample-Anzahlen sowie ungültige Abtastraten und Tonanzahlen |
| `NumericTransientAssessmentTests` | Unit-Test | Leere, einzelne, konstante, lineare, quadratische und zu kurze Profile sowie ungültige Approximationsgrade |
| `SampleDurationTests` | Unit-Test | Leere und unterschiedlich große Sample-Arrays bei verschiedenen Abtastraten sowie ungültige Abtastraten und Parametertypen |
| `PlotCalculationTests` (3 ausgewählte Fälle) | Unit-Test | Gültige Koordinaten für Samples, Abstandsverhalten bei zwei Samples und reproduzierbare 2D-Projektion |
| `CenterArea2DPlotTests` (1 ausgewählter Fall) | UI-Komponententest | Sample-Punkte werden über den berechneten Koordinatenbereich auf der 2D-Karte dargestellt |
| `DataControlTests` (1 ausgewählter Fall) | Integrationstest | Unterschiedliche Feature-Ergebnisse zweier Samples werden verarbeitet und beiden Samples werden endliche, unterscheidbare Plot-Koordinaten zugeordnet |

Die Tests prüfen erwartete Werte und – wo zutreffend – die Feature-Identität,
die Beibehaltung der Parameter, die Ergebnisdimensionen, die Zurückweisung
ungültiger Eingaben und den Weg unterschiedlicher Analyseergebnisse bis zu
den Sample-Koordinaten für den Plot.

## Voraussetzungen und lokale Ausführung

Das .NET 10 SDK muss installiert sein. Vom Repository-Hauptverzeichnis aus:

```powershell
cd configs
dotnet test --project .\3SK.Tests.csproj `
  --filter-trait UserStory=SimilarityVisualization `
  --results-directory ..\build\TestResults `
  --report-xunit-trx `
  --report-xunit-trx-filename similarity-visualization.trx
```

Das Testprojekt verwendet xUnit v3. Microsoft.Testing.Platform ist als
Test-Runner in `configs/global.json` festgelegt. Der Befehl stellt
Abhängigkeiten wieder her und baut das gemeinsame Testprojekt. Ausgeführt werden
ausschließlich Tests mit dem xUnit-Trait `UserStory=SimilarityVisualization`
aus. Andere Testmethoden, insbesondere für Feature-Gewichtung und
Nachbarsuche, werden nicht ausgeführt. Der Testreport wird unter
`build/TestResults/similarity-visualization.trx` abgelegt.

## GitHub Actions

Der Workflow unter `.github/workflows/tests.yml` führt dieselbe markierte
Testgruppe bei jedem Push und Pull Request aus. Der TRX-Report wird als
GitHub-Actions-Artefakt `similarity-visualization-test-report` für 14 Tage
bereitgestellt. Schlägt das Wiederherstellen der Abhängigkeiten, der Build
oder ein Test fehl, schlägt auch der Workflow fehl.
