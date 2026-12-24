import fs from 'node:fs';
import { pathToFileURL } from 'node:url';
import { join } from 'node:path';

// Keep Frenemy's timeout, cleanup and output handling for Relay writes.
const common = join(process.env.USERPROFILE, '.local', 'share', 'frenemy', '2.0.0', 'tools', 'wrapper-common.mjs');
const { MAX_PROMPT, resolveBin, leave, defaultDriver, timeLimit, readStdin, trimPrompt,
    installCleanup, scratchFile, runApp, deliver } = await import(pathToFileURL(common));
defaultDriver();
const bin = resolveBin('codex');
if (!bin) leave(127, 'Relay writer: Codex missing');
const limit = timeLimit('CODEX_TIMEOUT', () => 'Invalid Codex timeout');
const prompt = trimPrompt(await readStdin());
if (!prompt.length || prompt.length > MAX_PROMPT) leave(2, 'Invalid writer prompt size');
installCleanup();
const out = scratchFile(), err = scratchFile(), input = scratchFile();
fs.writeFileSync(input, prompt);
const code = await runApp({
    bin, args: ['exec', '-c', 'model_reasoning_effort="medium"', '--sandbox', 'workspace-write', '--skip-git-repo-check', '-'],
    out, err, input, seconds: limit.seconds,
    onTimeout: () => leave(124, 'Relay writer timed out'),
});
deliver('ask-codex', out, err, code);
