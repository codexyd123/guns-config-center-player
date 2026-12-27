'use strict';
const $=id=>document.getElementById(id);
const icons={
 export:'M12 3v12m-4-4 4 4 4-4M4 15v4a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-4',
 copy:'M9 9h11v11H9ZM5 15H4V4h11v1',
 sliders:'M4 6h7m4 0h5M4 18h4m4 0h8M4 12h12m4 0h0 M15 6a2 2 0 1 1-4 0 2 2 0 0 1 4 0M12 18a2 2 0 1 1-4 0 2 2 0 0 1 4 0M20 12a2 2 0 1 1-4 0 2 2 0 0 1 4 0',
 history:'M3 4v5h5M3.5 9a9 9 0 1 1 .2 7M12 7v5l3 2',
 refresh:'M20 4v6h-6M4 20v-6h6M4.1 9a8.5 8.5 0 0 1 15.5-.5M4.4 15.5a8.5 8.5 0 0 0 15.5-.5',
 crowd:'M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7Zm-7 9c0-4 3-6 7-6s7 2 7 6M16 4.5a3.5 3.5 0 0 1 0 6.5m2.5 3.5c2.2.8 3.5 2.7 3.5 5.5',
 bolt:'M13 2 4 14h7l-1 8 10-13h-7l1-7Z',
 case:'M4 6h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2ZM8 6V4a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2M2 12h20m-15-1v3m10-3v3',
 aim:'M20 12a8 8 0 1 1-16 0 8 8 0 1 1 16 0M12 2v5m0 10v5M2 12h5m10 0h5m-8.5 0a1.5 1.5 0 1 1-3 0 1.5 1.5 0 0 1 3 0',
 timer:'M20.5 14A8.5 8.5 0 1 1 3.5 14a8.5 8.5 0 0 1 17 0ZM10 2h4m-2 7v5l3-2m3-4 2-2',
 pulse:'M3 12h5l3-8 3 16 3-8h4',
 menu:'M3 5h18M3 12h18M3 19h18',
 close:'M5 5l14 14M19 5 5 19',
 shield:'M12 2 3.5 5v6c0 5.2 3.5 8.6 8.5 11 5-2.4 8.5-5.8 8.5-11V5L12 2ZM8 12l3 3 5-6',
 info:'M21.5 12a9.5 9.5 0 1 1-19 0 9.5 9.5 0 1 1 19 0M12 11v5m0-9v.4',
 book:'M12 5c-3-2-6-2-10-1v15c4-1 7-1 10 1 3-2 6-2 10-1V4c-4-1-7-1-10 1Zm0 0v15',
 restore:'M3 4v6h6M3.4 9a9 9 0 1 1 .6 7',
 save:'M5 3h11l5 5v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2ZM8 3v6h8V3M7 21v-8h10v8',
 check:'m4 12 5 5L20 6',
 folder:'M3 6a2 2 0 0 1 2-2h4l2.5 3H19a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2Z'
};
function icon(key){return '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+icons[key]+'"/></svg>'}
document.querySelectorAll('[data-icon]').forEach(b=>b.insertAdjacentHTML('afterbegin',icon(b.dataset.icon)));
const models={m7:'M7',akm:'AKM',hk416:'HK416',m249:'M249',combat:'Combat Master',pitviper:'Pit Viper',sandviper:'Sand Viper',g34:'G34 Combat Master',copperhead:'Copperhead',tec9:'TEC-9',spas12:'SPAS-12',mp5:'MP5',vector:'KRISS Vector',rpg7:'RPG-7'};
const lookName=id=>models[id]||t('look_'+id);
const client=crypto.randomUUID();
const modal=$('dialog');
// data: what the program reports. draft: the whole configuration being edited, one record per gun.
let data,draft,page='mg42',busy=false,working='',online=true,handler,toastTimer,sequence=0;
const copy=x=>JSON.parse(JSON.stringify(x));
const same=(a,b)=>JSON.stringify(a)===JSON.stringify(b);
const info=id=>data.catalog.find(g=>g.id===id);
const withLooks=()=>data?.catalog.some(g=>g.looks.length>1);
const isGun=()=>page!=='common'&&page!=='modes';
const dirty=()=>!!draft&&!same(draft,data.saved);
// The bullet and the spent case that come with a look. Fire has neither.
const missingRounds=new Set();
function showRound(id){
  const box=$('round'),img=box.lastChild;
  box.hidden=page==='flamethrower'||info(page).looks.length<2;
  if(id&&missingRounds.has(id)){box.firstChild.textContent=t('matchingAmmo');img.hidden=true;return}
  box.firstChild.textContent=id?t('rounds'):t('originalAmmo');img.hidden=!id;
  img.alt=id?t(page==='rocketLauncher'||page==='grenadeLauncher'?'ammoAlt':'casingsAlt',lookName(draft.guns[page].look)):'';
  if(id&&img.getAttribute('src')!=='round-'+id+'.webp')img.src='round-'+id+'.webp'
}
// All of them at the same scale.
$('round').lastChild.onload=e=>{e.target.style.width=e.target.naturalWidth*.29+'px'};
$('round').lastChild.onerror=e=>{
  const id=e.target.getAttribute('src').slice(6,-5);
  missingRounds.add(id);
  if(info(page)?.rounds[draft.guns[page]?.look]===id)showRound(id)
};
function text(tag,content,cl){const t=document.createElement(tag);t.textContent=content;if(cl)t.className=cl;return t}
// Stock and gold use typographic badges. Never request a missing game thumbnail.
const model={pistol:'P-01',pistols:'P-02',mauser:'M-03',spas:'SPAS',schmeisser:'MP',tommyGun:'TOM',ak47:'AK-47',mg42:'MG42',flamethrower:'FLM',rocketLauncher:'RPG',grenadeLauncher:'GL'};
function picture(box,id,look){
  const key=id+'-'+look;
  if(box.dataset.preview===key)return;
  box.dataset.preview=key;box.dataset.finish=look;
  function badge(){
    if(box.dataset.preview!==key)return;
    const mark=text('b',model[id]||id,'insignia');mark.setAttribute('aria-hidden','true');
    box.replaceChildren(mark)
  }
  if(look==='stock'||(id==='mg42'&&['gold','armor','don','aurora'].includes(look)))return badge();
  const p=document.createElement('img');p.alt='';p.onerror=badge;p.src=key+'.webp';box.replaceChildren(p)
}

// Card, message/setting key, min, max, step, unit key. Tooltips use key + Tip.
const gunFields=[
 ['fire','damage',.5,10,.1,'multiplier'],
 ['fire','rate',.5,5,.1,'multiplier'],
 ['fire','clip',1,200,1,'shots'],
 ['fire','pierce',0,10,1,'count'],
 ['effect','push',0,10,.5,'multiplier'],
 ['effect','heal',0,50,1,'hp']
];
const commonFields=[
 ['melee','meleeHeal',0,50,1,'hp'],
 ['time','speed',.1,.95,.01,'multiplier'],
 ['time','duration',.05,2,.01,'seconds'],
 ['time','cooldown',.1,10,.01,'seconds']
];
// Their keys carry the name of the mode, because a gun has a rate and a speed as well.
const modeFields=[
 ['horde','hordeCount',1,5,.5,'multiplier'],
 ['horde','hordeSpeed',1,2,.1,'multiplier'],
 ['horde','hordeHealth',1,10,.5,'multiplier'],
 ['horde','hordeLimit',20,60,1,'count'],
 ['streak','streakWindow',1,10,.5,'seconds'],
 ['streak','streakFast',0,50,1,'kills'],
 ['streak','streakSlow',0,50,1,'kills'],
 ['streak','streakBlast',0,50,1,'kills']
];
const fields=[...gunFields,...commonFields,...modeFields],commonKeys=commonFields.map(f=>f[1]);
const pageFields=()=>isGun()?gunFields:page==='common'?commonFields:modeFields;
// Where a setting is kept: which record, under which name.
function slot(key){
  const mode=/^(horde|streak)([A-Z])(\w+)$/.exec(key);
  return mode?[draft[mode[1]],mode[2].toLowerCase()+mode[3]]:[commonKeys.includes(key)?draft.common:draft.guns[page],key]
}
const value=key=>{const [record,name]=slot(key);return record[name]};
function paint(key,value,except){
  for(const id of [key,key+'N'])if($(id)!==except)$(id).value=value;
  const e=$(key);e.style.setProperty('--pos',(e.value-e.min)*100/(e.max-e.min)+'%')
}
for(const [card,key,min,max,step] of fields){
  const row=text('div','','param');row.id=key+'Row';
  row.innerHTML='<label for="'+key+'"></label><input type="range" id="'+key+'"><div class="num"><input type="number" inputmode="decimal" id="'+key+'N"><small></small></div>';
  $(card).append(row);
  const slider=$(key),number=$(key+'N');
  for(const el of [number,slider])Object.assign(el,{min,max,step});
  number.required=true;
  const set=(el,now)=>{const [record,name]=slot(key);record[name]=now;paint(key,now,el);sync()};
  slider.oninput=()=>set(slider,slider.valueAsNumber);
  number.oninput=()=>number.validity.valid?set(number,number.valueAsNumber):sync();
  number.onblur=()=>{if(!number.validity.valid)toast(t('rangeError',t(key),number.min,max,number.step),true);number.value=value(key);sync()};
  number.onkeydown=e=>{if(e.key==='Enter')number.blur()};
}
function localize(){
  document.documentElement.lang=language;
  for(const el of document.querySelectorAll('[data-i18n]'))el.textContent=t(el.dataset.i18n);
  for(const el of document.querySelectorAll('[data-label]'))el.setAttribute('aria-label',t(el.dataset.label));
  for(const el of document.querySelectorAll('[data-title]'))el.title=t(el.dataset.title);
  for(const button of document.querySelectorAll('.languages button'))button.setAttribute('aria-pressed',String(button.lang===language));
  for(const [,key,min,max,,unit] of fields){
    const row=$(key+'Row');
    row.title=t(key+'Tip')+' ('+min+' – '+max+')';
    row.querySelector('label').textContent=t(key);
    row.querySelector('small').textContent=t(unit);
    $(key+'N').setAttribute('aria-label',t('value',t(key)));
  }
  $('clipN').placeholder=t('unlimited');
  $('toast').hidden=true;
  if(!data){$('notice').textContent=t('checking');return}
  for(const entry of $('guns').children)entry.querySelector('.entryText b').textContent=t(entry.dataset.page);
  render()
}
// The slow-motion switch belongs with the other effects of a gun.
$('effect').append($('slowRow'));
for(const key of ['start','ammo','noReload','slow'])$(key).onclick=()=>{
  const gun=draft.guns[page];
  // The two guns without a magazine reload only once they are given one.
  if(key==='noReload'&&!info(page).clip)gun.clip=gun.clip?0:100;
  else gun[key]=!gun[key];
  if(key==='noReload')paintClip();
  if(key==='start')fixHeld();
  sync()
};
for(const mode of ['horde','streak'])$(mode+'On').onclick=()=>{draft[mode].on=!draft[mode].on;sync()};
// Every gun has its own limits. Without a magazine there is no number to show.
function paintClip(){
  const gun=draft.guns[page],{clip,clipStep:step}=info(page),disabled=gun.noReload||!gun.clip;
  for(const id of ['clip','clipN'])Object.assign($(id),{min:step,step,disabled});
  $('clipRow').classList.toggle('idle',disabled);
  $('clipRow').title=disabled?t('clipLocked'):t(page==='pistols'?'bothClips':'clipTip')+' ('+step+' – 200) '+(clip?t('originalClip',clip):t('noStockReload'));
  paint('clip',gun.clip||$('clip').max);
  if(!gun.clip)$('clipN').value=''
}
// The gun held at the start has to be one that is carried from the start.
function fixHeld(){
  const c=draft.common;
  if(draft.guns[c.held].start)return;
  const next=draft.guns[page]?.start?page:data.catalog.map(g=>g.id).reverse().find(id=>draft.guns[id].start);
  if(next){c.held=next;toast(t('heldChanged',t(next)))}
}
$('held').onchange=()=>{draft.common.held=$('held').value;sync()};

function toast(msg,bad=false){
  clearTimeout(toastTimer);$('toast').textContent=msg;$('toast').classList.toggle('bad',bad);$('toast').hidden=false;
  toastTimer=setTimeout(()=>$('toast').hidden=true,bad?6000:3200)
}
async function api(path,body){
  let r;
  try{
    const options={headers:{'X-Guns-Panel':client,'X-Guns-Language':language}};
    if(body){options.method='POST';options.headers['Content-Type']='application/json';options.body=JSON.stringify(body)}
    r=await fetch(path,options);
  }catch{online=false;sync();throw Error(t('offlineError'))}
  if(!r.ok)throw Error((await r.json().catch(()=>({}))).error||t('requestError'));
  online=true;
  return r.status===204?null:r.json()
}
// Keep unsaved edits unless they were just written.
function receive(state,written=false){
  const keep=!written&&draft&&dirty();
  data=state;if(!keep)draft=copy(data.saved);
  if(!$('guns').childElementCount)buildList();
  render()
}
function buildList(){
  for(const g of data.catalog){
    const b=text('button','','entry');b.dataset.page=g.id;
    const art=text('span','','thumb');
    const label=text('span','','entryText');label.append(text('b',t(g.id)),text('small',''));
    b.append(art,label,text('i',''));b.onclick=()=>open(g.id);
    $('guns').append(b)
  }
  for(const id of ['common','modes'])$(id).onclick=()=>open(id)
}
function open(id){page=id;menu(false);render();window.scrollTo(0,0)}
function render(){
  $('gunPage').hidden=!isGun();$('commonPage').hidden=page!=='common';$('modesPage').hidden=page!=='modes';$('actions').hidden=false;
  for(const [,key] of pageFields())paint(key,value(key));
  if(isGun()){
    const g=info(page),box=$('looks');
    $('gunName').textContent=t(page);
    for(const key of ['pierceRow','slowRow'])$(key).hidden=!g.bullet;
    $('effectNote').hidden=g.bullet;
    $('ammo').disabled=page==='pistol';
    paintClip();
    $('lookNote').textContent=page==='pistol'||page==='pistols'?t('sharedSkin'):'';
    $('lookCard').hidden=g.looks.length<2;
    box.replaceChildren(...(g.looks.length>1?g.looks:[]).map(look=>{
      const b=text('button','','look');b.dataset.look=look;
      const art=text('span','','lookArt');picture(art,page,look);
      b.append(art,text('span',lookName(look)));
      b.onclick=()=>{for(const id of page==='pistol'||page==='pistols'?['pistol','pistols']:[page])draft.guns[id].look=look;sync()};
      return b
    }))
  }else if(page==='common'){
    const rows=$('rows');rows.replaceChildren();
    for(const line of data.log){const [date,to]=line.split(',');const row=text('div','','logRow');row.append(text('time',date.slice(0,19)),text('b',to==='原版'?t('stock'):to==='新版'||to==='自定义'?t('custom'):to));rows.append(row)}
    if(!data.log.length)rows.append(text('p',t('emptyLog'),'empty'))
  }
  sync()
}
const invalid=()=>pageFields().some(([,key])=>!$(key+'N').validity.valid)||draft.common.cooldown<draft.common.duration;
const perSecond=n=>String(Math.round(n*10)/10);
function sync(){
  if(!draft)return;
  const changed=dirty(),bad=invalid(),slowed=data.catalog.some(g=>draft.guns[g.id].slow),current=data.installed;
  for(const b of document.querySelectorAll('.entry')){
    const id=b.dataset.page,on=id===page;
    b.classList.toggle('selected',on);b.setAttribute('aria-current',String(on));
    if(id==='common'){b.classList.toggle('changed',!same(draft.common,data.saved.common));continue}
    if(id==='modes'){b.classList.toggle('changed',!same([draft.horde,draft.streak],[data.saved.horde,data.saved.streak]));continue}
    const gun=draft.guns[id];
    picture(b.querySelector('.thumb'),id,gun.look);
    b.querySelector('small').textContent=t('stats',gun.damage,gun.rate);
    b.classList.toggle('changed',!same(gun,data.saved.guns[id]))
  }
  $('modesInfo').textContent=[draft.horde.on&&t('hordeActive',draft.horde.count),draft.streak.on&&t('streakActive')].filter(Boolean).join(' · ')||t('modesOff');
  if(isGun()){
    const gun=draft.guns[page],stock=60/info(page).ticks;
    for(const key of ['start','ammo','slow'])$(key).setAttribute('aria-checked',String(gun[key]));
    const fed=gun.noReload||!gun.clip;
    $('noReload').setAttribute('aria-checked',String(fed));
    $('ammoHint').textContent=page==='pistol'?t('ammoStock'):gun.ammo?t('ammoOn'):t('ammoOff');
    $('noReloadHint').textContent=!gun.clip?t('neverReload'):!fed?t(page==='pistols'?'reloadBoth':gun.clip===1?'reloadOne':'reloadAfter',gun.clip):t(gun.ammo?'fullAuto':'useAmmo');
    picture($('art'),page,gun.look);
    $('artName').textContent=info(page).looks.length>1?lookName(gun.look):t('offline');showRound(info(page).rounds[gun.look]);
    const capacity=info(page).clip;
    $('gunInfo').textContent=t(gun.rate===1?'rateStock':'rateCustom',perSecond(stock*gun.rate),perSecond(stock))
      +t(!capacity?'stockFeed':capacity===1?'singleShot':'magSize',capacity);
    for(const b of $('looks').children)b.setAttribute('aria-pressed',String(b.dataset.look===gun.look));
    $('startHint').textContent=!gun.start?t('unlockLater'):draft.common.held===page?t('inHand'):t('carried')
  }else if(page==='modes'){
    for(const mode of ['horde','streak'])$(mode+'On').setAttribute('aria-checked',String(draft[mode].on));
    for(const [mode,key] of modeFields)$(key+'Row').classList.toggle('idle',!draft[mode].on)
  }else{
    const carried=data.catalog.filter(g=>draft.guns[g.id].start),held=$('held');
    held.replaceChildren(...(carried.length?carried:[{id:''}]).map(g=>{const o=text('option',t(g.id||'noneHeld'));o.value=g.id;return o}));
    held.disabled=!carried.length;if(carried.length)held.value=draft.common.held;
    $('time').classList.toggle('idle',!slowed);
    $('timeNote').textContent=slowed?t('perGun'):t('slowOff');
    $('timeError').hidden=draft.common.cooldown>=draft.common.duration
  }
  // Version switch and footer
  for(const b of document.querySelectorAll('[data-version]')){
    const on=b.dataset.version===current;
    b.setAttribute('aria-pressed',String(on));
    b.disabled=!online||busy||on||data.running||!['stock','new','old'].includes(current)||(b.dataset.version==='new'&&bad)
  }
  const done=current==='new'&&data.synced&&!changed;
  $('status').textContent=working||{stock:t('originalFound'),new:done?t('active'):t('pending'),old:t('old'),none:t('missing'),unknown:t('unknown')}[current];
  $('status').className=done||current==='stock'?'good':'';
  $('dirty').textContent=bad?t('invalid'):changed?t('dirty'):'';
  $('save').disabled=!online||busy||bad||!changed;
  $('apply').disabled=!online||busy||bad||done||data.running||!['stock','new','old'].includes(current);
  $('apply').innerHTML=icon('check')+(busy&&working?working:done?t('applied'):t('apply'));
  $('reset').disabled=busy||[draft,data.default].map(c=>JSON.stringify(isGun()?c.guns[page]:page==='common'?c.common:[c.horde,c.streak])).every((c,_,both)=>c===both[0]);
  $('reset').lastChild.textContent=isGun()?t('resetGun'):t('reset');
  $('all').lastChild.textContent=t(isGun()?'copyAll':'resetAll');
  for(const id of ['reset','all'])$(id).title=$(id).lastChild.textContent;
  $('all').disabled=busy;$('refresh').disabled=$('export').disabled=$('gamePath').disabled=busy;
  $('test').hidden=!data.test;
  $('gamePath').lastElementChild.textContent=data.game||t('selectGame');$('gamePath').title=data.game||'';$('gamePath').classList.toggle('lost',!data.game);
  const parts=[];
  if(!online)parts.push(t('offlineError'));
  if(!data.game)parts.push(t('noGame'));
  if(data.running)parts.push(t('running'));
  if(data.warning)parts.push(data.warning);
  if(data.configIssue)parts.push(data.configIssue);
  if(current==='old')parts.push(t('oldNotice'));
  const first=!parts.length&&current==='stock'&&!data.log.length;
  if(first)parts.push(t('first'));
  $('notice').classList.toggle('tip',first);
  $('notice').replaceChildren(parts.join('  '));$('notice').hidden=!parts.length;
  if((!data.game||current==='unknown')&&online){const b=text('button',data.game?t('changeGame'):t('selectGame'));b.onclick=locate;b.disabled=busy;$('notice').append(b)}
}
function menu(on){document.body.classList.toggle('open',on);$('screen').hidden=!on}
$('menu').onclick=()=>menu(true);$('railClose').onclick=$('screen').onclick=()=>menu(false);
window.addEventListener('keydown',e=>{if(e.key==='Escape'&&!modal.open)menu(false)});

async function run(label,work){
  if(busy)return;
  busy=true;working=label;sequence++;languageButtons(true);sync();
  try{await work()}
  catch(err){toast(err.message,true);try{receive(await api('state'))}catch{}}
  finally{busy=false;working='';languageButtons(false);sync()}
}
const install=version=>run(t('writing'),async()=>{
  const r=await api('apply',version==='new'?{version,config:draft}:{version});
  receive(r.state,version==='new');
  toast(version==='new'?t('installed'):t('restored'))
});
const locate=()=>run(t('choosing'),async()=>{
  const r=await api('locate',{});receive(r.state);
  if(r.changed)toast(r.state.warning||t('connected'),!!r.state.warning)
});
$('apply').onclick=()=>data.installed==='new'?install('new'):confirmNew();
function confirmNew(){ask(t('confirmApply'),t('apply'),()=>install('new'),[
  data.game,
  t(withLooks()?'applyBody':'applyBasic'),
  t('backup')
])}
$('toNew').onclick=confirmNew;
$('toStock').onclick=()=>ask(t('confirmRestore'),t('restore'),()=>install('stock'),[data.game,t(withLooks()?'restoreBody':'restoreBasic'),t('keepUnlocks')]);
$('save').onclick=()=>run(t('saving'),async()=>{const r=await api('save',draft);receive(r.state,true);toast(t('saved'))});
$('export').onclick=()=>run(t('packing'),async()=>{
  if(dirty())receive((await api('save',draft)).state,true);
  const r=await api('export',{});
  ask(t('exported'),t('gotIt'),null,[t('exportBody'),r.file])
});
$('reset').onclick=()=>{
  if(page==='common'){draft.common=copy(data.default.common);fixHeld()}
  else if(page==='modes')for(const mode of ['horde','streak'])draft[mode]=copy(data.default[mode]);
  else{
    const look=data.default.guns[page].look;draft.guns[page]=copy(data.default.guns[page]);
    if(page==='pistol'||page==='pistols')draft.guns.pistol.look=draft.guns.pistols.look=look;
    fixHeld()
  }
  render()
};
$('all').onclick=()=>{
  if(!isGun())return ask(t('resetAll'),t('reset'),()=>{draft=copy(data.default);render()},[t('resetBody')]);
  ask(t('copy'),t('copyValues'),()=>{
    const from=draft.guns[page];
    for(const g of data.catalog)if(g.id!==page)draft.guns[g.id]={...from,look:draft.guns[g.id].look,ammo:from.ammo||g.id==='pistol',
      pierce:!g.bullet?0:info(page).bullet?from.pierce:draft.guns[g.id].pierce,slow:g.bullet&&(info(page).bullet?from.slow:draft.guns[g.id].slow),
      noReload:!!g.clip&&(info(page).clip?from.noReload:draft.guns[g.id].noReload),
      // A rocket launcher and a rifle do not hold the same. Only a gun that never reloads passes that on.
      clip:!g.clip&&from.noReload?0:draft.guns[g.id].clip};
    fixHeld();render();toast(t('copied'))
  },[t(withLooks()?'copyBody':'copyBasic',t(page))])
};
function ask(name,ok,fn,paras){
  handler=fn;$('modalTitle').textContent=name;$('confirm').textContent=ok;$('cancel').hidden=!fn;
  $('modalBody').replaceChildren(...paras.map(p=>text('p',p)));
  if(!modal.open)modal.showModal()
}
$('close').onclick=$('cancel').onclick=()=>modal.close();
modal.onclick=e=>{if(e.target===modal){const b=modal.getBoundingClientRect();if(e.clientX<b.left||e.clientX>b.right||e.clientY<b.top||e.clientY>b.bottom)modal.close()}};
$('confirm').onclick=()=>{modal.close();handler?.()};
async function refresh(){
  if(busy)return;
  const mine=++sequence;
  try{const state=await api('state');if(mine!==sequence||busy)return;receive(state)}
  catch(err){if(!data)$('notice').textContent=t('readError');toast(err.message,true)}
}
$('refresh').onclick=()=>run(t('scanning'),async()=>{
  const state=await api('rescan',{});receive(state);
  toast(state.warning||(state.game?t('refreshed'):t('selectManually')),!!state.warning||!state.game)
});
$('gamePath').onclick=()=>ask(t('location'),data?.game?t('otherFolder'):t('folder'),locate,[data?.game||t('noInstallation'),t('folderBody')]);
$('guide').onclick=()=>ask(t('guide'),t('gotIt'),null,[
 t('guideGame'),
 t('guideLanguage'),
 t('guidePath'),
 t('guideSetup'),
 t('guideRestore'),
 t('guideClip'),
 ...(withLooks()?[t('guideLooks')]:[]),
 t('guideStart'),
 t('guideExport')
]);
window.addEventListener('beforeunload',e=>{if(busy||(draft&&dirty())){e.preventDefault();e.returnValue=''}});
window.addEventListener('pagehide',()=>navigator.sendBeacon('leave?client='+client,'1'));
window.addEventListener('focus',()=>{if(data&&!busy&&!modal.open&&!document.activeElement?.matches('input'))refresh()});
setInterval(()=>api('ping').catch(()=>{}),30000);
// Only a language choice is persisted here. A dirty draft stays in memory.
// The app uses a new loopback port each launch, so browser storage would not persist.
const languages=document.querySelectorAll('.languages button');
function languageButtons(disabled){for(const b of languages)b.disabled=disabled}
for(const b of languages)b.onclick=async()=>{
  if(busy)return;
  languageButtons(true);
  language=b.lang;
  sequence++;
  localize();
  try{
    // Server warnings are returned in the language of the request.
    if(!data||data.warning||data.configIssue)await refresh();
    await api('language',{language})
  }catch{toast(t(online?'languageError':'offlineError'),true)}
  finally{languageButtons(busy)}
};
async function startPanel(){
  try{
    const pref=await api('language');
    if(pref.language==='en'||pref.language==='zh-CN')language=pref.language
  }catch{ /* Keep the browser default if preferences are unavailable. */ }
  localize();
  await refresh();
  languageButtons(busy)
}
startPanel();
