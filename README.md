# More Bridges

More Bridges is a Derail Valley mod that lets you replace 128 mapped bridges with wooden trestles or steel deck girder bridges. Apply one style across the map or choose a mix of original, wood, and steel bridges.

## Installation

1. Open Unity Mod Manager and select Derail Valley.
2. Install the More Bridges ZIP through the Mods tab.
3. Disable any earlier Better Bridges test build before enabling this version. Version 0.5.0 uses the mod ID `More_Bridges` and saves settings separately.
4. Open More Bridges in Unity Mod Manager and choose a bridge type. In **Custom Bridges**, select a style for each bridge and click **Save Custom Bridges**.

## Main features

- Map-wide bridge styles and saved per-bridge choices.
- Wooden trestles and steel deck girders that follow the existing tracks, including curves.
- Side walkways on longer spans and room for lower tracks at mapped crossings.
- Yard-based names and aluminum identification plates on the third tie from one end.
- Wood footsteps on trestles and quieter metal footsteps on steel bridges.
- Automatic stock bridge and ballast masking, with an Original DV mode.

## Build from source

On Windows, install Unity Mod Manager into your Derail Valley installation. From PowerShell, run:

```powershell
.\build.ps1 -GameDir 'C:\Path\To\Derail Valley'
```

The build uses the installed game's managed assemblies and produces a UMM ZIP under `dist`.
