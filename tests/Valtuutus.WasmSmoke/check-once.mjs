// Usage: node check-once.mjs <_framework directory of the published app>
import { pathToFileURL } from 'node:url';

const frameworkDir = process.argv[2];
if (!frameworkDir) {
  console.error('usage: node check-once.mjs <_framework directory>');
  process.exit(2);
}

try {
  const { dotnet } = await import(pathToFileURL(`${frameworkDir}/dotnet.js`).href);
  const runtime = await dotnet.create();
  const { Engine } = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  const output = await Engine.Run();
  console.log(output);
  process.exit(output.startsWith('EXCEPTION') || output.includes('FAIL:') ? 1 : 0);
} catch (e) {
  console.log(`FAILED name=${e.name} message=${JSON.stringify(e.message)}`);
  process.exit(1);
}
