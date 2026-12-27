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
const lookNames={stock:'原版外观',desert:'荒漠特勤',m7:'M7',akm:'AKM',ak12g:'AK-12 军绿',ak12:'AK-12 全黑',hk416:'HK416',m249:'M249',m134:'M134 加特林',deagle:'沙漠之鹰',combat:'Combat Master',pitviper:'Pit Viper',sandviper:'Sand Viper',g34:'G34 Combat Master',copperhead:'Copperhead',tec9:'TEC-9',spas12:'SPAS-12',mp5:'MP5',vector:'KRISS Vector',m2:'M2 火焰喷射器',rpg7:'RPG-7',m32:'M32 转轮榴弹',armor:'黑金重装',don:'复古教父',aurora:'极光未来',gold:'黄金典藏'};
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
  if(id&&missingRounds.has(id)){box.firstChild.textContent='专属子弹';img.hidden=true;return}
  box.firstChild.textContent=id?'子弹':'原版子弹';img.hidden=!id;
  img.alt=id?lookNames[draft.guns[page].look]+' 的子弹'+(page==='rocketLauncher'||page==='grenadeLauncher'?'':'和弹壳'):'';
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

// card, key, name, min, max, step, unit, tip
const gunFields=[
 ['fire','damage','伤害',.5,10,.1,'×','这把枪的伤害倍率，1 为原版'],
 ['fire','rate','射速',.5,5,.1,'×','这把枪的射速倍率，1 为原版'],
 ['fire','clip','弹夹',1,200,1,'发','打完这么多发要换一次弹'],
 ['fire','pierce','穿透',0,10,1,'个','子弹能穿过几个目标，0 为原版规则，不能穿墙'],
 ['effect','push','击退',0,10,.5,'×','击退速度倍率，1 为原版，0 为关闭。实际距离受敌人抗性影响'],
 ['effect','heal','击杀回血',0,50,1,'点','用这把枪每击杀一名敌人恢复的生命，0 为关闭']
];
const commonFields=[
 ['melee','meleeHeal','近战击杀回血',0,50,1,'点','近战和其他方式击杀恢复的生命，0 为关闭'],
 ['time','speed','播放速度',.1,.95,.01,'×','数值越小，画面越慢'],
 ['time','duration','持续时长',.05,2,.01,'秒','每次慢动作持续的真实时间'],
 ['time','cooldown','触发间隔',.1,10,.01,'秒','两次慢动作开始之间的最短时间']
];
// Their keys carry the name of the mode, because a gun has a rate and a speed as well.
const modeFields=[
 ['horde','hordeCount','敌人数量',1,5,.5,'×','总共来多少敌人，1 为原版数量'],
 ['horde','hordeSpeed','敌人速度',1,2,.1,'×','敌人跑多快，1 为原版'],
 ['horde','hordeHealth','敌人血量',1,10,.5,'×','敌人有多耐打，1 为原版'],
 ['horde','hordeLimit','同屏上限',20,60,1,'个','同时活着的敌人最多有多少，原版为 28。到了上限，后面的会排队等着进来'],
 ['streak','streakWindow','连杀间隔',1,10,.5,'秒','隔这么久没有下一次击杀，连杀就断'],
 ['streak','streakFast','射速加快',0,50,1,'杀','连杀到这么多，所有枪的射速变成 1.5 倍，直到连杀中断。0 为关闭'],
 ['streak','streakSlow','慢动作',0,50,1,'杀','每满这么多杀，来一次 1.2 秒的慢动作。0 为关闭'],
 ['streak','streakBlast','身边爆炸',0,50,1,'杀','每满这么多杀，身边炸一圈，威力和炸药一样。0 为关闭']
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
for(const [card,key,name,min,max,step,unit,tip] of fields){
  const row=text('div','','param');row.id=key+'Row';row.title=tip+'（'+min+' – '+max+'）';
  row.innerHTML='<label for="'+key+'">'+name+'</label><input type="range" id="'+key+'"><div class="num"><input type="number" inputmode="decimal" id="'+key+'N" aria-label="'+name+'数值"><small>'+unit+'</small></div>';
  $(card).append(row);
  const slider=$(key),number=$(key+'N');
  for(const el of [number,slider])Object.assign(el,{min,max,step});
  number.required=true;
  const set=(el,now)=>{const [record,name]=slot(key);record[name]=now;paint(key,now,el);sync()};
  slider.oninput=()=>set(slider,slider.valueAsNumber);
  number.oninput=()=>number.validity.valid?set(number,number.valueAsNumber):sync();
  number.onblur=()=>{if(!number.validity.valid)toast(name+'应在 '+number.min+' 到 '+max+' 之间，每次可调 '+number.step+'。已恢复原值。',true);number.value=value(key);sync()};
  number.onkeydown=e=>{if(e.key==='Enter')number.blur()};
}
$('clipN').placeholder='不限';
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
  $('clipRow').title=disabled?'关闭「免换弹」后可以调':(page==='pistols'?'两把一共':'')+'打完这么多发要换一次弹（'+step+' – 200），'+(clip?'原版为 '+clip+' 发':'原版不用换弹');
  paint('clip',gun.clip||$('clip').max);
  if(!gun.clip)$('clipN').value=''
}
// The gun held at the start has to be one that is carried from the start.
function fixHeld(){
  const c=draft.common;
  if(draft.guns[c.held].start)return;
  const next=draft.guns[page]?.start?page:data.catalog.map(g=>g.id).reverse().find(id=>draft.guns[id].start);
  if(next){c.held=next;toast('开局手持已改为'+info(next).name+'。')}
}
$('held').onchange=()=>{draft.common.held=$('held').value;sync()};

