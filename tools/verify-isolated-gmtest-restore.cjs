const fs=require('fs'),path=require('path'),cp=require('child_process'),crypto=require('crypto'),assert=require('assert/strict');
const source=process.argv[2], bin=process.argv[3], output=process.argv[4];
assert(/^classic_native_[0-9a-f]{12}$/.test(source),'Only isolated native probe database allowed.');
assert(process.env.PGPASSWORD,'Local test password required.');
assert(!fs.existsSync(output),'Output directory must be new.');
fs.mkdirSync(output);
const dest='classic_restore_'+crypto.randomBytes(6).toString('hex');
const env={...process.env,PGHOST:'127.0.0.1',PGPORT:'15432',PGUSER:'postgres'};
function run(name,args){const r=cp.spawnSync(path.join(bin,name+'.exe'),args,{env,encoding:'utf8',windowsHide:true,maxBuffer:16*1024*1024,timeout:60000});if(r.error||r.status!==0)throw Error(name+' failed (exit '+r.status+')');return r.stdout;}
function query(db,sql){return run('psql',['-X','-v','ON_ERROR_STOP=1','-A','-t','-d',db,'-c',sql]).trim();}
const tables=db=>query(db,"SELECT tablename FROM pg_catalog.pg_tables WHERE schemaname='public' ORDER BY tablename").split(/\r?\n/).filter(Boolean);
const hash=b=>crypto.createHash('sha256').update(b).digest('hex');
function snapshot(db){return tables(db).map(table=>{assert(/^[a-z][a-z0-9_]*$/.test(table));const count=Number(query(db,'SELECT count(*) FROM public."'+table+'"'));const data=query(db,'SELECT row_to_json(t)::text FROM public."'+table+'" t ORDER BY row_to_json(t)::text COLLATE "C"');return {table,count,hash:hash(data)};});}
const before=snapshot(source);assert(before.some(t=>t.table==='characters'&&t.count===2),'Expected two fixture characters');assert(before.some(t=>t.table==='gmtest_ground_items'&&t.count>=2),'Expected durable items');
const dump=path.join(output,'isolated-fixture.dump');run('pg_dump',['-Fc','--no-password','-f',dump,source]);run('createdb',['-T','template0',dest]);run('pg_restore',['--exit-on-error','--single-transaction','-d',dest,dump]);const after=snapshot(dest);assert.deepEqual(after,before,'Restored content mismatch');assert.deepEqual(snapshot(source),before,'Source changed during recovery drill');
const result={status:'PASS',scope:'isolated GMTest test database only',tables:before.map(({table,count})=>({table,count})),matchedTables:before.length,matchedRows:before.reduce((a,t)=>a+t.count,0),archiveBytes:fs.statSync(dump).size,archiveSha256:hash(fs.readFileSync(dump)),sourceUnchanged:true,restoreTarget:dest,source};
fs.writeFileSync(path.join(output,'restore-proof.json'),JSON.stringify(result,null,2),{flag:'wx'});console.log(JSON.stringify(result));
