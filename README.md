# VCacheTrayLite

Tray-Tool zum Umschalten des bevorzugten CCD bei AMD-Ryzen-CPUs mit 3D V-Cache auf zwei CCDs
(z. B. 7950X3D, 7900X3D, 9950X3D, 9900X3D): **Cache-CCD** (X3D) oder **Frequenz-CCD**, global und pro Programm.

**Kommt ohne WinRing0 aus.** Es wird kein Kernel-Treiber geladen.

> *English summary below.*

## Warum?

Das Original [cocafe/vcache-tray](https://github.com/cocafe/vcache-tray) bringt den Treiber `WinRing0x64.sys` mit
und lädt ihn bei jedem Start. Dieser Treiber hat eine bekannte Sicherheitslücke (CVE-2020-14979). Er steht auf
Microsofts Sperrliste für verwundbare Treiber und wird von Microsoft Defender blockiert. Auf aktuellen
Windows-11-Systemen startet vcache-tray deshalb nur noch mit der Meldung **„Failed to initialize WinRing0“**.

Die eigentliche CCD-Steuerung braucht diesen Treiber aber gar nicht. Sie läuft über die Registry-Schnittstelle
des AMD-Treibers „3D V-Cache Performance Optimizer“. VCacheTrayLite nutzt nur diese Schnittstelle.

## Funktionen

- Tray-Symbol: blaues **C** = Cache-CCD, rotes **F** = Frequenz-CCD. **Doppelklick** schaltet um.
- Standard-Bevorzugung setzen (`DefaultType`)
- Profile pro Programm bearbeiten (`Preferences\App\<Name>`: `EndsWith`, `Type`), auch per EXE-Auswahl
- Vorhandene Profile in der Registry bleiben erhalten. Es wird nur geändert, was du im Editor änderst.
- AMD-Dienst `amd3dvcacheSvc` neu starten (wahlweise automatisch nach jeder Änderung), Dienststatus im Menü
- Autostart bei der Anmeldung über die Aufgabenplanung mit höchsten Rechten, ohne UAC-Abfrage
- Installer mit Startmenü-Eintrag und Deinstallation über *Einstellungen → Apps*

**Nicht enthalten:** die „Tweaks“ des Originals (C-States, C1E, CPB, Perf Bias). Sie schreiben CPU-MSRs und
brauchen dafür einen Ring-0-Treiber. Genau den will dieses Projekt vermeiden.

## Voraussetzungen

- Windows 10/11 x64, .NET Framework 4.x (ist in Windows enthalten)
- Aktueller AMD-Chipsatztreiber mit „AMD 3D V-Cache Performance Optimizer“
- BIOS: `CPPC Dynamic Preferred Cores` auf `Auto` oder `Driver`
- Adminrechte, weil das Tool in `HKLM` schreibt und den Dienst neu startet

## Installation

`VCacheTrayLite-Setup.exe` aus den [Releases](../../releases) herunterladen und ausführen. Installiert wird nach
`C:\Program Files\VCacheTrayLite`. Deinstallieren geht über *Einstellungen → Apps → VCacheTrayLite*.
Deine AMD-Profile bleiben dabei erhalten.

## Selbst bauen

```powershell
.\build.ps1
```

Das Skript nutzt den in Windows enthaltenen `csc.exe` (.NET Framework 4). Visual Studio ist nicht nötig. Die
Ergebnisse landen in `dist\`. `tools\make-icon.ps1` erzeugt `src\app.ico` neu.

## Wie es funktioniert

| Registry (`HKLM\SYSTEM\CurrentControlSet\Services\amd3dvcache\Preferences`) | Bedeutung |
|---|---|
| `DefaultType` (DWORD) | 0 = Frequenz, 1 = Cache |
| `App\<Name>\EndsWith` (String) | Prozessname, z. B. `game.exe` |
| `App\<Name>\Type` (DWORD) | 0 = Frequenz, 1 = Cache |

Der AMD-Dienst liest diese Werte regelmäßig. Nach einem Neustart von `amd3dvcacheSvc` gelten sie sofort.

## Danksagung

Dieses Projekt ist eine **unabhängige Neuentwicklung**, inspiriert von
[**vcache-tray** von cocafe](https://github.com/cocafe/vcache-tray). Vielen Dank an cocafe dafür,
die Registry-Schnittstelle des AMD-3D-V-Cache-Treibers gefunden und dokumentiert zu haben. Ohne diese Vorarbeit
gäbe es dieses Tool nicht.

Aus dem Original wurde weder Code noch Grafik übernommen. VCacheTrayLite ist komplett neu in C# geschrieben,
das Original ist in C. Die Icons werden zur Laufzeit gezeichnet. Falls du der Autor des Originals bist und dir
etwas an dieser Würdigung nicht passt, eröffne bitte gern ein Issue.

Kein offizielles AMD-Produkt. Nutzung auf eigene Gefahr.

---

## English summary

VCacheTrayLite is a tray utility that switches the preferred CCD (cache vs. frequency) on dual-CCD AMD X3D CPUs,
globally and per application. It is an independent C# rewrite inspired by
[cocafe/vcache-tray](https://github.com/cocafe/vcache-tray). It needs **no WinRing0 driver**. The original
fails with "Failed to initialize WinRing0" on current Windows because Microsoft blocks that vulnerable driver.
It uses only the AMD 3D V-Cache driver's registry interface (`DefaultType`, `App\<name>\EndsWith/Type`) and can
restart `amd3dvcacheSvc`. The original's MSR tweaks are intentionally not included. Thanks to cocafe for
discovering the registry interface. No code or assets were copied.

License: MIT
