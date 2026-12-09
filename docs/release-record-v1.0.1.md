# v1.0.1 release record

Published on 2026-12-09 (Asia/Seoul) after the user authorized a v1.0.1 release once the hosted build passed.

## Cause and fix

- The scheduled `soak` runs failed from 2026-11-23 while extracting the FFmpeg fixture: Windows PowerShell inherited PowerShell 7's `PSModulePath` and loaded an incompatible `Expand-Archive`. Fixed in `0e82de8`. The `soak` workflow is now dispatched manually (`94dad11`).
- [Build run 48184664041](https://github.com/hhhhm8826/SimpleCapGIF/actions/runs/48184664041) then failed twice, with one different capture test each time. Both symptoms were reproduced locally by limiting .NET to two or four processors. FFmpeg stdout/stderr reads occupied thread-pool workers and delayed the first frame write. Fixed in `8423bdd`; see [decisions.md](decisions.md).
- With the original code, 4 of 8 (two processors) and 3 of 8 (four processors) repeated runs failed. With the fix, 0 of 15 failed in each configuration.

## Publication

- Release commit/tag: `d79d1a1a40624fb821700e0269eb891524a947ad` / `v1.0.1`.
- Hosted [build run 48195256762](https://github.com/hhhhm8826/SimpleCapGIF/actions/runs/48195256762) and [release run 48196191512](https://github.com/hhhhm8826/SimpleCapGIF/actions/runs/48196191512) passed. The release run built with zero warnings/errors, passed Core 136 + integration 136 + 60-second Soak 1 with zero failures/skips, and passed all four extracted-app conversion/runtime rejection scenarios. Source dirty=false.
- Published [SimpleCapGIF v1.0.1](https://github.com/hhhhm8826/SimpleCapGIF/releases/tag/v1.0.1) as latest, non-draft, non-prerelease. ZIP: `SimpleCapGIF-v1.0.1-win-x64.zip`, **92,413,857 bytes**, SHA-256 **d84554840f9784c98c9db4f65d795741e34a5552a1b8f4bab0b2eefc924ea6e2**. The GitHub asset digest, validation manifest and locally downloaded workflow ZIP hash all match.
- Evidence is retained in `artifacts/verification/v1.0.1/github-release-48196191512/`. The runtime manifest is unchanged from v1.0.0: `71264e2b9308e8944e8ff02bef01cbcb34531b81b7f64890e9753da0f5cb2423`.

## Not performed

The manual checklist was not rerun for v1.0.1. Desktop recording through the GUI and recording on a physical PC with few cores were not tested.
