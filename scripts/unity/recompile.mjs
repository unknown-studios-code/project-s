// Recompiles through the open Editor so the generated .csproj files list every script before
// `dotnet format` reads them. With no Editor open there is nothing to refresh: it says so and
// succeeds, because the .csproj files only change when the Editor compiles.
//
//   npm run unity:recompile
import { recompileGate, say, unityEditorOpen } from './_lib.mjs';

if (!unityEditorOpen()) {
  say('yellow', 'SKIP  no Editor has the project open; the .csproj files are as fresh as the last compile.');
  process.exit(0);
}

process.exit(recompileGate() ? 0 : 1);
