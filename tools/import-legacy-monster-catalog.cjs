'use strict';
// Independently written read-only Redux table importer. Reference data only; no SQL execution.
const typeColumns=["ID","Name","Mesh","Life","AttackMax","AttackMin","AttackRange","ViewRange","Accuracy","Defence","Dodge","SkillType","SkillAccuracy","MagicDefence","AttackSpeed","MoveSpeed","Level","AttackMode","AIType","SizeAdd","DropHelmet","DropNecklace","DropArmor","DropRing","DropWeapon","DropShield","DropBoots","DropHP","DropMP","BonusExp"];
const spawnColumns=["UID","Map","X1","Y1","X2","Y2","MonsterType","AmountPer","AmountMax","Frequency"];
function parseLegacyMonsterCatalog(sql){
  if(typeof sql!=="string"||sql.length>16*1024*1024)throw Error("Invalid or oversized reference SQL");
  const schemas={monstertype:typeColumns,spawns:spawnColumns};
  const records={monstertype:[],spawns:[]};
  const found=new Set();
  let current=null,columns=[];
  for(const raw of sql.split(/\r?\n/)){
    const line=raw.trim();
    const declaration=/^CREATE TABLE `(monstertype|spawns)` \($/.exec(line);
    if(declaration){
      if(current||found.has(declaration[1]))throw Error("Duplicate/incomplete table schema");
      current=declaration[1];columns=[];continue;
    }
    if(current){
      if(line.startsWith(")")){
        if(columns.join("|")!==schemas[current].join("|"))throw Error("Unexpected "+current+" column order");
        found.add(current);current=null;continue;
      }
      const column=/^`([^`]+)`\s/.exec(line);
      if(column)columns.push(column[1]);
      continue;
    }
    const target=/^INSERT\s+INTO\s+`?(monstertype|spawns)`?(?:\s|\()/i.exec(line);
    if(!target)continue;
    const table=target[1].toLowerCase();
    if(!found.has(table))throw Error("Missing validated schema for "+table);
    const match=/^INSERT INTO `(monstertype|spawns)` VALUES \((.*)\);$/.exec(line);
    if(!match)throw Error("Unsupported target INSERT format");
    // Strict single-row quoted fields; never invoke a SQL engine.
    if(!/^'[^'\\\r\n]*'(?:,\s*'[^'\\\r\n]*')*$/.test(match[2]))throw Error("Unsupported target field encoding");
    const values=[...match[2].matchAll(/'([^']*)'/g)].map(m=>m[1]);
    if(values.length!==schemas[table].length)throw Error("Unexpected "+table+" field count");
    records[table].push(values);
  }
  if(current||found.size!==2||!records.monstertype.length||!records.spawns.length)throw Error("Incomplete monster catalog");
  const number=(value,label,min,max)=>{
    if(!/^\d{1,10}$/.test(value))throw Error("Invalid "+label);
    const n=Number(value);
    if(!Number.isSafeInteger(n)||n<min||n>max)throw Error("Out of range "+label);
    return n;
  };
  const unique=(set,id,label)=>{if(set.has(id))throw Error("Duplicate "+label);set.add(id);};
  const typeIds=new Set(),spawnIds=new Set();
  const types=records.monstertype.map(v=>{
    const id=number(v[0],"monster ID",1,4294967295);
    unique(typeIds,id,"monster ID");
    if(!/^[A-Za-z0-9 _.-]{1,64}$/.test(v[1]))throw Error("Unsupported monster name");
    return {id,name:v[1],mesh:number(v[2],"mesh",0,4294967295),
      referenceLife:number(v[3],"life",1,65535),referenceLevel:number(v[16],"level",0,255)};
  }).sort((a,b)=>a.id-b.id);
  const spawns=records.spawns.map(v=>{
    const id=number(v[0],"spawn ID",1,4294967295);
    unique(spawnIds,id,"spawn ID");
    const mapId=number(v[1],"map ID",1,65535);
    const minX=number(v[2],"X1",0,65535),minY=number(v[3],"Y1",0,65535);
    const maxX=number(v[4],"X2",0,65535),maxY=number(v[5],"Y2",0,65535);
    const typeId=number(v[6],"spawn monster type",1,4294967295);
    const referenceAmountPer=number(v[7],"amount per",0,2147483647);
    const referenceAmountMax=number(v[8],"amount max",0,2147483647);
    const referenceFrequency=number(v[9],"frequency",0,2147483647);
    if(!typeIds.has(typeId))throw Error("Unknown spawn monster type");
    if(minX>maxX||minY>maxY||referenceAmountPer>referenceAmountMax)throw Error("Invalid spawn bounds or amount");
    return {id,mapId,typeId,minX,minY,maxX,maxY,referenceAmountPer,referenceAmountMax,referenceFrequency,
      referenceInactive:referenceAmountPer===0||referenceAmountMax===0||referenceFrequency===0};
  }).sort((a,b)=>a.id-b.id);
  return {schemaVersion:1,mode:"reference-only-not-runtime",types,spawns,
    counts:{types:types.length,spawns:spawns.length,twinCitySpawns:spawns.filter(x=>x.mapId===1002).length,
      inactiveReferenceSpawns:spawns.filter(x=>x.referenceInactive).length}};
}

module.exports={parseLegacyMonsterCatalog};
if(require.main===module){
  try{
    const fs=require('node:fs'),crypto=require('node:crypto'),path=require('node:path');
    if(process.argv.length!==4)throw Error('Usage: node tools/import-legacy-monster-catalog.cjs INPUT.sql OUTPUT.json');
    const input=path.resolve(process.argv[2]),output=path.resolve(process.argv[3]);
    if(input===output)throw Error('Input and output must be different');
    if(!fs.statSync(input).isFile()||fs.statSync(input).size>16*1024*1024)throw Error('Invalid or oversized input file');
    const bytes=fs.readFileSync(input);
    const result=parseLegacyMonsterCatalog(bytes.toString('latin1'));
    result.sourceSha256=crypto.createHash('sha256').update(bytes).digest('hex');
    fs.writeFileSync(output,JSON.stringify(result,null,2)+'\n',{flag:'wx',mode:0o600});
    console.log(JSON.stringify({status:'PASS',mode:result.mode,...result.counts,sourceSha256:result.sourceSha256}));
  }catch(e){console.error(e.message);process.exitCode=1;}
}
