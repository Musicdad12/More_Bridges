# More Bridges

More Bridges is a Derail Valley mod that lets you replace 128 mapped bridges. Choose one style across the map or save a custom mix of original bridges and replacements.

## Installation

1. Open Unity Mod Manager and select Derail Valley.
2. Install `More_Bridges_1.0.0.zip` through the Mods tab.
3. Disable any earlier Bridge Workshop or Better Bridges build before enabling More Bridges. The release uses the mod ID `More_Bridges`.
4. Open More Bridges in Unity Mod Manager and choose a bridge type. In **Custom Bridges**, pick a style for each bridge or use **Randomize Bridges**, then select **Save Custom Bridges** to apply the mix. **Load Custom Bridges** restores the last saved mix.

## Main features

- Original DV bridges and six replacement styles covering wooden trestle, steel deck girder, through truss, deck truss, wooden covered, and precast concrete.
- Optional one- or two-sided walkways on eligible bridges from 100 m long. Precast concrete retains ballast and has built-in walkways. Wooden covered bridges have an integrated floor and a walkable roof.
- Through trusses with polygonal upper chords and 8 m rail clearance. Deck trusses have optional lower walkways with stairs and landings.
- Yard-based bridge names with aluminum identification plates, plus wood footsteps on trestles and quieter metal footsteps on steel girder bridges.
- Stock bridge and ballast masking with an Original DV mode. The FM Bridge 03 turnout is supported by a graded terrain embankment.

## Build from source

On Windows, install Unity Mod Manager into your Derail Valley installation. From PowerShell, run:

```powershell
.\build.ps1 -GameDir 'C:\Path\To\Derail Valley'
```

The build uses the installed game's managed assemblies and produces a UMM ZIP under `dist`.
