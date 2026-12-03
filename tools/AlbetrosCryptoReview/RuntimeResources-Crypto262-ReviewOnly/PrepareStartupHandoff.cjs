// Offline-only Crypto262 handoff. No launch, config activation, DB or network access.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const ART = 'candidate-set.crypto262.review.json';
const RES = 'runtime-resources.crypto262.review.json';
const AP = '0582E7AE47AE3D7A5A3D7FCB9F47D70AF70A360F4D01ECE350F73CD08D78C5DC';
const RP = '0B5809A30556B740B1356E2D4AB563D545B1CD0B5A5B603ECA0061C4AF00441C';
const AD = 'CandidateArtifacts-Crypto262-ReviewOnly';
const RD = 'RuntimeResources-Crypto262-ReviewOnly';
const OUT = 'startup-handoff.crypto262.review.json';
const fail = message => { throw new Error(message); };
const check = (value, message) => { if (!value) fail(message); };
const hash = bytes => crypto.createHash('sha256').update(bytes).digest('hex').toUpperCase();
function safeParts(rel) {
  const parts = rel.split(/[\\/]/);
  check(parts.every(p => /^[A-Za-z0-9_][A-Za-z0-9_. -]*$/.test(p) && !/[. ]$/.test(p)), 'Unsafe relative path: ' + rel);
  return parts;
}
function entry(root, rel, directory = false) {
  let p = root;
  const parts = safeParts(rel);
  for (let i = 0; i < parts.length; i++) {
    p = path.join(p, parts[i]);
    const s = fs.lstatSync(p);
    check(!s.isSymbolicLink() && (i < parts.length - 1 || directory ? s.isDirectory() : s.isFile()), 'Unexpected entry: ' + rel);
  }
  return p;
}
function pinned(root, rel, pin) {
  const bytes = fs.readFileSync(entry(root, rel));
  check(hash(bytes) === pin, 'Manifest pin mismatch: ' + rel);
  return JSON.parse(bytes.toString('utf8').replace(/^\uFEFF/, ''));
}
function gates(m) {
  for (const k of ['runtimeAllowed','hostContainmentQualified','native5987LiveEnabled']) check(m[k] === false, 'Gate mismatch: ' + k);
}
function inventory(root, rows, dir, key, byteCheck) {
  const wanted = new Set();
  for (const row of rows) {
    const rel = row[key];
    const normalized = safeParts(rel).join('/').toLowerCase();
    check(!wanted.has(normalized), 'Duplicate: ' + rel);
    wanted.add(normalized);
    const bytes = fs.readFileSync(entry(root, dir + '/' + rel));
    check(hash(bytes) === row.sha256 && (!byteCheck || bytes.length === row.bytes), 'Payload mismatch: ' + rel);
  }
  const seen = new Set();
  function walk(prefix) {
    for (const item of fs.readdirSync(entry(root, dir + (prefix ? '/' + prefix : ''), true))) {
      const rel = prefix ? prefix + '/' + item : item;
      safeParts(rel);
      const s = fs.lstatSync(path.join(root, dir, ...rel.split('/')));
      check(!s.isSymbolicLink(), 'Unexpected link: ' + rel);
      if (s.isDirectory()) walk(rel);
      else {
        check(s.isFile() && wanted.has(rel.toLowerCase()) && !seen.has(rel.toLowerCase()), 'Unexpected file: ' + rel);
        seen.add(rel.toLowerCase());
      }
    }
  }
  walk('');
  check(seen.size === wanted.size, 'Inventory mismatch: ' + dir);
}
function build(root) {
  check(fs.lstatSync(root).isDirectory() && !fs.lstatSync(root).isSymbolicLink(), 'Invalid review root');
  const a = pinned(root, ART, AP), r = pinned(root, RES, RP);
  gates(a); gates(r);
  check(a.state === 'REVIEW_ONLY_NOT_ACTIVATED' && a.configCopied === false, 'Artifact state mismatch');
  check(r.state === 'RESOURCE_REVIEW_ONLY_NOT_ACTIVATED' && r.credentialsCopied === false && r.executablesCopied === false && r.configsActivationReady === false, 'Resource state mismatch');
  check(r.artifactManifestSha256 === AP && r.artifactDirectory === AD && r.resourceDirectory === RD, 'Resource binding mismatch');
  check(a.artifacts.length === 29 && r.resources.length === 1098 && r.resourceCount === 1098 && r.resources.reduce((n,x)=>n+x.bytes,0) === 23728033 && r.resourceBytes === 23728033, 'Coverage mismatch');
  inventory(root, a.artifacts, AD, 'name', false);
  inventory(root, r.resources, RD, 'path', true);
  const ids = r.resources.filter(x=>x.kind === 'map-smap').map(x=>Number(path.win32.basename(x.path,'.smap'))).sort((x,y)=>x-y);
  const deferred = Array.from({length:9},(_,i)=>1712+i);
  check(ids.length === 168 && new Set(ids).size === 168 && ids.every(Number.isSafeInteger) && ids.includes(1002) && ids.includes(1010) && deferred.every(x=>!ids.includes(x)), 'Baseline map scope mismatch');
  const dlls = a.artifacts.filter(x=>/\.dll$/i.test(x.name)).map(x=>x.name);
  check(dlls.length === 27, 'Dependency union mismatch');
  const roles = {};
  for (const role of ['Game','Login']) {
    const exe = 'Albetros.' + role + '.exe';
    check(a.artifacts.some(x=>x.name === exe), 'Missing role executable');
    const resources = r.resources.filter(x=>x.path.startsWith(role+'\\'));
    const mappings = [
      { review: exe+'.config.review', requiredName: exe+'.config', activation: 'DEFERRED' },
      { review: 'config_AMBAROSKI.cfg.review', requiredName: 'config_<MachineName>.cfg', activation: 'DEFERRED_SECRET_REQUIRED' },
      { review: 'AMBAROSKI.cfg.xml.review', requiredName: '<MachineName>.cfg.xml', activation: 'DEFERRED_QUALIFIED_ORM_CONFIG_REQUIRED' }
    ];
    check(mappings.every(m=>resources.some(x=>x.path===role+'\\'+m.review)), 'Missing role review template');
    roles[role] = {
      reviewResourceRoot: RD+'/'+role,
      futureWorkingDirectory: role,
      futureApplicationStartupPath: role,
      executable: AD+'/'+exe,
      dependencyPolicy: 'Reviewed shared DLL union; not a proven minimal role closure',
      dependencyFiles: dlls.map(name=>AD+'/'+name),
      resourceInventoryPrefix: role+'\\',
      resourceCount: resources.length,
      configurationMappings: mappings,
      requiredWritableDirectories: role==='Game'?['DisconnectionLogs']:[],
      defaultConfigFallbackApproved: false
    };
  }
  check(roles.Game.resourceCount+roles.Login.resourceCount===1098 && roles.Login.resourceCount===3, 'Role resource coverage mismatch');
  return {
    state:'STARTUP_HANDOFF_REVIEW_ONLY_NOT_ACTIVATED',
    priorCheckpoint:'418f6145cf47f36c1831559122bda50e61ab6d4a',
    runtimeAllowed:false, hostContainmentQualified:false, native5987LiveEnabled:false,
    artifactManifest:{path:ART,sha256:AP,count:29},
    resourceManifest:{path:RES,sha256:RP,count:1098,bytes:23728033},
    maps:{availableIds:ids,deferredIds:deferred,kunlunDisposition:'DEFERRED'},
    roles,
    activation:{allowed:false,configsMaterialized:false,artifactsCopied:false,gameLoginStarted:false},
    limitations:['Offline file integrity and role handoff only; not runtime trust, containment, DB connectivity, startup or gameplay acceptance.','Exact machine-specific configuration and writable log directory must be qualified before activation.','No dynamic destination or per-role minimal dependency closure proven.']
  };
}
try {
  const verifyOnly = process.argv[2] === '--verify-only';
  check(process.argv.length === (verifyOnly ? 4 : 3), 'Usage: node PrepareStartupHandoff.cjs [--verify-only] <review-root>');
  const root = path.resolve(process.argv[verifyOnly ? 3 : 2]);
  // Validate the existing receipt before doing any payload work. No writes in this mode.
  const receipt = verifyOnly ? fs.readFileSync(entry(root,OUT)) : null;
  if (verifyOnly) check(hash(receipt) === 'EEDD3159D8E4D6C3246A2BD893E6BE659C19049C765F4A5E4DF99721FCB04A64', 'Existing handoff pin mismatch');
  const plan = build(root);
  const bytes = Buffer.from(JSON.stringify(plan,null,2)+'\n');
  if (verifyOnly) {
    check(receipt.equals(bytes),'Existing handoff differs');
    console.log('STARTUP_HANDOFF_VERIFY_ONLY_PASS runtimeAllowed=false sha256='+hash(bytes));
  } else {
    const target = path.join(root,OUT);
    try { fs.writeFileSync(target,bytes,{flag:'wx'}); }
    catch (e) {
      if(e.code!=='EEXIST') throw e;
      check(fs.readFileSync(entry(root,OUT)).equals(bytes),'Existing handoff differs; refusing overwrite');
    }
    console.log('STARTUP_HANDOFF_REVIEW_PASS artifacts=29 resources=1098 maps=168 deferred=9 game='+plan.roles.Game.resourceCount+' login='+plan.roles.Login.resourceCount+' runtimeAllowed=false sha256='+hash(bytes));
  }
} catch(e) { console.error('STARTUP_HANDOFF_REVIEW_REJECTED: '+e.message); process.exitCode=1; }
