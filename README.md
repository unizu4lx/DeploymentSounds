# Deployment Sounds

Mechanical deployment sound effects for Kerbal Space Program 1.

Deployment Sounds adds audio to moving spacecraft hardware, using edited real-world machinery recordings. Each sound profile has separate start, loop and stop clips for opening and closing movements.

## Features

- 48 sound effects across eight categories: solar panels, antennas, cargo bays, landing gear and legs, radiators, docking port covers, mechanical hatches and other deployable mechanisms.
- Toolbar settings for master volume, per-category and opening/closing volume, sound previews, audible distance, concurrent sounds, IVA/exterior volume, vacuum and pressure effects, pitch/volume variation and spatial audio.
- English and Russian interface.
- Configuration-driven sound profiles and compatibility rules.
- Compatibility configurations included for Bluedog Design Bureau, Kerbalism, Near Future, ReStock+, Stockalike Station Parts Expansion Redux, Tantares and Universal Storage II. Individual part coverage may vary.

## Installation

Target game version: KSP 1.12.5. Other game versions are not certified.

1. Exit KSP. Remove any older `GameData/DeploymentSounds` folder.
2. Extract the release ZIP into the KSP root directory so that the DLL is at `GameData/DeploymentSounds/Plugins/DeploymentSounds.dll`.
3. Install ModuleManager for the included `@PART` compatibility patches (not bundled). The core plugin's operation without ModuleManager has not been verified.
4. Launch KSP, enter flight and use the Deployment Sounds toolbar button to configure playback.

Do not create a nested `GameData/GameData` directory. To uninstall, remove `GameData/DeploymentSounds` after exiting the game.

## Building from source

Requirements: .NET SDK (8 recommended), a local KSP 1.12.5 installation, and access to NuGet for the .NET Framework 4.7.2 reference assemblies. KSP and Unity game assemblies are not distributed with this repository.

From the repository root, in Windows PowerShell:

```powershell
$env:KSP_ROOT = 'C:\Games\Kerbal Space Program'
dotnet build Source/DeploymentSounds.csproj -c Release
```

Alternatively, pass `-p:KspManaged="C:\path\to\KSP_x64_Data\Managed"` to `dotnet build`. The project compiles with C# 7.3 and copies the result to `GameData/DeploymentSounds/Plugins/DeploymentSounds.dll` automatically.

The repository includes the supplied 1.0.0 binary. A fresh build has not been independently performed here; verify the supplied source and binary correspond before tagging a public release. The original audio asset generation script is not included; the processed audio and attribution are included.

## Reporting issues

Please include the KSP and mod versions, installed mods, part name, steps to reproduce, and the relevant `KSP.log` (remove any personal information before uploading).

## License and credits

Code, configuration, documentation and toolbar artwork: MIT. Edited audio: CC BY-SA 4.0. See `GameData/DeploymentSounds/LICENSE` and `GameData/DeploymentSounds/AUDIO-LICENSES.md` for the notices and original recording credits. The audio is adapted from terrestrial machinery recordings, not NASA recordings.
