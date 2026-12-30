# SimpleSampleSeaKing #

> **University Project · DHBW** — Collaborative university group project. This is a personal portfolio copy of the [original team repository](https://github.com/Advanced-Software-Engineering-WiSe-2026/3SK) (access restricted). The team authorship and original project history are retained.

SimpleSampleSeaKing (3SK) ist eine plattformunabhängige Desktopanwendung zur Analyse, Visualisierung und Exploration von Audiosamples. Die Anwendung ermöglicht es Musikproduzenten, ihre Sample-Bibliotheken anhand akustischer und musikalischer Eigenschaften zu untersuchen und ähnliche Sounds zu entdecken.

## Unsere Vision ##

Für **Musikproduzenten**, die eine übersichtliche Zusammenfassung über ihre **Sample-Bibliothek** benötigen, liefert die **plattformunabhängige Desktopsoftware** SimpleSampleSeaKing einen eleganten Ansatz, die wichtigsten Eigenschaften ihrer **Sounds** zu erfassen und zu **visualisieren**. Anders als klassische Soundmanagement-Tools erhält der/die Produzent'in eine **inhaltliche Perpektive** auf die Samples und deren **Vergleichbarkeit**.

## Funktionen ##

Zu den zentralen vorgesehenen Funktionen der Anwendung gehören:

-  Import einzelner Audiodateien und vollständiger Sample-Ordner
-  Automatisierte Analyse akustischer und musikalischer Eigenschaften
-  Berechnung von Ähnlichkeiten zwischen Audiosamples
-  Zweidimensionale Visualisierung der Sample-Bibliothek
-  Individuelle Gewichtung der analysierten Eigenschaften
-  Interaktive Exploration und Wiedergabe einzelner Samples
-  Persistente Speicherung von Analyseergebnissen

## Visualisierung ##

Die analysierten Audiosamples werden in einer zweidimensionalen Darstellung visualisiert. Dabei entspricht jeder Punkt einem Audiosample.

Mithilfe einer Dimensionsreduktion sollen ähnliche Samples möglichst nah beieinander dargestellt werden. Durch die individuelle Gewichtung der analysierten Eigenschaften können Nutzer die Visualisierung an ihre persönlichen Bedürfnisse anpassen.



## Technologien ##

| Technologie       | Einsatzbereich                          |
| ----------------- | --------------------------------------- |
| C#                | Programmiersprache                      |
| .NET              | Entwicklungsplattform                   |
| Avalonia UI       | Plattformunabhängige Benutzeroberfläche |
| ScottPlot         | Visualisierung der Audiosamples         |
| UMAP              | Dimensionsreduktion                     |
| xUnit v3          | Automatisierte Tests                    |
| Avalonia Headless | Tests der Benutzeroberfläche            |



## Projektstruktur

- `src/` – Quellcode der Anwendung
- `src/ui/frontend/` – Avalonia-Ansichten und Controls; sie stellen die UI dar und melden Benutzereingaben als Events.
- `src/ui/backend/` – UI-Zustand und Reaktionen auf diese Events, einschließlich der Kommunikation mit dem DataControl.
- `test/` – Automatisierte Tests

Die Teststruktur orientiert sich an der Ordnerstruktur des Quellcodes.
  



## Dokumentation ##

Die Dokumentation und zusätzliche Dateien befinden sich im [Doku Repository](https://github.com/Advanced-Software-Engineering-WiSe-2026/3SK-docu/) dieses Projekts.

---

## Prototypen ##

Im Rahmen der Machbarkeitsanalyse wurden zwei Prototypen entwickelt, um zentrale technische Aspekte der geplanten Anwendung zu untersuchen und deren Umsetzbarkeit zu überprüfen.

## 1. Analyse von Audiosamples

**Branch:** `prototype_analyzing`

Der erste Prototyp dient dazu, zu untersuchen, wie sich relevante Eigenschaften eines Audiosamples auslesen und analysieren lassen.
Ziel ist es, die technischen Möglichkeiten zur Extraktion und Verarbeitung von Audioinformationen zu überprüfen und festzustellen, inwieweit diese für die geplante Anwendung genutzt werden können.

## 2. Zweidimensionale Visualisierung von Musikdateien

**Branch:** `prototype_visualisation_in_2_dimensions`

Der zweite Prototyp untersucht, wie Musikdateien zweidimensional visualisiert werden können.
Im Mittelpunkt steht die Frage, wie sich die aus Musikdateien gewonnenen Informationen übersichtlich und verständlich darstellen lassen, sodass eine intuitive Interpretation der Daten ermöglicht wird.

## Tests

Die Tests liegen unter `test/` in derselben Ordnerstruktur wie der zugehörige Code unter `src/`. Sie verwenden xUnit v3 und Avalonia Headless.
