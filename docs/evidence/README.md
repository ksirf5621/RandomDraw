# Evidence index

Screenshots, captures and logs used to support statements in the docs. Files here are generated from the actual app on this machine; they are not design references or mock-ups unless explicitly labelled.

| File | Phase | What it shows |
| --- | --- | --- |
| `phase1-first-launch.png` | 1 | Official WinUI template after first successful packaged Release launch. Blank dark body and custom title bar with placeholder icon — baseline only. Captured by `winapp ui screenshot -a 12172`; 1426×746. |
| `phase2-core-benchmark.txt` | 2 | Raw console output from `RandomDraw.Benchmarks` (Release, .NET 10.0.16, 4 logical CPUs): single-threaded core call cost and allocations. Core-only microbenchmark; not FPS or end-to-end latency. |
