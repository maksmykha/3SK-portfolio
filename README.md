# Prototyp zur 2D-Visualisierung von Audio-Features

## Projektbeschreibung

Dieser Prototyp wurde im Rahmen der Machbarkeitsanalyse von 3SK entwickelt und dient der Untersuchung verschiedener Verfahren zur zweidimensionalen Visualisierung von Audio-Features.

Als Grundlage werden zwei Demo-Datensätze mit **600 Audio-Samples und jeweils 26 bzw. 31 akustischen Merkmalen** verwendet, welche auf Wunsch des Nutzers ausgewählt werden können.

Ziel ist es, die hochdimensionalen Audio-Features in einem zweidimensionalen Raum darzustellen, um Ähnlichkeiten und Unterschiede zwischen den Samples für den Nutzer zu visualisieren.

## Analyse und Auswahl der Visualisierungsverfahren

Im Rahmen der Analyse wurden verschiedene Dimensionsreduktionsverfahren betrachtet, darunter **PCA, t-SNE, UMAP und PaCMAP**.

Dabei wurden insbesondere die Erhaltung lokaler Nachbarschaften, die Darstellung größerer Datenstrukturen sowie die Eignung für eine interaktive Visualisierung berücksichtigt.

**PCA (Principal Component Analysis)**

PCA ist ein lineares Dimensionsreduktionsverfahren, das die Richtungen mit der größten Varianz der Daten bestimmt. Da die Beziehungen zwischen den Audio-Features auch nichtlinear sein können, wurde PCA für die angestrebte Visualisierung als weniger geeignet eingeschätzt.

**t-SNE (t-distributed Stochastic Neighbor Embedding)**

t-SNE eignet sich besonders zur Visualisierung lokaler Nachbarschaften. Allerdings sind größere Abstände zwischen Punktgruppen in der zweidimensionalen Darstellung nur eingeschränkt interpretierbar. Da im Prototyp auch übergreifende Beziehungen zwischen Audio-Samples von Interesse sind, wurde t-SNE nicht als Hauptverfahren ausgewählt.

**UMAP (Uniform Manifold Approximation and Projection)**

UMAP erstellt einen gewichteten Nachbarschaftsgraphen und versucht, dessen Struktur in einer niedrigeren Dimension zu erhalten. Dadurch eignet sich das Verfahren zur Untersuchung lokaler Ähnlichkeiten zwischen Audio-Samples.

**PaCMAP (Pairwise Controlled Manifold Approximation and Projection)**

PaCMAP berücksichtigt nahe, mittlere und weiter entfernte Punktpaare. Dadurch sollen sowohl lokale Nachbarschaften als auch größere Strukturen in der zweidimensionalen Darstellung berücksichtigt werden.

Auf Grundlage dieser methodischen Überlegungen wurden **UMAP und PaCMAP für die Implementierung des Prototyps ausgewählt**.

Die Einschätzung von PCA und t-SNE als weniger geeignet bezieht sich auf die Zielsetzung dieses Prototyps. Sie stellt keinen allgemeinen Nachweis einer geringeren Qualität dieser Verfahren dar.

## Verwendete Daten

**Dateien:** `Data/audio_features.csv` und `Data/sprectrum_bins.csv`

Der Datensatz enthält 600 Audio-Samples mit jeweils 26 und 31 numerischen Audio-Features, darunter z.B. MFCCs, RMS, Spectral Centroid und weitere akustische Merkmale.

Die Feature-Werte werden vor der Dimensionsreduktion standardisiert

## Implementierte Verfahren

- **UMAP:** Dimensionsreduktion von 26D auf 2D mit Schwerpunkt auf lokalen Nachbarschaftsbeziehungen.
- **PaCMAP:** Dimensionsreduktion von 26D auf 2D unter Berücksichtigung unterschiedlicher Punktbeziehungen.

## Funktionalitäten

- Interaktive zweidimensionale Darstellung der Audio-Samples
- Zoomen und Verschieben der Visualisierungen
- Anzeige der Sample-IDs
- Auswahl und Hervorhebung ähnlicher Audio-Samples
- Vergleich der UMAP- und PaCMAP-Darstellungen
- Untersuchung der Nachbarschafts- und Distanztreue

Es werden **keine Clustering-Algorithmen** eingesetzt.

## Ziel und Ausblick

Der Prototyp dient als Grundlage zur Untersuchung, wie sich hochdimensionale akustische Merkmale in einem zweidimensionalen Raum visualisieren lassen.

Durch den Vergleich von UMAP und PaCMAP sollen Erkenntnisse über die Darstellung von Ähnlichkeitsbeziehungen zwischen Audio-Samples gewonnen werden.

Die Ergebnisse können zur Weiterentwicklung einer interaktiven Audio-Visualisierung im Rahmen des Gesamtprojekts genutzt werden.
