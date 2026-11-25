// Actual Chrome UI probe; no game artwork, only the synthetic collision fixture.
const {spawn}=require('node:child_process');
const fs=require('node:fs/promises'),os=require('node:os'),path=require('node:path');
const wait=ms=>new Promise(r=>setTimeout(r,ms));
const assert=(ok,label)=>{if(!ok)throw Error(label);};
async function main(){
  const profile=await fs.mkdtemp(path.join(os.tmpdir(),'cq-npc-'));
  let chrome,ws;
  try{
    chrome=spawn(process.env.GMTEST_CHROME_BIN,['--headless=new','--disable-dev-shm-usage',
      '--remote-debugging-port=0','--user-data-dir='+profile,'--no-first-run',
      '--no-default-browser-check','--window-size=1000,1100','about:blank'],{stdio:'ignore'});
    let port;
    for(let i=0;i<100;i++){
      try{port=Number((await fs.readFile(path.join(profile,'DevToolsActivePort'),'utf8')).split('\n')[0]);if(port)break;}catch{}
      if(chrome.exitCode!==null)throw Error('Chrome exited before DevTools startup');
      await wait(100);
    }
    assert(port,'Chrome did not start');
    const pages=await(await fetch('http://127.0.0.1:'+port+'/json/list')).json();
    ws=new WebSocket(pages.find(p=>p.type==='page').webSocketDebuggerUrl);
    await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=()=>reject(Error('DevTools connection failed'));});
    let id=0;const pending=new Map();
    ws.onmessage=e=>{const m=JSON.parse(e.data);if(pending.has(m.id)){const p=pending.get(m.id);pending.delete(m.id);m.error?p.reject(Error('DevTools command failed')):p.resolve(m.result);}};
    const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}));});
    const ev=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error('Browser JS exception');return r.result.value;};
    const until=async(expression,label)=>{for(let i=0;i<80;i++){if(await ev(expression))return;await wait(75);}throw Error('Assertion failed: '+label);};
    const click=async(selector)=>{const point=await ev("(()=>{const e=document.querySelector("+JSON.stringify(selector)+");e.scrollIntoView({block:'center'});const r=e.getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2};})()");await mouse(point);};
    async function mouse(point){for(const type of ['mousePressed','mouseReleased'])await call('Input.dispatchMouseEvent',{type,x:point.x,y:point.y,button:'left',clickCount:1});}
    async function clickNpc(){
      const point=await ev("(()=>{const c=document.querySelector('#world-map');c.scrollIntoView({block:'center'});const r=c.getBoundingClientRect();return {x:r.x+r.width*12.5/21,y:r.y+r.height*10.5/21};})()");
      await mouse(point);
    }
    await call('Page.navigate',{url:process.env.CQ_NPC_URL});
    await until("!!document.querySelector('#login-form')",'login page');
    await ev("document.querySelector('[name=login]').value="+JSON.stringify(process.env.CQ_NPC_LOGIN)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_NPC_PASSWORD));
    await click('#login-form button');
    await until("document.querySelector('#status').textContent==='Create your character.'",'authentication');
    await ev("document.querySelector('[name=name]').value="+JSON.stringify(process.env.CQ_NPC_NAME));
    await click('#create-character button');
    await until("document.querySelector('#status').textContent==='Character ready to select.'",'create');
    await click('#select-character');
    await until("!document.querySelector('#enter-world').hidden",'select');
    await click('#enter-world');
    await until("!document.querySelector('#world-view').hidden && !!document.querySelector('[data-npc-id]')",'entry and NPC');
    await until("!document.querySelector('#silver-balance').hidden && document.querySelector('#silver-balance').textContent==='Silver: 0'",'initial authoritative Silver');
    await clickNpc();
    await until("document.querySelector('#status').textContent.includes('NPC unavailable') && document.querySelector('#npc-dialogue').hidden",'far canvas click denied');
    await click('[data-direction=east]');
    await until("document.querySelector('#world-map').dataset.playerX==='5'",'server-confirmed adjacent step');
    await clickNpc();
    await until("!document.querySelector('#npc-dialogue').hidden && document.querySelector('#npc-title').textContent==='Test Guide' && document.querySelector('#npc-text').textContent.includes('Welcome to Twin City!')",'near canvas click opens server dialogue');
    await ev("document.querySelector('#npc-dialogue').scrollIntoView({block:'center'})");
    const screenshot=await call('Page.captureScreenshot',{format:'png'});
    const bytes=Buffer.from(screenshot.data,'base64');assert(bytes.length>10000,'screenshot missing');
    await fs.writeFile(process.env.CQ_NPC_SCREENSHOT,bytes,{flag:'wx'});
    await click('#npc-close');
    await until("document.querySelector('#npc-dialogue').hidden",'close');
    await click('[data-npc-id="1"]');
    await until("!document.querySelector('#npc-dialogue').hidden",'accessible Talk button');
    await click('[data-direction=west]');
    await until("document.querySelector('#world-map').dataset.playerX==='4' && document.querySelector('#npc-dialogue').hidden",'move closes dialogue');
    await click('[data-monster-id]');
    await until("document.querySelector('#combat-result').textContent.includes('Monster unavailable')",'far attack denied');
    const skill='[data-skill-target]';
    const hpIs=hp=>"document.querySelector('[data-monster-id]').textContent.includes('HP "+hp+"/3')";
    const skillDenied="document.querySelector('#combat-result').textContent.includes('Test skill unavailable')";
    await click(skill);
    await until(skillDenied+" && "+hpIs(3),'far skill denied without damage');
    await click('[data-direction=south]');
    await until("document.querySelector('#world-map').dataset.playerY==='5'",'adjacent monster step');
    await click(skill);
    await until(hpIs(2)+" && document.querySelector('#combat-result').textContent==='Test skill hit: 1 damage. HP 2/3.'",'skill accepted');
    await click(skill);
    await until(skillDenied+" && "+hpIs(2),'early cooldown denied without damage');
    await wait(5200);
    await click(skill);
    await until(hpIs(1)+" && document.querySelector('#combat-result').textContent==='Test skill hit: 1 damage. HP 1/3.'",'skill accepted after cooldown');
    await click('[data-monster-id]');
    await until(hpIs(0),'normal attack finishes shared monster');
    await until("document.querySelector('[data-skill-target]').disabled",'dead target skill disabled');
    console.log('SKILL_CHROME_PASS distance denial, accepted hit, cooldown denial, recovery, shared monster defeat');
    await until("document.querySelector('[data-monster-id]').disabled && document.querySelector('#combat-result').textContent==='Test Monster defeated. EXP +7.'",'death shown');
    await until("document.querySelector('#silver-balance').textContent==='Silver: 11'",'kill ledger readback');
    await ev("document.querySelector('#monster-targets').scrollIntoView({block:'center'})");
    const combatShot=await call('Page.captureScreenshot',{format:'png'});
    const combatBytes=Buffer.from(combatShot.data,'base64');assert(combatBytes.length>10000,'combat screenshot missing');
    await fs.writeFile(process.env.CQ_COMBAT_SCREENSHOT,combatBytes,{flag:'wx'});
    console.log('COMBAT_CHROME_PASS HP 3 to 0, distant denial and death; PNG '+combatBytes.length+' bytes');
    const idle="document.querySelector('#item-panel').dataset.state==='idle'";
    const ownedDrop="#ground-items button[data-item-action=pickupItem][data-allowed=yes]";
    await until(idle+" && !!document.querySelector("+JSON.stringify(ownedDrop)+")",'ground drop displayed');
    const itemId=await ev("document.querySelector("+JSON.stringify(ownedDrop)+").dataset.itemId");
    const itemSelector=(list,action)=>"#"+list+" button[data-item-action="+action+"][data-item-id=\""+itemId+"\"]";
    const has=selector=>"!!document.querySelector("+JSON.stringify(selector)+")";
    await click(itemSelector('ground-items','pickupItem'));
    await until(idle+" && "+has(itemSelector('inventory-items','equipItem'))+" && !"+has(itemSelector('ground-items','pickupItem')),'pickup same ID, ground removed');
    await click(itemSelector('inventory-items','equipItem'));
    await until(idle+" && "+has(itemSelector('equipment-items','unequipItem'))+" && !"+has(itemSelector('inventory-items','equipItem')),'equip exclusive same ID');
    await ev("document.querySelector('#item-panel').scrollIntoView({block:'center'})");
    const equipmentShot=await call('Page.captureScreenshot',{format:'png'});
    const equipmentBytes=Buffer.from(equipmentShot.data,'base64');assert(equipmentBytes.length>10000,'item screenshot missing');
    await fs.writeFile(process.env.CQ_ITEMS_SCREENSHOT,equipmentBytes,{flag:'wx'});
    await click('#leave-world');
    await until("document.querySelector('#item-panel').hidden && !document.querySelector('#equipment-items [data-item-id]')",'leave clears item UI');
    await until("document.querySelector('#silver-balance').hidden && document.querySelector('#silver-balance').textContent===''",'leave clears Silver');
    await click('#enter-world');
    await until("!document.querySelector('#silver-balance').hidden && document.querySelector('#silver-balance').textContent==='Silver: 11'",'re-entry Silver readback');
    console.log('SILVER_CHROME_PASS zero, awarded, cleared, durable re-entry');
    await until(idle+" && !document.querySelector('#item-panel').hidden && "+has(itemSelector('equipment-items','unequipItem')),'re-entry reads equipped item');
    await click(itemSelector('equipment-items','unequipItem'));
    await until(idle+" && "+has(itemSelector('inventory-items','equipItem'))+" && !"+has(itemSelector('equipment-items','unequipItem')),'unequip same ID');
    await click('#refresh-items');
    await until(idle+" && "+has(itemSelector('inventory-items','equipItem')),'refresh reads inventory');
    console.log('ITEMS_CHROME_PASS same-ID drop, pickup, equip, re-entry, unequip, refresh; PNG '+equipmentBytes.length+' bytes');
    const dep=itemSelector('inventory-items','depositWarehouse'),wd=itemSelector('warehouse-items','withdrawWarehouse');
    const revisionOf=sel=>ev("Number(document.querySelector("+JSON.stringify(sel)+").dataset.revision)");
    const denial="document.querySelector('#item-status').textContent.includes('Warehouse change denied')";
    const r0=await revisionOf(dep);
    await click(dep);
    await until(idle+" && "+denial+" && "+has(dep)+" && !"+has(wd),'far deposit denied');
    assert(await revisionOf(dep)===r0,'denied revision');
    await click('[data-direction=east]');
    await until(idle+" && document.querySelector('#world-map').dataset.playerX==='5'",'approach Guide');
    await click(dep);
    await until(idle+" && "+has(wd)+" && !"+has(dep)+" && !"+has(itemSelector('inventory-items','equipItem')),'exclusive deposit');
    assert(await revisionOf(wd)===r0+1,'deposit revision');
    await ev("document.querySelector('#warehouse-section').scrollIntoView({block:'center'})");
    const wh=Buffer.from((await call('Page.captureScreenshot',{format:'png'})).data,'base64');
    assert(wh.length>10000,'warehouse screenshot');
    await fs.writeFile(process.env.CQ_WAREHOUSE_SCREENSHOT,wh,{flag:'wx'});
    await click('[data-direction=west]');
    await until(idle+" && document.querySelector('#world-map').dataset.playerX==='4'",'leave Guide range');
    await click(wd);
    await until(idle+" && "+denial+" && "+has(wd)+" && !"+has(dep),'far withdraw denied');
    assert(await revisionOf(wd)===r0+1,'denied revision');
    await click('#leave-world');
    await until("document.querySelector('#item-panel').hidden && !document.querySelector('#warehouse-items [data-item-id]')",'warehouse cleared');
    await click('#enter-world');
    await until(idle+" && "+has(wd)+" && !"+has(dep),'stored item re-entry');
    assert(await revisionOf(wd)===r0+1,'persisted revision');
    await click('[data-direction=east]');
    await until(idle+" && document.querySelector('#world-map').dataset.playerX==='5'",'return to Guide');
    await click(wd);
    await until(idle+" && "+has(dep)+" && !"+has(wd),'exclusive withdraw');
    assert(await revisionOf(dep)===r0+2,'withdraw revision');
    console.log('WAREHOUSE_CHROME_PASS');
    await click('#leave-world');
    await until("document.querySelector('#world-view').hidden && document.querySelector('#npc-dialogue').hidden && !document.querySelector('[data-npc-id]')",'leave clears dialogue and target');
    const version=await call('Browser.getVersion');
    console.log('NPC_CHROME_PASS '+version.product+' canvas click denied/accepted, Talk, Close, movement and leave; PNG '+bytes.length+' bytes');
  }finally{
    if(ws)ws.close();
    if(chrome&&chrome.exitCode===null){chrome.kill();await wait(500);}
    await fs.rm(profile,{recursive:true,force:true,maxRetries:3,retryDelay:200});
  }
}
main().catch(e=>{console.error(e.message);process.exitCode=2;});
