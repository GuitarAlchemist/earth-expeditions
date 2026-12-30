# Third-party code, packages and data

## Adapted source

From [GuitarAlchemist/ga-brutal](https://github.com/GuitarAlchemist/ga-brutal), `Experiments/Brutal/HallSlice` (MIT, copyright 2021 GuitarAlchemist, [licence](LICENSES/GuitarAlchemist-MIT.txt)), by way of [planetary-expeditions](https://github.com/GuitarAlchemist/planetary-expeditions):

| File here | Taken from | Changes |
|---|---|---|
| `src/EarthExpeditions/Gpu.cs` | `Program.cs`: Vulkan setup, frame loop, capture | Rewritten as one class; light-range colour, several samples per pixel, reversed depth and texture uploads added |
| `src/EarthExpeditions/Png.cs`, `Save` | `LegoAdapter.cs`, `SavePng` | Split into two methods; reading is new |

## Packages

The window, the Vulkan bindings and the shader compiler are the `Ahwoo.Brutal.*` NuGet packages, copyright (c) 2024 Ahwoo Limited, under the [BRUTAL License v1.0](LICENSES/BRUTAL/LICENSE.txt). It adds conditions to an MIT-like grant, for any product given to end users:

- the official logo, unaltered, shown before the app's main function: done at start and before any capture, for three seconds of frames that reached the screen; the file's SHA-256 is checked each time;
- the BRUTAL copyright in the credits: key F1;
- [NOTICE.txt](NOTICE.txt) beside every copy: the build copies it.

Notices of the native parts, copied from the packages: [LICENSES/BRUTAL](LICENSES/BRUTAL). The logo itself is not in this repository, see [branding](src/EarthExpeditions/branding/README.md).

## Asset packs

`src/EarthExpeditions/AssetPacks` and `tools/asset-packs` come unchanged from planetary-expeditions, by the same author. They use the Zstandard of .NET 11, no package.

## Shader compiler for the Slang set

`tools/slang` runs `slangc` from [Slang](https://github.com/shader-slang/slang) (Apache-2.0 with LLVM exception), which whoever builds brings along. No part of Slang is in this repository or loaded by the app; the SPIR-V it writes comes from this repository's own shaders.

## Letters

`src/EarthExpeditions/ui/letters.png` is drawn from DejaVu Sans ([licence](LICENSES/DejaVu.txt)) by `tools/letters.py`. No font file is included.

## Bright stars

`src/EarthExpeditions/shaders/etoiles.glsl`, and its twin `slang/etoiles.slang`, hold the place, brightness and colour class of 108 stars, written by `tools/gavarnie/etoiles.py` from [PyEphem](https://github.com/brandon-rhodes/pyephem) 4.2.1 (MIT, copyright Elwood Downey and Brandon Rhodes, [licence](LICENSES/PyEphem-MIT.txt)), which takes them from the Hipparcos catalogue (ESA, 1997). The program does not use PyEphem itself. Fainter stars and the Milky Way are drawn, not surveyed.

## Place data, not in this repository

Every map of a place names its sources in its `pack.json`, and says whether it is a survey or made from one.

| Data | Owner | Terms | Used for |
|---|---|---|---|
| LiDAR HD terrain, canopy and classed points, flights of August 2021; BD ORTHO; CoSIA 2021-2023 | IGN | Licence Ouverte 2.0 (Etalab): any use, naming the source and its date | Relief at 1 m, trees, ground kinds, fine colour grain |
| Copernicus DEM GLO-30 | DLR e.V. and Airbus Defence and Space, provided under Copernicus by the European Union and ESA | COPDEM-30 licence: use, adaptation and redistribution with its notices, which bind those who receive it | Relief outside France, 8.5 % of the map |
| Sentinel-2, 24 June 2023 | European Union, Copernicus | [Copernicus Sentinel licence](https://ads.atmosphere.copernicus.eu/licences/ec-sentinel): reproduction, distribution and adaptation; "Contains modified Copernicus Sentinel data 2023" | Where snow and plants stand |

ESA WorldCover served an early sketch outside this app. No map and no program here uses it.

## One photograph, looked at

[Cirque de Gavarnie 10 August 2019 - 1](https://commons.wikimedia.org/wiki/File:Cirque_de_Gavarnie_10_August_2019_-_1.jpg), Alexey Komarov, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). It is not in this repository, nor is any pixel of it, crop, texture or trained model. It was measured: how thick and how regular the limestone beds look, how dark walls and forest are next to snow, and where five waterfalls run. The shaders draw their own beds from numbers chosen to come close to those measures. A picture that shows the photograph beside the app must carry its author, its licence and its address.
