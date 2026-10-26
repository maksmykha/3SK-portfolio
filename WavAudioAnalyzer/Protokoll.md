# Arbeitsprotokoll

- Ein eigenständiges Avalonia-Desktopprojekt für .NET 10 mit einfacher Dateiauswahl, Analyseansicht und Ähnlichkeitskarte erstellt.
- WAV-Dateien werden für die Analyse zu Mono mit fester Abtastrate umgewandelt; die Analysedaten werden auf die konfigurierbare Maximallänge gekürzt oder mit Stille aufgefüllt.
- Lautstärkeprofil, STFT, Haar-DWT und dominante Tonhöhen implementiert. Alle Ergebnisobjekte können Text und einen Vektor gleicher Dimension bei unveränderten Parametern liefern.
- Die STFT teilt ihre Frequenzbänder auf einer Mel-Skala ein, damit die Auflösung die Frequenzwahrnehmung des menschlichen Gehörs besser abbildet.
- Ähnlichkeitsabstände als euklidische Vektordistanz implementiert und für die zweidimensionale Karte mit klassischer multidimensionaler Skalierung angeordnet.
- Wiedergabe der ausgewählten WAV-Dateien, Zoom und Verschieben der Ähnlichkeitskarte ergänzt.
- Die Wiedergabe verwendet NAudio/WinMM und ist daher in diesem Prototyp auf Windows beschränkt; Analyse und Oberfläche basieren auf Avalonia.

## Ausführung

Im Verzeichnis `WavAudioAnalyzer` mit `dotnet run` starten. Die Standardparameter der vier Verfahren sind im UI festgelegt; die Analyseklassen nehmen eigene Parameterobjekte entgegen.
