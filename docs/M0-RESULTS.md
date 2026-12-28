# M0 results

Historical record. The live scene shown here was replaced in M1; the `bench` command remains.

Measured 2026-12-28 on an RTX 4070, driver 621.24, Godot 4.8, Vulkan. Reproduce with the `bench`
command in the README.

## Conclusions

1. **Use perturbation for deep zoom and drop 64-bit floats.** Perturbation is 2 to 6 times faster
   than 64-bit in every case, works on GPUs without 64-bit support, and reached a width of 10^-30.
2. **Keep direct 32-bit iteration for the widest views.** It is about twice as fast there.
3. **10^12× is not a limit.** One full 512×512 grid at width 10^-12 takes under 2 ms. The app normally
   refreshes only strips of each grid, so the 3 ms per-frame budget looks realistic.
4. **No GPU read-back is needed.** The compute result feeds the terrain mesh directly.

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

## Live scene

![Live view](m0-live.png)

View widths 10^-1, 10^-10, 10^-19 and 10^-28. The full grid is recomputed every frame, at 1280×720
with 4× multisampling and shadows: 6.9, 2.4, 2.8 and 3.7 ms per frame (median).

## Not covered yet

- Only one deep location was measured. Regions with large interior areas run to the iteration
  limit and will cost more; the slower first live view shows this.
- Only the RTX 4070 was measured. Weaker GPUs still need testing.
- Below about 10^-30, 32-bit exponents start to run out.
- Blue specks along the shore are points very close to the boundary being coloured as water. This and the
  exact look belong to M1.
