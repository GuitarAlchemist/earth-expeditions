# Earth Expeditions

*[En français](README.md)*

A visit to places on Earth, made from open surveys. First place: the **Cirque de Gavarnie**, seen from the plateau de Bellevue, in the Pyrenees.

**State: a trial.** The program runs on Linux with a software renderer. An earlier version has run once on Windows and on a graphics card; this one has not, and there is no version to download. The automatic checks are started by hand and say nothing of a graphics card. The place data is not in this repository.

## What is measured, worked out, assumed

| | |
|---|---|
| **Measured** | The relief: IGN's LiDAR HD at 1 m over 91.5 % of the 5 km square; the rest, in Spain, comes from Copernicus at 30 m, and the seam between the two is not hidden. The forest: each spot of leaves is one laser point, in its place. Where grass, water and bare ground are. |
| **Worked out** | The sun and the moon for the date and hour, the shade of mountains and trees, the sky and the air. |
| **Read on a free photograph** | The look of the limestone beds, the colour of the wall, the path of the five waterfalls. The water then falls by the measured relief and the drag of the air. |
| **Assumed** | The dates of snow, leaves and waters; each thin bed, stone, streak and blade of grass; the flow of the falls and the speed of the water at the lip; the size of the leaf spots. |

The relief is never changed. The colours of the aerial photograph do not enter as they are: they carry the season, the snow and the shadows of a single day.

## Date and hour

One setting, the date and the legal hour in France, drives the sun, the shadows, the sky, the snow, the leaves, the grass and the water. Key N goes through four ready moments: winter in the morning, spring at dawn, summer at noon, autumn late in the day.

## Build

.NET 11 SDK (`global.json`), a Vulkan 1.3 driver.

```
tools/get-logo.sh        # or tools\get-logo.ps1 on Windows
dotnet run --project tools/slang -c Release -- --slangc PATH/slangc --shaders src/EarthExpeditions/shaders
dotnet build src/EarthExpeditions -c Release
dotnet run --project src/EarthExpeditions -c Release -- --check     # no graphics card, no data
dotnet run --project src/EarthExpeditions -c Release -- --pack FOLDER
```

[tools/qa](tools/qa/README.md) plays these checks again, and others on the place and the pictures, without the BRUTAL packages; it leaves a receipt that also says what was not played.

The app speaks French or English. It takes the computer's language; key F2 changes it and the choice is kept; `--lang fr` or `--lang en` imposes it.

## Places, with no network

The app opens no connection. A place comes as signed packs, in a folder, on a USB stick for instance.

```
EarthExpeditions --import FOLDER      # checks, lays out beside the place shown, then changes in one stroke
EarthExpeditions --places             # the place shown, the one before, the room taken
EarthExpeditions --back               # goes back to the place before
EarthExpeditions --forget             # gives back the room of the one before
```

- **Starter place.** A complete trial carries a light place in `packs/start`: the same relief, but one leaf spot in four beyond 900 m from Bellevue, and without the grain of the aerial photograph. The screen says so. It is laid out at the first start.
- **Checks.** The signature first (`packs/public-key.txt` or `--packs-key`), then the size and SHA-256 of each file, then the place's own list, `pack.json`, which must be one of this version's two.
- **Interruption.** The new place is written apart; one small file says which is shown, and it changes last. An import cut short leaves the place before, and resumes where it was. Killing the program was tried; a power cut was not.
- **Sizes.** The import says what must be brought, the room once laid out, the most during the change and the room afterwards.

`--pack FOLDER` opens an unpacked place directly; for a place you prepared yourself, add `--unpinned-pack`.

Views in a `--views` file carry a legal hour in France: `2026-07-05T13:45`. The hour skipped in spring is refused; the hour lived twice in autumn needs `+02:00` or `+01:00`. A picture already there is never replaced.

| Keys | |
|---|---|
| W A S D Q E, arrows | fly, look; Shift to go fast |
| + and - | the hour; Page Up and Down: the month; N: the four moments |
| Tab, B, T, H, R | next view, bricks, words, help, restart required to reload shaders |
| O or wheel | the telescope |
| G | aim at the Grande Cascade, or say that it is hidden |
| F1, F2 | credits; French or English |

**The telescope.** Wheel, or + and -, to zoom; right button or arrows to aim. One more notch back at the lowest power, O or Esc give back exactly the camera there was before. Azimuth, from true north, elevation and distance come from one and the same ray: zooming does not change them. When the ray meets only sky, no distance is given. The zoom stops when the picture covers only 100 measured points in height; L goes past. West is written O in French and W in English; the key O stays the same.

[tools/slang](tools/slang/README.md) builds all 21 runtime stages in Slang before launch. Slang is the default and a missing/stale set stops before Vulkan. `--shaders glsl` is the explicit temporary development oracle; normal publish is Slang-only.

`tools/gavarnie` holds the programs that prepare the maps of the place.

## Credits and licences

Relief, aerial photograph and land cover: IGN, Licence Ouverte 2.0. Relief outside France: Copernicus DEM. Engine: BRUTAL, copyright (c) 2024 Ahwoo Limited. The details are in [THIRD_PARTY.md](THIRD_PARTY.md).

No licence has been chosen yet for this repository's own code: all rights reserved until then; it may be read, not reused. The parts taken from elsewhere keep theirs.

[Planetary → Earth improvement guide](docs/PLANETARY-EARTH-TRANSFER.md): incremental terrain, telescope, Slang, material and SDK transfer.
