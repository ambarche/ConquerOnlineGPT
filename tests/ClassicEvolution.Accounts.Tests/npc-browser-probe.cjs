// Actual Chrome UI probe; no game artwork, only the synthetic collision fixture.
const {spawn}=require('node:child_process');
const fs=require('node:fs/promises'),os=require('node:os'),path=require('node:path');
const wait=ms=>new Promise(r=>setTimeout(r,ms));
const assert=(ok,label)=>{if(!ok)throw Error(label);};
async function main(){
  const profile=await fs.mkdtemp(path.join(os.tmpdir(),'cq-npc-'));
  let chrome;
  const sockets=[];
  try{
    chrome=spawn(process.env.GMTEST_CHROME_BIN,['--headless=new','--disable-dev-shm-usage',
      '--remote-debugging-port=0','--user-data-dir='+profile,'--no-first-run',
      '--no-default-browser-check','--window-size=1000,1100','about:blank'],{stdio:['ignore','ignore','pipe']});
    let port, launchError, startupLog='';
    chrome.on('error',e=>{launchError=e.code||e.name;});
    chrome.stderr.on('data',bytes=>{if(!port)startupLog=(startupLog+bytes.toString('utf8')).slice(-1600);});
    const startupDeadline=Date.now()+30000;
    while(Date.now()<startupDeadline){
      if(launchError)throw Error('Chrome launch failed: '+launchError);
      if(chrome.exitCode!==null)throw Error('Chrome exited before DevTools startup: '+chrome.exitCode+' '+startupLog);
      try{port=Number((await fs.readFile(path.join(profile,'DevToolsActivePort'),'utf8')).split('\n')[0]);if(port)break;}catch{}
      await wait(100);
    }
    assert(port,'Chrome DevTools startup timed out after 30s: '+startupLog);
    const pages=await(await fetch('http://127.0.0.1:'+port+'/json/list')).json();
    async function connectPage(url){
      const ws=new WebSocket(url); sockets.push(ws);
      await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=()=>reject(Error('DevTools connection failed'));});
      let id=0;const pending=new Map();
      ws.onmessage=e=>{const m=JSON.parse(e.data);if(pending.has(m.id)){const p=pending.get(m.id);pending.delete(m.id);m.error?p.reject(Error('DevTools command failed')):p.resolve(m.result);}};
      const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}));});
      const ev=async expression=>{const r=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});if(r.exceptionDetails)throw Error('Browser JS exception');return r.result.value;};
      const until=async(expression,label)=>{for(let i=0;i<80;i++){if(await ev(expression))return;await wait(75);}throw Error('Assertion failed: '+label);};
      async function mouse(point){for(const type of ['mousePressed','mouseReleased'])await call('Input.dispatchMouseEvent',{type,x:point.x,y:point.y,button:'left',clickCount:1});}
      const click=async(selector)=>{await call('Page.bringToFront');const point=await ev("(()=>{const e=document.querySelector("+JSON.stringify(selector)+");e.scrollIntoView({block:'center'});const r=e.getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2};})()");await mouse(point);};
      return {call,ev,until,click,mouse};
    }
    const {call,ev,until,click,mouse}=await connectPage(pages.find(p=>p.type==='page').webSocketDebuggerUrl);
    if(process.env.CQ_SCROLL_URL){
      const family=process.env.CQ_SCROLL_FAMILY;
      const routes=process.env.CQ_SCROLL_TRAVEL_ROUTES?JSON.parse(process.env.CQ_SCROLL_TRAVEL_ROUTES):null;
      const market=process.env.CQ_SCROLL_MARKET==='1';
      const npc='[data-npc-id="'+(market?5004:1)+'"]';
      const xIs=x=>"document.querySelector('#world-map').dataset.playerX==="+JSON.stringify(String(x));
      const near=market?241:5, far=market?240:4;
      assert(['Meteor','DragonBall'].includes(family),'valid scroll fixture family');
      const other=family==='Meteor'?'DragonBall':'Meteor';
      const hidden="document.querySelector('#scroll-conversion').hidden";
      const idle="document.querySelector('#item-panel').dataset.state==='idle'";
      const button=(f,d)=>'button[data-scroll-family="'+f+'"][data-scroll-direction="'+d+'"]';
      const disabled=(f,d)=>"document.querySelector("+JSON.stringify(button(f,d))+").disabled";
      const count=n=>idle+" && document.querySelector('#inventory-heading').textContent==='Inventory ("+n+"/16)'";
      const ids=()=>ev("Array.from(document.querySelectorAll('#inventory-items li[data-item-id]'),e=>e.dataset.itemId).sort()");
      async function login(){
        await call('Page.navigate',{url:process.env.CQ_SCROLL_URL});
        await until("!!document.querySelector('#login-form')",'scroll login page');
        await ev("document.querySelector('[name=login]').value="+JSON.stringify(process.env.CQ_SCROLL_LOGIN)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_SCROLL_PASSWORD));
        await click('#login-form button');
        await until("document.querySelector('#status').textContent==='Character ready to select.'",'scroll authentication');
        await click('#select-character');
        await until("!document.querySelector('#enter-world').hidden",'scroll character selected');
        await click('#enter-world');
        await until("!document.querySelector('#world-view').hidden && document.querySelector('#world-map').dataset.playerX!==undefined"+(routes?'':" && !!document.querySelector('[data-npc-id]')"),'scroll world entry');
      }
      if(routes){
        const mapIs=id=>"document.querySelector('#world-map').dataset.mapId==="+JSON.stringify(String(id));
        const travelHidden="document.querySelector('#npc-travel').hidden";
        const coords=()=>ev("[Number(document.querySelector('#world-map').dataset.playerX),Number(document.querySelector('#world-map').dataset.playerY)]");
        async function walk(steps){
          const delta={east:[1,0],west:[-1,0],south:[0,1],north:[0,-1]};
          let [x,y]=await coords();
          for(const direction of steps){
            const [dx,dy]=delta[direction]; x+=dx;y+=dy;
            await click('[data-direction='+direction+']');
            await until(xIs(x)+" && document.querySelector('#world-map').dataset.playerY==="+JSON.stringify(String(y))+" && !document.querySelector('[data-direction="+direction+"]').disabled",'travel step '+direction+' '+x+','+y);
          }
        }
        async function talk(id,destination){
          await click('[data-npc-id="'+id+'"]');
          await until('!'+travelHidden+" && document.querySelector('#npc-travel').textContent==="+JSON.stringify('Travel to '+destination),'travel dialogue '+destination);
          assert(await ev(hidden),'travel NPC cannot convert scrolls');
        }
        const hunt=Array.isArray(routes.toMonster);
        const equipHunt=hunt && process.env.CQ_SCROLL_HUNT_EQUIPMENT==='1';
        const huntInventory=equipHunt?15:16;
        const equipped=id=>"!!document.querySelector("+JSON.stringify('#equipment-items li[data-item-id="'+id+'"]')+")";
        const silverIs=n=>"document.querySelector('#silver-balance').textContent==="+JSON.stringify('Silver: '+n);
        const expIs=n=>"document.querySelector('#character-details').textContent.includes("+JSON.stringify('EXP '+n)+")";
        await login(); await until(mapIs(1002)+' && '+count(hunt?15:16),'Twin City travel start');
        let lootId=null;
        if(hunt){
          await until(silverIs(0)+' && '+expIs(0),'initial hunting rewards');
          await click('[data-monster-id="2"]');
          await until("document.querySelector('#combat-result').textContent.includes('Monster unavailable')",'far attack denied');
          await walk(routes.toMonster);
          for(const hp of [2,1]){
            await click('[data-monster-id="2"]');
            await until("document.querySelector('#combat-result').textContent.includes('HP "+hp+"/3')",'nonlethal attack '+hp);
            assert(await ev(silverIs(0)+' && '+expIs(0)),'no premature reward');
          }
          await click('[data-monster-id="2"]');
          await until("document.querySelector('#combat-result').textContent==='Test Monster defeated. EXP +7.' && "+silverIs(11)+' && '+expIs(7),'combined kill rewards');
          const drop='#ground-items button[data-item-action=pickupItem][data-allowed=yes]';
          await until("!!document.querySelector("+JSON.stringify(drop)+") && "+idle,'owned loot');
          lootId=await ev("document.querySelector("+JSON.stringify(drop)+").dataset.itemId");
          await click(drop);await until(count(16),'hunting pickup');
          assert((await ids()).includes(lootId),'same loot identity');
          if(equipHunt){
            const equip='#inventory-items button[data-item-action=equipItem][data-item-id="'+lootId+'"]';
            await click(equip);
            await until(count(huntInventory)+' && '+equipped(lootId),'equip earned accessory');
            assert(!(await ids()).includes(lootId),'equipped item leaves inventory');
          }
          await walk(routes.fromMonster);
        }
        const before=await ids();
        await walk(routes.toConductress);
        await talk(10050,'Market');
        await click('#npc-close');await until(travelHidden,'closing travel dialogue');
        await talk(10050,'Market');await click('#npc-travel');
        await until(mapIs(1036)+' && '+travelHidden+" && !document.querySelector('[data-direction=east]').disabled",'arrived Market');
        assert(JSON.stringify(await coords())==='[211,196]','Market arrival');
        if(hunt){
          await until(silverIs(11)+' && '+expIs(7)+' && '+count(huntInventory)+(equipHunt?' && '+equipped(lootId):''),'rewards and equipment survive map switch');
          assert(await ev("!document.querySelector('[data-monster-id]') && !document.querySelector('#ground-items button[data-item-action=pickupItem]')"),'Market has no hunting or ground loot');
        }
        await walk(routes.toLee);
        await click('[data-npc-id="5004"]');
        await until('!'+hidden+' && !'+disabled(family,'Pack'),'Market Lee pack enabled');
        assert(await ev(travelHidden),'Lee is not a travel NPC');
        const inventorySize=hunt?huntInventory:16;
        await click(button(family,'Pack'));await until(count(inventorySize-9),'travel pack');
        const packed=await ids();assert(packed.filter(id=>before.includes(id)).length===inventorySize-10,'travel pack conservation');
        await click(button(family,'Unpack'));await until(count(inventorySize),'travel unpack');
        const restored=await ids();assert(restored.filter(id=>before.includes(id)).length===inventorySize-10,'travel unpack conservation');
        const marketPosition=await coords();
        await click('#leave-world');await until("document.querySelector('#world-view').hidden",'leave Market');
        await login();await until(mapIs(1036)+' && '+count(inventorySize)+(equipHunt?' && '+equipped(lootId):''),'resume Market with equipment');
        assert(JSON.stringify(await coords())===JSON.stringify(marketPosition),'Market position persisted');
        assert(JSON.stringify(await ids())===JSON.stringify(restored),'Market inventory persisted');
        await walk(routes.toController);
        await talk(45,'Twin City');await click('#npc-travel');
        await until(mapIs(1002)+" && !document.querySelector('[data-direction=east]').disabled",'returned Twin City');
        assert(JSON.stringify(await coords())==='[429,378]','Twin City return');
        await click('#leave-world');await until("document.querySelector('#world-view').hidden",'leave Twin City');
        await login();await until(mapIs(1002)+' && '+count(inventorySize)+(equipHunt?' && '+equipped(lootId):''),'resume Twin City with equipment');
        assert(JSON.stringify(await coords())==='[429,378]' && JSON.stringify(await ids())===JSON.stringify(restored),'return and inventory persisted');
        if(hunt){await until(silverIs(11)+' && '+expIs(7),'durable hunting rewards');assert(equipHunt?!restored.includes(lootId):restored.includes(lootId),'loot survives in exactly its expected location');}
        if(Array.isArray(routes.returnToMonster)){
          await walk(routes.returnToMonster);
          const monster='#monster-targets button[data-monster-id="3"]:not(:disabled)';
          await until("!!document.querySelector("+JSON.stringify(monster)+")",'fresh monster after respawn');
          for(const hp of [2,1]){
            await click(hp===2?'#monster-targets button[data-skill-target="3"]':monster);
            await until("document.querySelector('#combat-result').textContent.includes('HP "+hp+"/3')"+(hp===2?" && document.querySelector('#combat-result').textContent.startsWith('Test skill hit:')":''),'respawned monster hit '+hp);
          }
          await click(monster);
          await until(silverIs(22)+' && '+expIs(4)+" && document.querySelector('#character-details').textContent.includes('Level 2')",'second kill awards once and advances level');
          const drop='#ground-items button[data-item-action=pickupItem][data-allowed=yes]';
          await until("!!document.querySelector("+JSON.stringify(drop)+") && "+idle,'second kill loot');
          const nextLoot=await ev("document.querySelector("+JSON.stringify(drop)+").dataset.itemId");
          assert(nextLoot!==lootId,'distinct item identity after respawn');
          await click(drop);
          await until(count(inventorySize+1)+' && '+equipped(lootId),'second loot and original equipment');
          assert(await ev("!document.querySelector('#composition-section').hidden && document.querySelector('#composition-donor').options.length===17"),'composition reuses populated inventory');
          await walk(routes.fromSecondMonster);
        }
        await click('#leave-world');await until("document.querySelector('#world-view').hidden",'travel probe exits');
        console.log((hunt?'MARKET_HUNT_TRAVEL_CHROME_PASS':'MARKET_TRAVEL_CHROME_PASS')+' '+family+' Twin City->Market->Lee->Twin City, durable position and inventory');return;
      }
      await login();
      await until(count(16)+' && '+hidden,'initial inventory and hidden conversion');
      const before=await ids();
      await click(npc);
      await until("document.querySelector('#status').textContent.includes('NPC unavailable') && "+hidden,'far dialogue denied');
      await click('[data-direction=east]');
      await until(xIs(near)+" && !document.querySelector('[data-direction=east]').disabled",'approach guide');
      await click(npc);
      await until('!'+hidden+' && !'+disabled(family,'Pack')+' && '+disabled(family,'Unpack'),'only pack enabled');
      assert(await ev(disabled(other,'Pack')+' && '+disabled(other,'Unpack')),'wrong family controls disabled');
      if(market)assert(await ev("document.querySelector('#npc-title').textContent==='Millionaire Lee' && !document.querySelector('[data-npc-id=\"1\"]') && !document.querySelector('[data-monster-id]')"),'Market NPC only');
      await click('#npc-close');
      await until(hidden,'closing hides conversion');
      await click(npc);
      await until('!'+hidden+' && !'+disabled(family,'Pack'),'reopen guide');
      await click(button(family,'Pack'));
      await until(count(7)+' && '+disabled(family,'Pack')+' && !'+disabled(family,'Unpack')+" && document.querySelector('#item-status').textContent==='Scroll conversion completed.'",'pack reduces 16 to 7');
      const packed=await ids();
      assert(packed.length===7 && packed.filter(id=>before.includes(id)).length===6,'ten inputs consumed, six fillers unchanged');
      await click('[data-direction=west]');
      await until(hidden+" && "+xIs(far)+" && !document.querySelector('[data-direction=west]').disabled",'movement closes conversion');
      await click('[data-direction=east]');
      await until(xIs(near)+" && !document.querySelector('[data-direction=east]').disabled",'return to guide');
      await click(npc);
      await until('!'+hidden+' && !'+disabled(family,'Unpack'),'unpack available only after fresh dialogue');
      await click(button(family,'Unpack'));
      await until(count(16)+' && !'+disabled(family,'Pack')+' && '+disabled(family,'Unpack')+" && document.querySelector('#item-status').textContent==='Scroll conversion completed.'",'unpack restores 16');
      const restored=await ids();
      assert(restored.length===16 && restored.filter(id=>packed.includes(id)).length===6 && restored.filter(id=>before.includes(id)).length===6,'ten fresh units, six unchanged fillers');
      await click('#leave-world');
      await until(hidden+" && document.querySelector('#world-view').hidden",'leave hides conversion');
      await login();
      await until(count(16)+' && '+hidden,'fresh login reads durable inventory');
      assert(JSON.stringify(await ids())===JSON.stringify(restored),'restored identities persist');
      await click('#leave-world');
      await until("document.querySelector('#world-view').hidden",'scroll probe exits world');
      console.log('SCROLL_CHROME_PASS '+family+(market?' Market':' Guide')+' 10:1:10, dialogue gates, inventory identity and fresh login');
      return;
    }
    if(process.env.CQ_TRAINING_URL){
      await call('Page.navigate',{url:process.env.CQ_TRAINING_URL});
      await until("!!document.querySelector('#login-form')",'Training Ground login');
      await ev("document.querySelector('[name=login]').value="+JSON.stringify(process.env.CQ_TRAINING_LOGIN)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_TRAINING_PASSWORD));
      await click('#login-form button');
      await until("document.querySelector('#status').textContent==='Character ready to select.'",'training authentication');
      await click('#select-character');
      await until("!document.querySelector('#enter-world').hidden",'training character selected');
      await click('#enter-world');
      await until("document.querySelector('#status').textContent==='Entered Training Ground.' && !document.querySelector('#jump-target').hidden",'training entry and jump control');
      assert(await ev("document.querySelector('#world-map').dataset.playerX==='7'"),'restored jump position');
      // Entry triggers asynchronous inventory/silver refreshes which can shift layout.
      // Wait for a stable, enabled and actually hit-testable control before real CDP input.
      await until("!document.querySelector('#jump-target').disabled && !document.querySelector('#jump-target').hidden",'jump control ready');
      await call('Page.bringToFront');
      // Item refresh may move the button after the first scroll. Wait for the
      // existing refresh queue, then re-center only when the actual hit test
      // fails. Still require stable coordinates and real mouse input.
      await until("document.querySelector('#item-panel').hidden || document.querySelector('#item-panel').dataset.state==='idle'",'training item refresh idle');
      const jumpPoint=await ev("new Promise(resolve=>{const e=document.querySelector('#jump-target');e.scrollIntoView({block:'center',behavior:'instant'});let prev='',stable=0;const deadline=performance.now()+6000;function frame(){const r=e.getBoundingClientRect(),x=r.x+r.width/2,y=r.y+r.height/2,key=[r.x,r.y,r.width,r.height].join(',');const hit=!e.hidden&&!e.disabled&&r.width>0&&r.height>0&&e.contains(document.elementFromPoint(x,y));if(hit){stable=key===prev?stable+1:0;}else{stable=0;e.scrollIntoView({block:'center',behavior:'instant'});}prev=key;if(stable>=3)resolve({x,y});else if(performance.now()>=deadline)resolve(null);else requestAnimationFrame(frame);}requestAnimationFrame(frame);})");
      if(!jumpPoint) {
        const observed=await ev("JSON.stringify((()=>{const e=document.querySelector('#jump-target'),r=e.getBoundingClientRect(),h=document.elementFromPoint(r.x+r.width/2,r.y+r.height/2);return {rect:[r.x,r.y,r.width,r.height],viewport:[innerWidth,innerHeight],hit:h?.id||h?.tagName,disabled:e.disabled,hidden:e.hidden,itemState:document.querySelector('#item-panel').dataset.state};})())");
        throw Error('jump control not stable and hit-testable; observed '+observed);
      }
      await mouse(jumpPoint);
      await until("document.querySelector('#jump-target').getAttribute('aria-pressed')==='true'",'jump targeting armed');
      const landing=await ev("(()=>{const map=document.querySelector('#world-map');map.scrollIntoView({block:'center'});const r=map.getBoundingClientRect();return {x:r.x+r.width*14.5/21,y:r.y+r.height*11.5/21};})()");
      await mouse(landing);
      await until("document.querySelector('#world-map').dataset.playerX==='8' && document.querySelector('#world-map').dataset.playerY==='5' && document.querySelector('#status').textContent==='Jumped.'",'server acknowledged selected jump tile');
      await click('#leave-world');
      await until("document.querySelector('#jump-target').hidden",'jump control hidden after leaving');
      console.log('TRAINING_JUMP_CHROME_PASS');
      return;
    }
    if(process.env.CQ_STIGMA_URL){
      async function login(account){
        await call('Page.navigate',{url:process.env.CQ_STIGMA_URL});
        await until("!!document.querySelector('#login-form')",'Stigma login');
        await ev("document.querySelector('[name=login]').value="+JSON.stringify(account)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_STIGMA_PASSWORD));
        await click('#login-form button');
        await until("document.querySelector('#status').textContent==='Character ready to select.'",'Stigma authentication');
        await click('#select-character');
        await until("!document.querySelector('#enter-world').hidden",'Stigma character selected');
        await click('#enter-world');
        await until("!document.querySelector('#world-view').hidden",'Stigma world entry');
      }
      const hidden="document.querySelector('#retained-stigma').hidden";
      await login(process.env.CQ_STIGMA_UNLEARNED_LOGIN);
      assert(await ev(hidden),'Unlearned Stigma hidden');
      await click('#leave-world');
      await until("!document.querySelector('#enter-world').hidden",'Unlearned character left');
      await login(process.env.CQ_STIGMA_LOGIN);
      await until("!"+hidden+" && !document.querySelector('#retained-stigma').disabled && document.querySelector('#player-vitals').textContent==='HP 3/3'",'Stigma available');
      await click('#retained-stigma');
      await until("document.querySelector('#retained-stigma-state').textContent==='Stigma: Active' && document.querySelector('#retained-stigma').disabled",'Server Stigma active');
      await click('[data-direction=south]');
      await until("document.querySelector('#world-map').dataset.playerX==='4' && document.querySelector('#world-map').dataset.playerY==='5' && !document.querySelector('[data-direction=south]').disabled && !!document.querySelector('button[data-monster-id=\"2\"]') && !document.querySelector('button[data-monster-id=\"2\"]').disabled",'Authoritative move completed before attack');
      await click('button[data-monster-id="2"]');
      try {
        await until("document.querySelector('#combat-result').textContent==='Hit: 2 damage. HP 1/3.' && document.querySelector('#retained-stigma-state').textContent==='Stigma: Active'",'Authoritative boosted damage');
      } catch(error) {
        const observed=await ev("JSON.stringify({combat:document.querySelector('#combat-result').textContent,status:document.querySelector('#status').textContent,buff:document.querySelector('#retained-stigma-state').textContent,x:document.querySelector('#world-map').dataset.playerX,y:document.querySelector('#world-map').dataset.playerY,moveDisabled:document.querySelector('[data-direction=south]').disabled})");
        throw Error(error.message+'; observed '+observed);
      }
      await click('#leave-world');
      await until(hidden+" && document.querySelector('#retained-stigma-state').hidden",'Stigma hidden on exit');
      console.log('RETAINED_STIGMA_CHROME_PASS');
      return;
    }
    if(process.env.CQ_SHIELD_URL){
      async function login(account){
        await call('Page.navigate',{url:process.env.CQ_SHIELD_URL});
        await until("!!document.querySelector('#login-form')",'Shield login');
        await ev("document.querySelector('[name=login]').value="+JSON.stringify(account)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_SHIELD_PASSWORD));
        await click('#login-form button');
        await until("document.querySelector('#status').textContent==='Character ready to select.'",'Shield authentication');
        await click('#select-character');
        await until("!document.querySelector('#enter-world').hidden",'Shield character selected');
        await click('#enter-world');
        await until("!document.querySelector('#world-view').hidden",'Shield world entry');
      }
      const hidden="document.querySelector('#retained-shield').hidden";
      await login(process.env.CQ_SHIELD_UNLEARNED_LOGIN);
      assert(await ev(hidden),'Unlearned Shield hidden');
      await click('#leave-world');
      await until("!document.querySelector('#enter-world').hidden",'Unlearned character left');
      await login(process.env.CQ_SHIELD_LOGIN);
      await until("!"+hidden+" && !document.querySelector('#retained-shield').disabled && document.querySelector('#player-vitals').textContent==='HP 3/3'",'Shield available');
      await click('#retained-shield');
      await until("document.querySelector('#retained-shield-state').textContent==='Magic Shield: Active' && document.querySelector('#retained-shield').disabled",'Server shield active');
      await click('[data-direction=south]');
      await until("document.querySelector('#retained-shield-state').textContent==='Magic Shield: Inactive' && document.querySelector('#player-vitals').textContent==='HP 3/3'",'Hit consumed shield without HP loss');
      await click('#leave-world');
      await until(hidden+" && document.querySelector('#retained-shield-state').hidden",'Shield hidden on exit');
      console.log('RETAINED_SHIELD_CHROME_PASS');
      return;
    }
    if(process.env.CQ_CURE_URL){
      async function login(account){
        await call('Page.navigate',{url:process.env.CQ_CURE_URL});
        await until("!!document.querySelector('#login-form')",'Cure login');
        await ev("document.querySelector('[name=login]').value="+JSON.stringify(account)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_CURE_PASSWORD));
        await click('#login-form button');
        await until("document.querySelector('#status').textContent==='Character ready to select.'",'Cure authentication');
        await click('#select-character');
        await until("!document.querySelector('#enter-world').hidden",'Cure character selected');
        await click('#enter-world');
        await until("!document.querySelector('#world-view').hidden",'Cure world entry');
      }
      const hidden="document.querySelector('#retained-cure').hidden";
      await login(process.env.CQ_CURE_UNLEARNED_LOGIN);
      assert(await ev(hidden),'Unlearned Cure hidden');
      await click('#leave-world');
      await until("!document.querySelector('#enter-world').hidden",'Unlearned character left');
      await login(process.env.CQ_CURE_LOGIN);
      await until("!"+hidden+" && document.querySelector('#retained-cure').disabled && document.querySelector('#player-vitals').textContent==='HP 3/3'",'Full HP gate');
      await click('[data-direction=south]');
      await until("document.querySelector('#player-vitals').textContent==='HP 2/3' && !document.querySelector('#retained-cure').disabled",'Server damage enables Cure');
      await click('#retained-cure');
      await until("document.querySelector('#status').textContent==='Retained Cure applied.' && document.querySelector('#player-vitals').textContent==='HP 3/3' && document.querySelector('#retained-cure').disabled",'Authoritative healed HP');
      await click('#leave-world');
      await until(hidden,'Cure hidden on exit');
      console.log('RETAINED_CURE_CHROME_PASS');
      return;
    }
    if(process.env.CQ_REBORN_NPC_MODE==='1'){
      async function login(){
        await call('Page.navigate',{url:process.env.CQ_REBORN_URL});
        await until("!!document.querySelector('#login-form')",'NPC Reborn login page');
        await ev("document.querySelector('[name=login]').value="+JSON.stringify(process.env.CQ_REBORN_LOGIN)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_REBORN_PASSWORD));
        await click('#login-form button');
        await until("document.querySelector('#status').textContent==='Character ready to select.'",'NPC Reborn authentication');
        await click('#select-character');
        await until("!document.querySelector('#enter-world').hidden",'character selected');
      }
      const hidden="document.querySelector('#reborn-panel').hidden";
      await login();
      assert(await ev(hidden),'NPC mode has no selection-screen bypass');
      await click('#enter-world');
      await until("!document.querySelector('#world-view').hidden && !!document.querySelector('[data-npc-id=\\\"1\\\"]')",'world with guide');
      await click('[data-npc-id="1"]');
      await until("document.querySelector('#status').textContent.includes('NPC unavailable') && "+hidden,'far dialogue denied');
      await click('[data-direction=east]');
      await until("document.querySelector('#world-map').dataset.playerX==='5'",'approach guide');
      await click('[data-npc-id="1"]');
      await until("!"+hidden+" && document.querySelector('#reborn-status').textContent==='Reborn: 0/2 — Eligible'",'guide opens eligible Reborn');
      assert(await ev("document.querySelector('#reborn-execute').disabled && document.querySelector('#reborn-class').options.length===6"),'confirmation required');
      await click('[data-direction=west]');
      await until(hidden+" && document.querySelector('#world-map').dataset.playerX==='4'",'movement closes Reborn panel');
      await click('[data-direction=east]');
      await until("document.querySelector('#world-map').dataset.playerX==='5'",'return to guide');
      await click('[data-npc-id="1"]');
      await until("!"+hidden+" && document.querySelector('#reborn-status').textContent==='Reborn: 0/2 — Eligible'",'fresh dialogue');
      await ev("document.querySelector('#reborn-class').value='Ninja';document.querySelector('#reborn-class').dispatchEvent(new Event('change'))");
      await click('#reborn-confirm');
      await until("!document.querySelector('#reborn-execute').disabled",'confirmation enables NPC Reborn');
      await click('#reborn-execute');
      await until("document.querySelector('#character-description').textContent.includes('Ninja — Level 15 — EXP 0') && "+hidden+" && document.querySelector('#world-view').hidden && !document.querySelector('#enter-world').hidden",'reset and world exit');
      await login();
      await until("document.querySelector('#character-description').textContent.includes('Ninja — Level 15 — EXP 0') && "+hidden,'durable fresh login');
      console.log('NPC_REBORN_CHROME_PASS');
      return;
    }
    if(process.env.CQ_REBORN_URL){
      const login=async()=>{
        await call('Page.navigate',{url:process.env.CQ_REBORN_URL});
        await until("!!document.querySelector('#login-form')",'Reborn login page');
        await ev("document.querySelector('[name=login]').value="+JSON.stringify(process.env.CQ_REBORN_LOGIN)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_REBORN_PASSWORD));
        await click('#login-form button');
        await until("document.querySelector('#status').textContent==='Character ready to select.'",'Reborn authentication');
        await click('#select-character');
        await until("!document.querySelector('#reborn-panel').hidden && !document.querySelector('#reborn-refresh').disabled",'Reborn eligibility response');
      };
      const desc=part=>"document.querySelector('#character-description').textContent.includes("+JSON.stringify(part)+")";
      await login();
      await until(desc('Water Taoist — Level 110')+" && document.querySelector('#reborn-status').textContent==='Reborn: 0/2 — Eligible'",'initial authoritative eligibility');
      assert(await ev("document.querySelector('#reborn-class').options.length===6 && document.querySelector('#reborn-execute').disabled"),'six choices and confirmation required');
      await ev("document.querySelector('#reborn-class').value='Ninja';document.querySelector('#reborn-class').dispatchEvent(new Event('change'))");
      await click('#reborn-confirm');
      await until("!document.querySelector('#reborn-execute').disabled",'confirmation enables execution');
      await click('#reborn-execute');
      await until(desc('Ninja — Level 15 — EXP 0')+" && document.querySelector('#reborn-status').textContent.startsWith('Test Reborn completed') && document.querySelector('#reborn-execute').disabled",'server-confirmed reset');
      await click('#reborn-refresh');
      await until("document.querySelector('#reborn-status').textContent==='Reborn: 1/2 — Requires level 130' && document.querySelector('#reborn-execute').disabled",'repeat denied by eligibility');
      await click('#enter-world');
      await until("document.querySelector('#reborn-panel').hidden && !document.querySelector('#leave-world').hidden",'hidden in world');
      await click('#leave-world');
      await until("!document.querySelector('#reborn-panel').hidden && document.querySelector('#reborn-status').textContent==='Reborn: 1/2 — Requires level 130'",'leave refreshes eligibility');
      await login();
      await until(desc('Ninja — Level 15 — EXP 0')+" && document.querySelector('#reborn-status').textContent==='Reborn: 1/2 — Requires level 130'",'fresh login durable state');
      console.log('REBORN_CHROME_PASS confirmation, class choice, reset, world gating, reconnect');
      return;
    }
    async function clickNpc(){
      const point=await ev("(()=>{const c=document.querySelector('#world-map');c.scrollIntoView({block:'center'});const r=c.getBoundingClientRect();return {x:r.x+r.width*12.5/21,y:r.y+r.height*10.5/21};})()");
      await mouse(point);
    }
    await call('Page.navigate',{url:process.env.CQ_NPC_URL});
    await until("!!document.querySelector('#login-form')",'login page');
    await ev("document.querySelector('[name=login]').value="+JSON.stringify(process.env.CQ_NPC_LOGIN)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_NPC_PASSWORD));
    await click('#login-form button');
    await until("document.querySelector('#status').textContent==='Create your character.'",'authentication');
    assert(await ev("document.body.dataset.screen==='character' && getComputedStyle(document.querySelector('#login-form')).display==='none'"),'login hidden on character screen');
    await ev("document.querySelector('[name=name]').value="+JSON.stringify(process.env.CQ_NPC_NAME));
    await click('#create-character button');
    await until("document.querySelector('#status').textContent==='Character ready to select.'",'create');
    await click('#select-character');
    await until("!document.querySelector('#enter-world').hidden",'select');
    await click('#enter-world');
    await until("!document.querySelector('#world-view').hidden && !!document.querySelector('[data-npc-id]')",'entry and NPC');
    assert(await ev("document.body.dataset.screen==='world' && document.body.dataset.debug==='off' && getComputedStyle(document.querySelector('#login-form')).display==='none' && getComputedStyle(document.querySelector('#select-character')).display==='none' && document.querySelector('#collision-details').open"),'gameplay shell and collision-only fallback');
    await click('#debug-toggle');
    assert(await ev("document.body.dataset.debug==='on' && document.querySelector('#debug-toggle').getAttribute('aria-pressed')==='true'"),'diagnostics opt-in');
    await click('#debug-toggle');
    assert(await ev("document.body.dataset.debug==='off' && document.querySelector('#collision-details').open"),'fallback remains usable without art');
    console.log('GAMEPLAY_SHELL_CHROME_PASS login/character/world separation, debug toggle, no-art fallback');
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
    assert(await ev("document.querySelector('#inventory-items').textContent.includes('Plus +0 · Minus 0')"),'inventory upgrade readback is visible in Chrome');
    await click(itemSelector('inventory-items','equipItem'));
    await until(idle+" && "+has(itemSelector('equipment-items','unequipItem'))+" && !"+has(itemSelector('inventory-items','equipItem')),'equip exclusive same ID');
    assert(await ev("document.querySelector('#equipment-items').textContent.includes('Plus +0 · Minus 0')"),'equipment upgrade readback visible in Chrome');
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
    assert(await ev("document.querySelector('#warehouse-items').textContent.includes('Plus +0 · Minus 0')"),'warehouse upgrade readback visible in Chrome');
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
    // Second independently authenticated browser tab, same live world.
    const target=await(await fetch('http://127.0.0.1:'+port+'/json/new?about:blank',{method:'PUT'})).json();
    const b=await connectPage(target.webSocketDebuggerUrl);
    await b.call('Page.navigate',{url:process.env.CQ_NPC_URL});
    await b.until("!!document.querySelector('#login-form')",'recipient login page');
    await b.ev("document.querySelector('[name=login]').value="+JSON.stringify(process.env.CQ_TRADE_LOGIN)+";document.querySelector('[name=password]').value="+JSON.stringify(process.env.CQ_TRADE_PASSWORD));
    await b.click('#login-form button');
    await b.until("document.querySelector('#status').textContent==='Create your character.'",'recipient login');
    await b.ev("document.querySelector('[name=name]').value="+JSON.stringify(process.env.CQ_TRADE_NAME));
    await b.click('#create-character button');
    await b.until("document.querySelector('#status').textContent==='Character ready to select.'",'recipient character');
    await b.click('#select-character');
    await b.until("!document.querySelector('#enter-world').hidden",'recipient selected');
    await b.click('#enter-world');
    await b.until(idle+" && !document.querySelector('#item-panel').hidden && document.querySelector('#world-map').dataset.playerX==='4'",'recipient world entry');
    await b.click('[data-direction=west]');
    await b.until(idle+" && document.querySelector('#world-map').dataset.playerX==='3'",'recipient far from sender');
    await call('Page.bringToFront');
    const peerOption="Array.from(document.querySelector('#trade-recipient').options).find(o=>o.textContent==="+JSON.stringify(process.env.CQ_TRADE_NAME)+")";
    await until("!!("+peerOption+")",'recipient visible to sender');
    await ev("(()=>{const select=document.querySelector('#trade-recipient'); select.value=("+peerOption+").value; select.dispatchEvent(new Event('change'));})()");
    const offerButton=itemSelector('inventory-items','offerTrade');
    const cancelButton='#trade-offers button[data-item-action=cancelTrade]';
    const acceptButton='#trade-offers button[data-item-action=acceptTrade]';
    const offerRow='#trade-offers li[data-item-id="'+itemId+'"]';
    const owned=itemSelector('inventory-items','equipItem');
    const transferRevision=await revisionOf(offerButton);
    await until(idle+" && "+has(offerButton)+" && !document.querySelector("+JSON.stringify(offerButton)+").disabled",'offer enabled');
    await click(offerButton);
    await until(idle+" && document.querySelector('#item-status').textContent.includes('Trade denied') && !"+has(offerRow)+" && "+has(owned),'distant trade denied');
    assert(await revisionOf(owned)===transferRevision,'denied trade revision unchanged');
    await b.click('[data-direction=east]');
    await b.until(idle+" && document.querySelector('#world-map').dataset.playerX==='4'",'recipient nearby');
    await click(offerButton);
    await until(idle+" && "+has(cancelButton)+" && "+has(offerRow)+" && "+has(owned),'outgoing offer retains item');
    const firstOffer=await ev("document.querySelector("+JSON.stringify(offerRow)+").dataset.offerId");
    await b.click('#refresh-items');
    await b.until(idle+" && "+has(acceptButton)+" && "+has(offerRow)+" && !"+has(owned),'incoming offer before consent');
    assert(await b.ev("document.querySelector('#trade-offers').textContent.includes('Plus +0 · Minus 0')"),'trade upgrade readback visible before consent');
    assert(await b.ev("document.querySelector('#trade-offers').textContent.includes('GMTest Loot Token')"),'trade uses catalogue item name');
    await click(cancelButton);
    await until(idle+" && !"+has(offerRow)+" && "+has(owned),'sender cancels offer');
    await b.click('#refresh-items');
    await b.until(idle+" && !"+has(acceptButton)+" && !"+has(owned),'recipient reads cancellation');
    await click(offerButton);
    await until(idle+" && "+has(cancelButton)+" && "+has(offerRow),'new outgoing offer');
    assert(await ev("document.querySelector("+JSON.stringify(offerRow)+").dataset.offerId")!==firstOffer,'new offer identity');
    await b.click('#refresh-items');
    await b.until(idle+" && "+has(acceptButton)+" && "+has(offerRow)+" && !"+has(owned),'new incoming offer');
    await b.ev("document.querySelector('#trade-section').scrollIntoView({block:'center'})");
    const tradeShot=Buffer.from((await b.call('Page.captureScreenshot',{format:'png'})).data,'base64');
    assert(tradeShot.length>10000,'trade screenshot');
    await fs.writeFile(process.env.CQ_TRADE_SCREENSHOT,tradeShot,{flag:'wx'});
    await b.click(acceptButton);
    await b.until(idle+" && "+has(owned)+" && !"+has(offerRow)+" && document.querySelector('#item-status').textContent==='Trade accepted.'",'recipient accepts original item');
    assert(await b.ev("Number(document.querySelector("+JSON.stringify(owned)+").dataset.revision)")===transferRevision+1,'transfer revision');
    await click('#refresh-items');
    await until(idle+" && !"+has(owned)+" && !"+has(offerRow),'sender no longer owns item');
    await b.click('#leave-world');
    await b.until("document.querySelector('#item-panel').hidden && !document.querySelector('#trade-offers [data-item-id]')",'recipient leaves');
    await b.click('#enter-world');
    await b.until(idle+" && "+has(owned)+" && !"+has(offerRow),'recipient re-entry same ID');
    assert(await b.ev("Number(document.querySelector("+JSON.stringify(owned)+").dataset.revision)")===transferRevision+1,'durable trade revision');
    await b.click('#leave-world');
    await b.until("document.querySelector('#world-view').hidden",'recipient leaves after persistence check');
    console.log('TRADE_CHROME_PASS');
    const anyToken='#inventory-items button[data-item-action=equipItem]';
    const buy='#buy-test-token';
    const balanceIs=n=>"document.querySelector('#silver-balance').textContent==='Silver: "+n+"'";
    const deniedBuy="document.querySelector('#item-status').textContent.includes('Purchase denied')";
    await click('[data-direction=west]');
    await until(idle+" && document.querySelector('#world-map').dataset.playerX==='4'",'shop out of range');
    await click(buy);
    await until(idle+" && "+deniedBuy+" && "+balanceIs(11)+" && !"+has(anyToken),'far purchase denied');
    await click('[data-direction=east]');
    await until(idle+" && document.querySelector('#world-map').dataset.playerX==='5'",'shop nearby');
    await click(buy);
    await until(idle+" && "+has(anyToken)+" && "+balanceIs(6)+" && document.querySelector('#item-status').textContent==='Item purchased.'",'atomic purchase');
    const boughtId=await ev("document.querySelector("+JSON.stringify(anyToken)+").dataset.itemId");
    assert(boughtId!==itemId,'new purchased identity');
    await click(buy);
    await until(idle+" && "+deniedBuy+" && "+balanceIs(6)+" && "+has(anyToken),'full inventory purchase denied');
    assert(await ev("document.querySelector("+JSON.stringify(anyToken)+").dataset.itemId")===boughtId,'denial preserves purchased item');
    await click('#leave-world');
    await until("document.querySelector('#item-panel').hidden",'shop leave');
    await click('#enter-world');
    await until(idle+" && "+has(anyToken)+" && "+balanceIs(6),'durable purchase');
    assert(await ev("document.querySelector("+JSON.stringify(anyToken)+").dataset.itemId")===boughtId,'purchased identity persists');
    console.log('SHOP_CHROME_PASS');
    const sell='#inventory-items button[data-item-action=sellTestToken][data-item-id="'+boughtId+'"]';
    await until(idle+" && "+has(sell),'sale available');
    await click(sell);
    await until(idle+" && "+has(sell)+" && "+balanceIs(6)+" && document.querySelector('#item-status').textContent.includes('Sale denied')",'far sale denied');
    await click('[data-direction=east]');
    await until(idle+" && document.querySelector('#world-map').dataset.playerX==='5'",'near shop for sale');
    await click(sell);
    await until(idle+" && !"+has(anyToken)+" && !"+has(sell)+" && "+balanceIs(8)+" && document.querySelector('#item-status').textContent==='Item sold.'",'atomic sale');
    await click('#leave-world');
    await until("document.querySelector('#item-panel').hidden",'sale leave');
    await click('#enter-world');
    await until(idle+" && !"+has(anyToken)+" && !"+has(sell)+" && "+balanceIs(8),'durable sale');
    const soldGround='#ground-items [data-item-id="'+boughtId+'"]';
    await until(idle+" && !"+has(soldGround),'sold token never returns to ground');
    console.log('SALE_CHROME_PASS');
    await click('#leave-world');
    await until("document.querySelector('#world-view').hidden && document.querySelector('#npc-dialogue').hidden && !document.querySelector('[data-npc-id]')",'leave clears dialogue and target');
    assert(await ev("document.body.dataset.screen==='character' && getComputedStyle(document.querySelector('#login-form')).display==='none'"),'leave returns to selection');
    await click('#sign-out');
    await until("document.body.dataset.screen==='login' && getComputedStyle(document.querySelector('#login-form')).display!=='none' && document.querySelector('#character-panel').hidden",'sign out returns to login');
    const version=await call('Browser.getVersion');
    console.log('NPC_CHROME_PASS '+version.product+' canvas click denied/accepted, Talk, Close, movement and leave; PNG '+bytes.length+' bytes');
  }finally{
    for(const ws of sockets)ws.close();
    if(chrome&&chrome.exitCode===null){chrome.kill();await wait(500);}
    await fs.rm(profile,{recursive:true,force:true,maxRetries:3,retryDelay:200});
  }
}
main().catch(e=>{console.error(e.message);process.exitCode=2;});
