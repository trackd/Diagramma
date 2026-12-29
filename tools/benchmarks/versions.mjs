// The one place for what the JavaScript side of the harness needs to know: where downloads and results go, and the
// versions of the engines that have no package.json to read (prebuilt Rust and Go releases, the NetWasm SDK).
// NuGet versions are in Directory.Build.props, npm versions in js/package.json.
import path from 'node:path';

/** Downloads, toolchains, corpus and raw results. BENCH_CACHE moves it, so one folder holds all that must go afterwards. */
export const cache = process.env.BENCH_CACHE ? path.resolve(process.env.BENCH_CACHE) : path.resolve(import.meta.dirname, '.cache');

export const versions = {merman: '0.14.0', mmdr: '0.3.1', 'go-mermaid': '0.4.3', netwasm: '0.18.1'};
