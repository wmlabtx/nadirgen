# OKLab palette centroids

`oklab1024_mcgbnbxpg2udv8uz.bin` holds the 1024 reference colours used to turn an image into a
palette vector, so that images can be compared by their colours.

Vectors are comparable only if they were built from the same file. Never edit or regenerate it in place:
a new set is a new file with a new hash, and all stored vectors have to be recomputed.

## Format

| Property | Value |
|---|---|
| Size | 12 288 bytes, no header |
| Content | 1024 records of `L, a, b` |
| Number type | IEEE 754 `float32`, little-endian (C# `float`) |
| Colour space | OKLab (L from 0 to 1) |
| Hash | `mcgbnbxpg2udv8uz` (`AppHash.GetHash` of the whole file) |
| SHA-256 | `ab20bb2fd780b8dea39fba105f76bbbb430574a4f5fe9174a8a509abdad41028` |

Centroid `i` starts at byte `i * 12`.

| Indices | Centroids |
|---|---|
| 0..31 | Fixed grays (`a = b = 0`) with `L = i / 31`: 0 is black, 31 is white |
| 32..1023 | Colours, sorted by L, then a, then b |

## How it was built

1. All 256³ sRGB colours were converted to OKLab and averaged within cubic cells of side 0.009,
   which gives points of roughly uniform density over the sRGB gamut.
2. K-means with 1024 centroids ran over these points. The 32 grays took part in the assignment
   but never moved; the other 992 started with k-means++ (seed 1).

The median distance from a centroid to its nearest neighbour is 0.037.

## Reading

Check the hash against a constant in the code, not against the file name.

```csharp
using System.Runtime.InteropServices;

const string Hash = "mcgbnbxpg2udv8uz";

byte[] data = File.ReadAllBytes(path);
if (data.Length != 1024 * 3 * sizeof(float) || AppHash.GetHash(data) != Hash)
    throw new InvalidDataException("Palette file is damaged");

float[] centroids = MemoryMarshal.Cast<byte, float>(data).ToArray(); // L0, a0, b0, L1, ...
```

## Building a palette vector

`AppPalette.GetVector` implements these steps, except cutting off letterbox bars, which is left to the
caller. `AppPalette.Distance` is 1 minus the similarity. The centroid file is embedded in the assembly.

The goal: images with the same palette ("gray, blue and green") are close, and the overall lighting
does not matter. Composition and, to a degree, the proportions of the colours may differ.

Vectors built with different parameters are not comparable.

### Parameters

| Name | Value | Meaning |
|---|---|---|
| size | 256 | longer side of the image used for the vector, px |
| L0 | 0.55 | target mean lightness |
| λ | 0.5 | strength of the lightness normalization: 0 is none, 1 is full |
| σ | 0.018 | width of the Gaussian, OKLab units |
| ε | 0.05 | weights below this share of the nearest centroid's weight are dropped |
| γ | 0.25 | compression of the colour shares |

### Steps

**1. Prepare the image.** Cut off letterbox bars, if any: they would distort both the mean lightness
and the histogram. A dark background that belongs to the picture must stay. Downscale so that the
longer side is at most 256 px, averaging the 8-bit sRGB values (box filter). Never upscale.

**2. Convert every pixel to OKLab.** `u` is an 8-bit channel value:

```text
c = u / 255
linear = c / 12.92                        if c <= 0.04045
         ((c + 0.055) / 1.055) ^ 2.4      otherwise

l = cbrt(0.4122214708 R + 0.5363325363 G + 0.0514459929 B)
m = cbrt(0.2119034982 R + 0.6806995451 G + 0.1073969566 B)
s = cbrt(0.0883024619 R + 0.2817188376 G + 0.6299787005 B)

L = 0.2104542553 l + 0.7936177850 m - 0.0040720468 s
a = 1.9779984951 l - 2.4285922050 m + 0.4505937099 s
b = 0.0259040371 l + 0.7827717662 m - 0.8086757660 s
```

**3. Normalize the lightness.** A change of exposure multiplies L, a and b by the same factor, so all
three are scaled together, with one factor for the whole image:

```text
k = (L0 / max(mean L, 0.05)) ^ λ
(L, a, b) = k * (L, a, b)
```

The lower bound 0.05 only protects an almost black image from division by zero.

**4. Spread each pixel over the nearby centroids.** `d_i` is the Euclidean distance from the pixel to
centroid `i`, `d_min` is the smallest of them:

```text
w_i = exp(-(d_i^2 - d_min^2) / (2 σ^2))     // 1 for the nearest centroid
w_i = max(0, w_i - ε)                       // fades to zero without a jump
w_i = w_i / sum(w)                          // every pixel weighs 1 in total
```

Only centroids with `d_i^2 < d_min^2 + 0.00194` get a weight: typically 6 or 7 of them, at most about 15.

**5. Build the histogram.** Add up the weights of all pixels in 1024 bins and divide by the number
of pixels: `h_i` is the share of colour `i`, and the shares sum to 1.

**6. Compress and normalize.**

```text
v_i = h_i ^ γ
v = v / sqrt(sum(v_i^2))
```

The compression keeps a large area of one colour from hiding the rest of the palette.

### Comparing

The similarity of two images is the dot product of their vectors (cosine similarity),
from 0 (no common colours) to 1. Only the order and the differences matter: unrelated images
often score well above 0.

### Where the values come from

They were chosen on 16 screenshots of one film, 9 of them from the same scene, so treat them as a
starting point. With these values every frame of the scene was closer to each other frame of it than
to any of 5 frames with another palette (the smallest difference was only 0.025), and a copy one stop
darker or lighter scored at least 0.91 against its original.

Not checked yet: stones, black-and-white minerals, uneven light (shadows) and the colour of the light.

## Test results

Distances from `AppPalette.Distance` (0 is the same palette, 1 is no common colours), printed by the
`Distance_Report` test in `tests/AppPaletteTest.cs`. The images are in `tests/images/vectors`, which
is not in git.

```powershell
dotnet run --project tests -c Release -- --filter "Name=Distance_Report" --output Detailed --show-stdout All
```

`gab.jpg` is a photo, `gab_*` are its distorted copies and two other shots of the same subject.
`pb01`–`pb16` are film screenshots with the letterbox bars cut off: 01–09 are one scene, 10–16 are
other scenes.

### Summary

| From | To | Distance |
|---|---|---|
| `pb01` | the same scene, 02–09 | 0.012 – 0.109 |
| `pb01` | other scenes, 10–16 | 0.161 – 0.245 |
| `pb01` | all `gab` images | 0.366 – 0.598 |
| `gab` | all `pb` frames | 0.276 – 0.471 |

The weakest places: `gab_xor` (strong darkening with an overlay, 0.262) and full sepia
(0.259) are almost as far from `gab.jpg` as the nearest film frame `pb16` (0.276).
The black-and-white copy is farther still (0.348), which is expected: its colours are gone.

### From gab.jpg

| Image | Distance |
|---|---|
| `gab_flip.jpg` | 0.001 |
| `gab_r90.jpg` | 0.001 |
| `gab_scale.jpg` | 0.002 |
| `gab_logo.jpg` | 0.005 |
| `gab_r3.jpg` | 0.006 |
| `gab_crop.jpg` | 0.009 |
| `gab_r10.jpg` | 0.013 |
| `gab_bri_p07.jpg` | 0.018 |
| `gab_bri_m07.jpg` | 0.020 |
| `gab_sat_140.jpg` | 0.021 |
| `gab_sat_070.jpg` | 0.026 |
| `gab_toside.jpg` | 0.034 |
| `gab_noice.jpg` | 0.038 |
| `gab_blur.jpg` | 0.039 |
| `gab_exp.jpg` | 0.041 |
| `gab_sim1.jpg` | 0.046 |
| `gab_sat_180.jpg` | 0.051 |
| `gab_bri_p15.jpg` | 0.060 |
| `gab_sepia_050.jpg` | 0.076 |
| `gab_bri_m15.jpg` | 0.090 |
| `gab_sat_040.jpg` | 0.120 |
| `gab_sim2.jpg` | 0.136 |
| `gab_face.jpg` | 0.144 |
| `gab_sepia_100.jpg` | 0.259 |
| `gab_xor.jpg` | 0.262 |
| `pb16.png` | 0.276 |
| `pb09.png` | 0.303 |
| `pb14.png` | 0.319 |
| `gab_bw.jpg` | 0.348 |
| `pb06.png` | 0.356 |
| `pb04.png` | 0.360 |
| `pb03.png` | 0.370 |
| `pb12.png` | 0.380 |
| `pb15.png` | 0.381 |
| `pb05.png` | 0.382 |
| `pb08.png` | 0.387 |
| `pb07.png` | 0.390 |
| `pb01.png` | 0.395 |
| `pb02.png` | 0.401 |
| `pb11.png` | 0.427 |
| `pb10.png` | 0.442 |
| `pb13.png` | 0.471 |

### From pb01.png

| Image | Distance |
|---|---|
| `pb02.png` | 0.012 |
| `pb08.png` | 0.034 |
| `pb03.png` | 0.038 |
| `pb04.png` | 0.046 |
| `pb06.png` | 0.047 |
| `pb07.png` | 0.053 |
| `pb05.png` | 0.070 |
| `pb09.png` | 0.109 |
| `pb10.png` | 0.161 |
| `pb16.png` | 0.176 |
| `pb11.png` | 0.184 |
| `pb14.png` | 0.184 |
| `pb15.png` | 0.225 |
| `pb12.png` | 0.229 |
| `pb13.png` | 0.245 |
| `gab_sim2.jpg` | 0.366 |
| `gab_toside.jpg` | 0.370 |
| `gab_exp.jpg` | 0.371 |
| `gab_blur.jpg` | 0.381 |
| `gab_logo.jpg` | 0.382 |
| `gab_crop.jpg` | 0.384 |
| `gab_sat_070.jpg` | 0.387 |
| `gab_sim1.jpg` | 0.391 |
| `gab_sat_040.jpg` | 0.392 |
| `gab_bri_m07.jpg` | 0.393 |
| `gab_scale.jpg` | 0.394 |
| `gab.jpg` | 0.395 |
| `gab_bri_p07.jpg` | 0.395 |
| `gab_flip.jpg` | 0.396 |
| `gab_r90.jpg` | 0.396 |
| `gab_r3.jpg` | 0.397 |
| `gab_r10.jpg` | 0.400 |
| `gab_noice.jpg` | 0.403 |
| `gab_sat_140.jpg` | 0.403 |
| `gab_bri_m15.jpg` | 0.404 |
| `gab_bri_p15.jpg` | 0.408 |
| `gab_sat_180.jpg` | 0.415 |
| `gab_xor.jpg` | 0.479 |
| `gab_sepia_050.jpg` | 0.482 |
| `gab_bw.jpg` | 0.497 |
| `gab_face.jpg` | 0.556 |
| `gab_sepia_100.jpg` | 0.598 |