function toast(msg,bad=false){
  clearTimeout(toastTimer);$('toast').textContent=msg;$('toast').classList.toggle('bad',bad);$('toast').hidden=false;
  toastTimer=setTimeout(()=>$('toast').hidden=true,bad?6000:3200)
}
async function api(path,body){
  let r;
  try{
    const options={headers:{'X-Guns-Panel':client}};
    if(body){options.method='POST';options.headers['Content-Type']='application/json';options.body=JSON.stringify(body)}
    r=await fetch(path,options);
  }catch{online=false;sync();throw Error('本地连接已断开，请重新打开配置中心。')}
  if(!r.ok)throw Error((await r.json().catch(()=>({}))).error||'请求未完成，请重新打开配置中心。');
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
    const label=text('span','','entryText');label.append(text('b',g.name),text('small',''));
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
    $('gunName').textContent=g.name;
    for(const key of ['pierceRow','slowRow'])$(key).hidden=!g.bullet;
    $('effectNote').hidden=g.bullet;
    $('ammo').disabled=page==='pistol';
    paintClip();
    $('lookNote').textContent=page==='pistol'||page==='pistols'?'单手枪和双枪共用一套外观，会一起更换。':'';
    $('lookCard').hidden=g.looks.length<2;
    box.replaceChildren(...(g.looks.length>1?g.looks:[]).map(look=>{
      const b=text('button','','look');b.dataset.look=look;
      const art=text('span','','lookArt');picture(art,page,look);
      b.append(art,text('span',lookNames[look]));
      b.onclick=()=>{for(const id of page==='pistol'||page==='pistols'?['pistol','pistols']:[page])draft.guns[id].look=look;sync()};
      return b
    }))
  }else if(page==='common'){
    const rows=$('rows');rows.replaceChildren();
    for(const line of data.log){const [date,to]=line.split(',');const row=text('div','','logRow');row.append(text('time',date.slice(0,19)),text('b',to==='新版'?'自定义':to));rows.append(row)}
    if(!data.log.length)rows.append(text('p','切换版本后会显示在这里。','empty'))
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
    b.querySelector('small').textContent='伤害 '+gun.damage+'×　射速 '+gun.rate+'×';
    b.classList.toggle('changed',!same(gun,data.saved.guns[id]))
  }
  $('modesInfo').textContent=[draft.horde.on&&'尸潮 '+draft.horde.count+'×',draft.streak.on&&'连杀已打开'].filter(Boolean).join('　')||'尸潮、连杀';
  if(isGun()){
    const gun=draft.guns[page],stock=60/info(page).ticks;
    for(const key of ['start','ammo','slow'])$(key).setAttribute('aria-checked',String(gun[key]));
    const fed=gun.noReload||!gun.clip;
    $('noReload').setAttribute('aria-checked',String(fed));
    $('ammoHint').textContent=page==='pistol'?'原版就是无限':gun.ammo?'备用弹药打不完':'弹药有限，打完要去捡';
    $('noReloadHint').textContent=!gun.clip?'原版就不用换弹':!fed?(page==='pistols'?'两把一共':'')+'打完 '+gun.clip+' 发要换弹':gun.ammo?'不用换弹，可以一直打':'不用换弹，弹药照常消耗';
    picture($('art'),page,gun.look);
    $('artName').textContent=info(page).looks.length>1?lookNames[gun.look]:'离线单人战役';showRound(info(page).rounds[gun.look]);
    $('gunInfo').textContent='最快每秒 '+perSecond(stock*gun.rate)+' 次攻击'+(gun.rate===1?'，与原版相同。':'，原版 '+perSecond(stock)+' 次。')+(info(page).clip?'原版弹夹 '+info(page).clip+' 发。':'原版不用换弹。');
    for(const b of $('looks').children)b.setAttribute('aria-pressed',String(b.dataset.look===gun.look));
    $('startHint').textContent=!gun.start?'按原版流程获得':draft.common.held===page?'开局时拿在手上':'新游戏开始就有'
  }else if(page==='modes'){
    for(const mode of ['horde','streak'])$(mode+'On').setAttribute('aria-checked',String(draft[mode].on));
    for(const [mode,key] of modeFields)$(key+'Row').classList.toggle('idle',!draft[mode].on)
  }else{
    const carried=data.catalog.filter(g=>draft.guns[g.id].start),held=$('held');
    held.replaceChildren(...(carried.length?carried:[{id:'',name:'没有开局携带的枪'}]).map(g=>{const o=text('option',g.name);o.value=g.id;return o}));
    held.disabled=!carried.length;if(carried.length)held.value=draft.common.held;
    $('time').classList.toggle('idle',!slowed);
    $('timeNote').textContent=slowed?'在每把枪的页面里单独开关。':'所有枪都关闭了慢动作。';
    $('timeError').hidden=draft.common.cooldown>=draft.common.duration
  }
  // Version switch and footer
  for(const b of document.querySelectorAll('[data-version]')){
    const on=b.dataset.version===current;
    b.setAttribute('aria-pressed',String(on));
    b.disabled=!online||busy||on||data.running||!['stock','new','old'].includes(current)||(b.dataset.version==='new'&&bad)
  }
  const done=current==='new'&&data.synced&&!changed;
  $('status').textContent=working||{stock:'已识别原版游戏',new:done?'自定义配置已生效':'自定义配置有改动待应用',old:'游戏里是旧版配置',none:'未找到游戏',unknown:'无法识别游戏文件'}[current];
  $('status').className=done||current==='stock'?'good':'';
  $('dirty').textContent=bad?'请检查数值范围':changed?'有未保存的修改':'';
  $('save').disabled=!online||busy||bad||!changed;
  $('apply').disabled=!online||busy||bad||done||data.running||!['stock','new','old'].includes(current);
  $('apply').innerHTML=icon('check')+(busy&&working?working:done?'已应用':'应用配置');
  $('reset').disabled=busy||[draft,data.default].map(c=>JSON.stringify(isGun()?c.guns[page]:page==='common'?c.common:[c.horde,c.streak])).every((c,_,both)=>c===both[0]);
  $('reset').lastChild.textContent=isGun()?'这把枪恢复默认':'恢复默认';
  $('all').lastChild.textContent=isGun()?'数值用到全部枪':'全部枪恢复默认';
  $('all').disabled=busy;$('refresh').disabled=$('export').disabled=$('gamePath').disabled=busy;
  $('test').hidden=!data.test;
  $('gamePath').lastElementChild.textContent=data.game||'选择游戏文件夹';$('gamePath').title=data.game||'';$('gamePath').classList.toggle('lost',!data.game);
  const parts=[];
  if(!online)parts.push('本地连接已断开，请重新打开配置中心。');
  if(!data.game)parts.push('未找到《枪，血，意大利黑手党 2》。请先从 Steam 安装游戏，再点右上角刷新，或选择 ggc2.exe 所在的文件夹。');
  if(data.running)parts.push('游戏正在运行。可以先保存，退出游戏后点右上角刷新再应用。');
  if(data.warning)parts.push(data.warning);
  if(data.configIssue)parts.push(data.configIssue);
  if(current==='old')parts.push('检测到旧版配置，确认游戏目录无误后可应用当前配置。');
  const first=!parts.length&&current==='stock'&&!data.log.length;
  if(first)parts.push('已找到游戏。点「应用配置」前不会改动游戏。首次应用会在游戏目录备份原版程序，点「原版」可还原。');
  $('notice').classList.toggle('tip',first);
  $('notice').replaceChildren(parts.join('  '));$('notice').hidden=!parts.length;
  if((!data.game||current==='unknown')&&online){const b=text('button',data.game?'更换游戏目录':'选择游戏文件夹');b.onclick=locate;b.disabled=busy;$('notice').append(b)}
}
function menu(on){document.body.classList.toggle('open',on);$('screen').hidden=!on}
$('menu').onclick=()=>menu(true);$('railClose').onclick=$('screen').onclick=()=>menu(false);
window.addEventListener('keydown',e=>{if(e.key==='Escape'&&!modal.open)menu(false)});

