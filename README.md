# SimpleSampleSeaKing #

## DWT map prototype

At startup, the app scans `./samples` for `.wav` files. Use **Reload samples** after adding or replacing audio files. The reader supports integer PCM at 8, 16, 24, and 32 bits and IEEE float at 32 or 64 bits; multichannel audio is averaged to mono.

Each signal is zero-padded to the next power of two and transformed with an orthonormal Haar DWT. The complete coefficient vectors are compared with Euclidean distance, treating missing trailing coefficients as zero. Classical multidimensional scaling places the resulting distance matrix in two dimensions. The map preserves distances exactly only when the data has at most two dimensions; otherwise, it is a best-fit 2D projection, so displayed separation is approximate.

The **Normalize coefficients** checkbox optionally scales each nonzero coefficient vector to unit L2 norm before pairwise distances are calculated. This reduces the effect of overall signal amplitude; a zero vector remains zero. Changing the checkbox recalculates the map from cached DWT coefficients.

The samples folder can be placed in the app's working directory or alongside the project/output directory.

Click a plotted point to play its WAV file (click it again to stop). Audio output currently uses Windows WASAPI. Scroll over the plot to zoom toward the pointer, and right-click-drag to pan.

Shift-click a plotted point to open its raw DWT coefficients in a scrollable viewer. This shows the transform output before optional coefficient normalization.

## Unsere Vision ##

Für **Musikproduzent'innen**, die eine übersichtliche Zusammenfassung über ihre **Sample-Bibliothek** benötigen, liefert die **plattformunabhängige Desktopsoftware** SimpleSampleSeaKing einen eleganten Ansatz, die wichtigsten Eigenschaften ihrer **Sounds** zu erfassen und zu **visualisieren**. Anders als klassische Soundmanagement-Tools erhält der/die Produzent'in eine **inhaltliche Perpektive** auf die Samples und deren **Vergleichbarkeit**.

## Dokumentation ##

Die Dokumentation und zusätzliche Dateien befinden sich im [Doku Repository](https://github.com/Advanced-Software-Engineering-WiSe-2026/3SK-docu/) dieses Projekts.
