// Exposes window.__render(source) once the .NET runtime is up, and window.__startup with the timings.
import {dotnet} from './_framework/dotnet.js';
const t0 = performance.now();
const {getAssemblyExports, getConfig} = await dotnet.create();
const exports = await getAssemblyExports(getConfig().mainAssemblyName);
const t1 = performance.now();
window.__render = async source => exports.Bench.Render(source);
window.__startup = {runtimeMs: t1 - t0, navigationToReadyMs: t1, engine: exports.Bench.Name()};
