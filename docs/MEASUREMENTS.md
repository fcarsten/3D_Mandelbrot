# GPU measurements

RTX 4070, driver 621.24, Godot 4.8, Vulkan, 2026-12-28. Reproduce with the `bench` command in the README.

- **Perturbation** is 2 to 6 times faster than 64-bit floats in every case, works on GPUs without 64-bit
  support, and stays accurate to a width of 10^-30. The program uses it everywhere.
- Direct 32-bit iteration is about twice as fast for the widest views, but too coarse from about 10^-6 on.

## Speed and accuracy, 512×512 grid

GPU time is the median of 5 runs. Errors compare 144 points with 256-bit CPU arithmetic.
Height error is the worst case in the distance estimate, in grid cells.

| Place | Width | Mean iterations | Method | GPU ms | G iterations/s | Worst height error |
|---|---|---|---|---|---|---|
| whole set | 3 | 344 | 32-bit | 0.58 | 156 | 0.0001 |
| | | | 64-bit | 8.33 | 11 | 0.0001 |
| | | | perturbation | 1.31 | 69 | 0.0001 |
| seahorse valley | 5·10^-3 | 228 | 32-bit | 1.21 | 49 | 0.014 |
| | | | 64-bit | 11.52 | 5 | 0.0001 |
| | | | perturbation | 2.61 | 23 | 0.0002 |
| spiral | 10^-3 | 108 | 32-bit | 0.71 | 40 | 0.057 |
| | | | 64-bit | 4.45 | 6 | 0.0001 |
| | | | perturbation | 2.07 | 14 | 0.0004 |
| spiral | 10^-6 | 437 | 64-bit | 4.89 | 23 | 0.0001 |
| | | | perturbation | 0.99 | 116 | 0.006 |
| spiral | 10^-9 | 763 | 64-bit | 7.71 | 26 | 0.0001 |
| | | | perturbation | 1.30 | 154 | 0.009 |
| spiral | 10^-12 | 1089 | 64-bit | 10.86 | 26 | 0.11 |
| | | | perturbation | 1.84 | 156 | 0.015 |
| spiral | 10^-20 | 1960 | perturbation | 2.64 | 194 | 0.028 |
| spiral | 10^-30 | 3047 | perturbation | 3.69 | 216 | 0.037 |

A few points (at most 3 of 144) disagreed on whether they escape. All were less than 0.004 cells
from the boundary, so their height is effectively zero either way.

## Load while flying

Dive from the seahorse valley to width 10^-8 with the frame rate limit off, with plants, clouds and water. The GPU sets the pace;
the CPU is mostly idle.

| | 1280×720 | 2560×1440 |
|---|---|---|
| Frames per second, median | 208 | 110 |
| GPU per frame, without the computing of land | 4.4 ms | 8.5 ms |
| Own code on the main thread, including the world's ticks | 0.3 ms | 0.3 ms |
| Engine on the main thread | 0.6 ms | 0.6 ms |
| Whole program, of 24 logical processors | 0.6 | 0.65 |

These are values of the highest quality level.

## Quality levels

GPU time per frame without the computing of land, mean of four places with many plants or much water (`levels`, 2027-01-01).

| Level | 1920×1080 | 2560×1440 |
|---|---|---|
| Lowest | 1.9 ms | 2.3 ms |
| Low | 2.3 ms | 2.8 ms |
| Medium | 3.5 ms | 4.6 ms |
| High | 4.8 ms | 6.9 ms |
| Highest | 7.7 ms | 10.2 ms |

What the parts of the highest level cost at 1920×1080, found by leaving one out, in four places:

| Without | Saves |
|---|---|
| Resolution: half in each direction | 2.2 to 3.5 ms |
| Shadows | 1.2 to 2.0 ms |
| Smoothing of edges (MSAA 4×) | 0.9 to 1.3 ms |
| Clouds | 0.3 to 2.1 ms |
| Plants and stones | 0.2 to 1.2 ms |
| Shading of corners, light between slopes, reflections, glow | 0 to 0.5 ms each |

More than half of the time at this size does not depend on the resolution: it goes into the triangles of the land, which shadows draw
again. So the lower levels also use fewer triangles and shadow maps.

## Limits of these numbers

- Few locations were measured. Regions with large interior areas run to the iteration limit and cost more.
- Only the RTX 4070 was measured.
- Below about 10^-30, 32-bit exponents run out.
