# Asset packs

A trial, off by default. Files are packed with Zstandard, one pack for each group of files that is wanted together, and laid out again when
somebody asks for the group, within a limit of bytes on disk. Nothing is lost: every file comes back byte for byte, and is compared.

From [planetary-expeditions](https://github.com/GuitarAlchemist/planetary-expeditions), same author, unchanged. Here a group is a place; in another app it may be anything that lives in one folder.
There is no new package: `System.IO.Compression.ZstandardEncoder` and `ZstandardDecoder` are in .NET 11.

## Try it

```powershell
$t = 'tools/asset-packs'
dotnet build $t -c Release
$run = { dotnet run --project $t -c Release --no-build -- @args }
& $run key C:\trial\private.pem                      # keep it to yourself; the public key is on screen
& $run pack C:\trial\places C:\trial\packs --release trial-1 --quality 5 --sign C:\trial\private.pem
& $run check C:\trial\packs --key PUBLIC --against C:\trial\places --reserve 600 --pinned gavarnie
& $run faults C:\trial\faults                        # every fault, on files made up there; about half a minute and 5 GB
& $run time C:\trial\packs C:\trial\times --key PUBLIC
dotnet run --project src/EarthExpeditions -c Release -- --packs C:\trial\packs --packs-key PUBLIC
```

When places change, run `pack` again into a new folder: groups and files are read from the disk, no list is written anywhere.

## Format, version 1

| File | What it is |
|---|---|
| `manifest.json` | format, version, release; packs; contents; groups |
| `manifest.json.signature` | 64 bytes, ECDSA P-256 with SHA-256 over the manifest as it is |
| `NAME-0123456789abcdef.pack` | blocks one after the other; the name holds the start of its fingerprint |
| `common-....pack` | what more than one group holds, once |

A **content** is what a file holds, named by its SHA-256. It is cut into **blocks** of 16 MiB, the last one shorter. A block is one
Zstandard frame with its packed size, its own SHA-256 when open, and a **stride**:

- 1: the bytes as they are.
- 2 or 4: the first byte of every number, then the second of every number, and so on. Bytes left over stay at the end. Nothing is said
  or assumed about what the numbers are, nor about the order of their bytes: it moves bytes, and the way back moves them again.
  Contents start at a whole block, and 16 MiB is a multiple of 4, so numbers are never cut between two blocks.

The packer tries the three and keeps the smallest. Files need no declared type.

## What is believed, in this order

1. The key the app knows. It is a trial key named by whoever runs it given by `--packs-key`: none is written in the app yet.
2. The signature, before a single letter of the manifest is read.
3. The manifest, strictly: unknown or repeated fields, other versions, odd paths, sizes that do not add up are refused, before anything
   is set aside or written on its word. A block is at most 16 MiB open, a file 1 GiB, a manifest 8 MiB.
4. Each block, opened into exactly the room it was described with, and compared.
5. Each file, read again from the disk, and compared, before it gets its name.
6. In the app, the reader of the place compares every byte once more with what the app was built to know (`Pack.Pinned`).

A signature does not say how old a manifest is: an older one signed by the same key is taken. That is what makes going back possible.

## On the disk

Under the folder of the groups, `.packs` holds the manifest last taken, work in hand, and a mark for each group made here.

- A group appears by one rename, whole. A block goes to its place in a `.part` that has its full length from the start.
- Cut anywhere, the next call compares what is there and goes on with the rest.
- Room is found before the work: the group longest unused is given back first. Pinned groups and the one in use never are.
- If the largest change between two groups does not fit the limit, nothing but the pinned group opens, and the app says so at the start.
- **Only folders made here are ever changed or given back.** Original files put there by somebody are used if they are right and refused
  if they are not, never mended, never deleted. The packs are only read.
- One at a time, also between processes. Another copy of the app may take back a place this one is reading: it is then made again.

Without the packs, the manifest kept here is used if its signature is right: what is laid out opens, the rest is refused and stays.

## What is missing

- A source behind a web address. `IPackSource` asks two questions, the manifest and a range of bytes, which plain files behind HTTPS answer.
- A key of your own, and where its private half lives.
- Windows, a real card, and times on them.