async function run(label,work){
  if(busy)return;
  busy=true;working=label;sequence++;sync();
  try{await work()}
  catch(err){toast(err.message,true);try{receive(await api('state'))}catch{}}
  finally{busy=false;working='';sync()}
}
const install=version=>run('正在写入…',async()=>{
  const r=await api('apply',version==='new'?{version,config:draft}:{version});
  receive(r.state,version==='new');
  toast(version==='new'?'配置已应用，可以从 Steam 启动单人战役。':'已还原成原版。')
});
const locate=()=>run('正在选择…',async()=>{
  const r=await api('locate',{});receive(r.state);
  if(r.changed)toast(r.state.warning||'已连接游戏。',!!r.state.warning)
});
$('apply').onclick=()=>data.installed==='new'?install('new'):confirmNew();
function confirmNew(){ask('应用到离线单人战役','应用配置',()=>install('new'),[
  data.game,
  '请先退出游戏。将写入全部枪械参数'+(withLooks()?'、外观':'')+'和玩法设置，不会改动存档。',
  '首次应用会在游戏目录备份原版程序。请保留备份，以便点「原版」还原。'
])}
$('toNew').onclick=confirmNew;
$('toStock').onclick=()=>ask('还原成原版','还原原版',()=>install('stock'),[data.game,'请先退出游戏。将还原游戏程序'+(withLooks()?'和枪械外观':'')+'。你的自定义配置会保留，以后可再次应用。','存档里已经解锁的枪不会收回。']);
$('save').onclick=()=>run('正在保存…',async()=>{const r=await api('save',draft);receive(r.state,true);toast('配置已保存，应用后在游戏里生效。')});
$('export').onclick=()=>run('正在打包…',async()=>{
  if(dirty())receive((await api('save',draft)).state,true);
  const r=await api('export',{});
  ask('便携包已生成','知道了',null,['在装有 Steam 版游戏的电脑上完整解压，双击 GunsPlayer.exe，确认识别的游戏目录后点「应用配置」。',r.file])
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
  if(!isGun())return ask('全部恢复默认','恢复默认',()=>{draft=copy(data.default);render()},['11 把枪、通用设置和玩法都会回到玩家版的默认数值。应用之前，游戏不会改变。']);
  ask('用到全部枪','复制数值',()=>{
    const from=draft.guns[page];
    for(const g of data.catalog)if(g.id!==page)draft.guns[g.id]={...from,look:draft.guns[g.id].look,ammo:from.ammo||g.id==='pistol',
      pierce:!g.bullet?0:info(page).bullet?from.pierce:draft.guns[g.id].pierce,slow:g.bullet&&(info(page).bullet?from.slow:draft.guns[g.id].slow),
      noReload:!!g.clip&&(info(page).clip?from.noReload:draft.guns[g.id].noReload),
      // A rocket launcher and a rifle do not hold the same. Only a gun that never reloads passes that on.
      clip:!g.clip&&from.noReload?0:draft.guns[g.id].clip};
    fixHeld();render();toast('已复制到其他 10 把枪，应用后生效。')
  },['把「'+info(page).name+'」的数值复制到其他 10 把枪，'+(withLooks()?'外观和':'')+'弹夹数量不变。应用之前，游戏不会改变。'])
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
  catch(err){if(!data)$('notice').textContent='读取状态失败，请点右上角刷新，或重新打开配置中心。';toast(err.message,true)}
}
$('refresh').onclick=()=>run('正在检查…',async()=>{
  const state=await api('rescan',{});receive(state);
  toast(state.warning||(state.game?'游戏状态已刷新。':'未找到游戏，请手动选择游戏文件夹。'),!!state.warning||!state.game)
});
$('gamePath').onclick=()=>ask('游戏位置',data?.game?'选择其他文件夹':'选择文件夹',locate,[data?.game||'没有在这台电脑上找到游戏。','请选择 ggc2.exe 所在的文件夹。Steam 版可以在游戏库里右键游戏，点「管理」→「浏览本地文件」查看位置。']);
$('guide').onclick=()=>ask('使用说明','知道了',null,[
 '适用于 Windows 上的 Steam 版《枪，血，意大利黑手党 2》，仅供离线单人战役使用。',
 '打开后自动查找游戏。左下角可核对目录，没找到时请选择 ggc2.exe 所在的文件夹。',
 '左边选一把枪调参数，或在「玩法」中设置尸潮和连杀。保存只记录配置，退出游戏后点「应用配置」才会写入游戏。',
 '首次应用会在游戏目录备份原版程序。请保留备份。退出游戏后点「原版」即可还原，配置会保留。',
 '「弹夹」决定打完多少发换弹。机枪和喷火器原版不用换弹，关掉「免换弹」就能给它们设弹夹。',
 ...(withLooks()?['原版和部分机枪外观以型号标记展示。外观会影响所有模式的画面，联机前请先还原。']:[]),
 '开局携带从新游戏或首关仓库起点发放。继续旧存档时，沿用存档里已有的枪。',
 '「导出便携包」会带上当前配置。另一台电脑也需要安装游戏。'
]);
window.addEventListener('beforeunload',e=>{if(busy||(draft&&dirty())){e.preventDefault();e.returnValue=''}});
window.addEventListener('pagehide',()=>navigator.sendBeacon('leave?client='+client,'1'));
window.addEventListener('focus',()=>{if(data&&!busy&&!modal.open&&!document.activeElement?.matches('input'))refresh()});
setInterval(()=>api('ping').catch(()=>{}),30000);
refresh();
