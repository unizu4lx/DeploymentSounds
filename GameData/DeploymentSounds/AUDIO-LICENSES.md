# Audio credits and licenses

All 48 edited WAV clips in Deployment Sounds are distributed under **Creative Commons Attribution-ShareAlike 4.0 International** as sound adaptations. Preserve these source credits and mark any further changes if you redistribute them. The toolbar artwork, code, documentation and CFG files use the accompanying MIT license. [CC BY-SA 4.0 license text](https://creativecommons.org/licenses/by-sa/4.0/legalcode.en)

The effects are edits of field recordings of terrestrial tools and machinery. The production process uses selection, mono conversion, filtering, retiming, layering, fades, peak control and loop crossfades. The effects represent deployment hardware in the game and contain no NASA audio. The recordings were obtained from Wikimedia Commons. No author or institution listed below endorses the mod.

| Source and editing input | Artist / collection | Source license | Principal use |
| --- | --- | --- | --- |
| [Akkuschrauber – Cordless Screwdriver](https://commons.wikimedia.org/wiki/File:Akkuschrauber_%E2%80%93_Cordless_Screwdriver.ogg) · `motor.ogg` | Maximilian Schönherr | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) | Solar panels, antennas, general mechanisms |
| [Tools Ratchet](https://commons.wikimedia.org/wiki/File:Tools_Ratchet.ogg) · `ratchet.ogg` | CapsLok, via Freesound | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | Secondary gear layer |
| [Mechanical tack](https://commons.wikimedia.org/wiki/File:Mechanical_tack.ogg) · `tack.ogg` | stephan, via PDSounds | Public domain, per the source page | Switches and light latches |
| [WWS Coalcrane](https://commons.wikimedia.org/wiki/File:WWS_Coalcrane.ogg) · `crane.ogg` | Work With Sounds / Konrad Gutkowski | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | Cargo bays and landing gear motors |
| [WWS 102Ntramdoors](https://commons.wikimedia.org/wiki/File:WWS_102Ntramdoors.ogg) · `doors.ogg` | Work With Sounds / Museum of Municipal Engineering | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | Mechanical hatches and docking port covers |
| [WWS Rivetingmachine](https://commons.wikimedia.org/wiki/File:WWS_Rivetingmachine.ogg) · `rivet.ogg` | Work With Sounds / Konrad Gutkowski | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | Heavy mechanical stops |
| [WWS Metallatheusedtoproduceflywheels](https://commons.wikimedia.org/wiki/File:WWS_Metallatheusedtoproduceflywheels.ogg) ([alternate source](https://www.soundsofchanges.eu/sound/metal-lathe-used-to-produce-flywheels/)) · `lathe.ogg` | Work With Sounds / Torsten Nilsson | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | Radiator motor |

To regenerate the packaged sounds, download the original OGGs from the linked source pages using the filenames above. Install FFmpeg, NumPy, SciPy and Pillow, then run `python Tools/prepare_assets.py path/to/recordings`. The output comprises 44.1 kHz mono PCM WAV clips with sample-continuous motor loops and both toolbar states.

Packaging note: `Tools/prepare_assets.py` was not supplied with the source or binary archives. The regeneration instructions above refer to the original development project.
