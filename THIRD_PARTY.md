# Third-party code, packages and data

## Adapted source

From [GuitarAlchemist/ga-brutal](https://github.com/GuitarAlchemist/ga-brutal), `Experiments/Brutal/HallSlice` (MIT, copyright 2021 GuitarAlchemist, [licence](LICENSES/GuitarAlchemist-MIT.txt)), by way of [planetary-expeditions](https://github.com/GuitarAlchemist/planetary-expeditions):

| File here | Taken from | Changes |
|---|---|---|
| `src/EarthExpeditions/Gpu.cs` | `Program.cs`: Vulkan setup, frame loop, capture | Rewritten as one class; light-range colour, several samples per pixel, reversed depth and texture uploads added |
| `src/EarthExpeditions/Png.cs`, `Save` | `LegoAdapter.cs`, `SavePng` | Split into two methods; reading is new |

## Packages

The window, the Vulkan bindings and the shader compiler are the `Ahwoo.Brutal.*` NuGet packages, copyright (c) 2024 Ahwoo Limited, under the [BRUTAL License v1.0](LICENSES/BRUTAL/LICENSE.txt). It adds conditions to an MIT-like grant, for any product given to end users:

- the official logo, unaltered, shown before the app's main function: done at start, for three seconds;
- the BRUTAL copyright in the credits: key F1;
- [NOTICE.txt](NOTICE.txt) beside every copy: the build copies it.

Notices of the native parts, copied from the packages: [LICENSES/BRUTAL](LICENSES/BRUTAL). The logo itself is not in this repository, see [branding](src/EarthExpeditions/branding/README.md).

## Letters

`src/EarthExpeditions/ui/letters.png` is drawn from DejaVu Sans ([licence](LICENSES/DejaVu.txt)) by `tools/letters.py`. No font file is included.

## Place data, not in this repository

| Data | Owner | Terms | Used for |
|---|---|---|---|
| LiDAR HD terrain and canopy, BD ORTHO, CoSIA | IGN | Licence Ouverte 2.0 | Relief at 1 m, trees, ground kinds, fine colour grain |
| Copernicus DEM GLO-30 | DLR e.V. and Airbus Defence and Space, provided under Copernicus by the European Union and ESA | COPDEM-30 licence | Relief outside France, 8.5 % of the map |
| Sentinel-2, 24 June 2023 | European Union, Copernicus | Copernicus Sentinel terms | Where snow and plants stand |
