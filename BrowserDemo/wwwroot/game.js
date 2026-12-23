'use strict';
(()=>{
const $=id=>document.getElementById(id),names=['Cây Gai','Nấm Băng','Hoa Sinh Khí','Quả Nổ','Cây Độc'],sprites=['thorn','frost','bloom','bomb','poison'],cost=[50,80,100,120,110],up=[[60,90],[80,120],[100,150],[100,150],[100,140]],skillNames=['Mưa Rừng','Rễ Đại Ngàn','Sức Mạnh Cổ Thụ'],skillCost=[30,40,80],enemySprites=['enemy_scout','enemy_lumber','enemy_drone','enemy_bulldozer','enemy_jammer','enemy_heavy','enemy_toxic','enemy_fire','enemy_titan'];
const SAVE_KEY='eco-guardian-browser-v1',BAK_KEY='eco-guardian-browser-v1-bak';
const enemyNames=['Trinh Sát','Máy Cưa Gỗ','Drone Tốc Độ','Xe Ủi Giáp','Máy Gây Nhiễu','Cơ Giới Hạng Nặng','Bồn Độc Hóa Chất','Xe Phóng Hỏa','Titan Lumber-X'];
const enemyTags=['Nhẹ','Trung bình','Nhanh','Giáp 30%','Gây nhiễu','Mini-Boss','Boss Màn 2','Boss Màn 3','Đại Boss'];
const enemyTips=['Cây Gai cấp 2–3 (nhánh Bắn Chùm).','Cây Gai + Nấm Băng ở khúc cua.','Nấm Băng làm chậm + Quả Nổ.','Cây Độc (bỏ qua giáp) hoặc Gai Xuyên Giáp.','Dứt điểm sớm bằng Gai Xuyên Giáp / Rễ Đại Ngàn.','Dồn độc + Gai Xuyên Giáp + Rễ Đại Ngàn.','Hoa Sinh Khí sớm + Quả Nổ / Cây Độc.','Giữ Mưa Rừng (Q) để dập lửa ngay.','Dùng Sức Mạnh Cổ Thụ (E), trói pha 3, rải Độc + Gai.'];
const branchNames=[['Gai Xuyên Giáp','Gai Bắn Chùm'],['Hàn Băng Trói Chân','Sương Giá Lan Tỏa'],['Hoa Thái Dương','Hoa Cộng Hưởng'],['Địa Chấn Nổ Lớn','Hạt Lửa Liên Hoàn'],['Độc Ăn Mòn','Bào Tử Lây Lan']];
const branchDesc=[['18 ST xuyên giáp, 20% x2','14 ST, bắn 3 mục tiêu'],['Chậm 45%, trói 1.2s/4 phát','AoE chậm 40% + 50% ST lan'],['+35 SK mỗi 10s','+24 SK/10s & +15% tốc bắn'],['155 ST, tầm 2.2 ô, hồi 6s','110 ST, hồi 4.2s, chậm 20%'],['Độc mạnh 16/s trong 6s','Độc 12/s trong 5s, lan 1.4 ô']];
const enemyStats=[[30,1.2,5,5,0],[80,.8,10,10,0],[45,1.8,5,8,0],[300,.45,20,30,30],[100,1,10,15,0],[500,.4,25,50,0],[700,.4,30,70,0],[900,.4,30,80,0],[5000,.25,100,200,0]];
const adaptNames=['Chưa thích nghi','Phá Giáp','Phản Xạ','Kháng Nhiễu','Diệt Boss','Cộng Sinh'];
const adaptRoman=t=>t===1?'I':t===2?'II':t>=3?'III':'';
const adaptBonus=(k,t)=>{if(!t)return 'Đang học theo địch...';return k===1?`Xuyên ${[0,35,65,100][t]}% giáp, +${[0,8,16,25][t]}% ST giáp`:k===2?`+${t*10}% tốc bắn, +${(t*.2).toFixed(1)} tầm`:k===3?`Giảm ${[0,35,65,100][t]}% nhiễu, -${[0,20,35,50][t]}% khóa`:k===4?`+${[0,12,24,38][t]}% ST Boss`:k===5?`+${[0,3,6,10][t]} SK/chu kỳ`:'Đang học theo địch...';};
let gameSpeed=1,selectedDifficulty=0,prevAdaptAudio=new Map();
let ready=false,state=null,level=null,save=null,mode='menu',choice=-1,skill=-1,selected=-1,mouse=null,lastTime=0,acc=0,lastResult=false,soundOn=false,stored='',modalClose=null;
let stageProps=[],propStage=-1,ambientMotes=null,ambientTime=0;
const reducedMotion=window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
const combatVfx=new GuardianCombatVfx();
const image={},canvas=$('board'),ctx=canvas.getContext('2d'),music=new Audio('assets/forest.wav');music.loop=true;music.volume=.25;
const icon=name=>sprites.includes(name)?`<span class="tower-icon" role="img" aria-label="${names[sprites.indexOf(name)]}" style="--frame:${sprites.indexOf(name)}"></span>`:`<img src="assets/${name}.png" alt="">`;
const invoke=(method,...args)=>DotNet.invokeMethod('BrowserDemo',method,...args);
function toast(s){$('toast').textContent=s;$('toast').hidden=false;clearTimeout(toast.timer);toast.timer=setTimeout(()=>$('toast').hidden=true,3000)}
function persist(raw){if(raw===stored)return;stored=raw;save=JSON.parse(raw);try{const old=localStorage.getItem(SAVE_KEY);if(old)localStorage.setItem(BAK_KEY,old);localStorage.setItem(SAVE_KEY,raw)}catch{toast('Trình duyệt không cho lưu tiến trình. Phiên chơi vẫn tiếp tục.')}}
function available(){return save.stars.reduce((a,b)=>a+b,0)-save.upgrades.filter(Boolean).length*3}
let lastKills=0,lastWaveAudio=0,prevTowerShots=new Map();
const sfxLastAt=new Map(),wavSfx=new Set(['forest','hit','plant','wave']);
function sound(name,vol=.28,minGap=0){if(!soundOn)return;const now=performance.now();if(minGap>0&&now-(sfxLastAt.get(name)||0)<minGap)return;sfxLastAt.set(name,now);const ext=wavSfx.has(name)?'.wav':'.ogg';const a=new Audio('assets/'+name+ext);a.volume=Math.max(0,Math.min(1,vol));a.play().catch(()=>{})}
function isBossWave(w){if(state?.isBossWave!==undefined&&w===state.wave)return !!state.isBossWave;if(!level?.waves||w<1||w>level.waves.length)return w>5&&w%5===0;if(w===level.waves.length)return true;return (level.waves[w-1].groups||[]).some(g=>g.kind>=5||(g.kind===3&&g.count>=3))}
function syncCombatAudio(){
 if(!state||mode!=='play')return;
 const activePads=new Set();
 for(const t of state.towers||[]){
  activePads.add(t.pad);
  const prevAk=prevAdaptAudio.get(t.pad),curAk=((t.adaptation||0)<<4)|(t.adaptationTier||0);
  if(prevAk!==undefined&&(t.adaptationTier||0)>0&&curAk!==prevAk)sound('tower_upgrade',.22,250);
  prevAdaptAudio.set(t.pad,curAk);
  const prev=prevTowerShots.get(t.pad);
  prevTowerShots.set(t.pad,t.shots||0);
  if(prev===undefined||t.shots<=prev||t.kind===2)continue;
  if(t.kind===3){sound('bomb_explode',.36,100)}
  else{
   const clip=t.kind===1?'shoot_frost':t.kind===4?'shoot_poison':'shoot_thorn';
   sound(clip,.24,70);
   setTimeout(()=>{if(mode==='play'&&state&&state.phase===1)sound('proj_hit',.28,70)},280);
  }
 }
 for(const p of prevTowerShots.keys())if(!activePads.has(p)){prevTowerShots.delete(p);prevAdaptAudio.delete(p);}
 if((state.kills||0)>lastKills){sound('enemy_die',.34,60);lastKills=state.kills}
 if((state.wave||0)>lastWaveAudio){lastWaveAudio=state.wave;if(isBossWave(state.wave))sound('boss_warning',.38,200)}
}
function setState(raw){if(!raw)return;state=JSON.parse(raw);if(state.tutorial>=1&&state.tutorial<4&&choice>=0)choice=-1;combatVfx.sync(state,level);syncCombatAudio();persist(state.save);if(selected>=0&&!state.towers.some(t=>t.pad===selected))selected=-1;renderHud();if((state.phase===3||state.phase===4)&&!lastResult){lastResult=true;sound(state.phase===3?'victory':'defeat',.36,200);showResult()}}
function command(action,a=0,b=0,x=0,y=0){if(!ready||!state)return;const old=state.message;setState(invoke('Command',action,a,b,x,y));if(state.message!==old)toast(state.message)}
function openModal(kicker,title,body,actions=[],onClose=null){$('modal-kicker').textContent=kicker;$('modal-title').textContent=title;$('modal-body').innerHTML=body;$('modal-actions').replaceChildren();for(const a of actions){const b=document.createElement('button');b.textContent=a.label;if(a.primary)b.className='primary';b.onclick=a.run;$('modal-actions').append(b)}modalClose=onClose;$('modal').hidden=false}
function closeModal(){const cb=modalClose;modalClose=null;$('modal').hidden=true;if(cb)cb()}
function showMenu(){mode='menu';$('play').hidden=true;$('menu').hidden=false;closeModal();renderChapters()}
function renderChapters(){if(!save)return;$('stars').textContent=available();if($('diff-normal'))$('diff-normal').className=selectedDifficulty===0?'primary':'quiet';if($('diff-hard'))$('diff-hard').className=selectedDifficulty===1?'primary':'quiet';$('chapters').replaceChildren();for(let i=1;i<=5;i++){const data=JSON.parse(invoke('Level',i)),hard=save.hardCleared?.[i-1]?' · KHÓ ✓':'',b=document.createElement('button');b.className='chapter-card';b.innerHTML=`<span class="number">CHƯƠNG ${String(i).padStart(2,'0')}${hard}</span>${icon(['thorn','frost','poison','enemy_jammer','enemy_titan'][i-1])}<h3>${data.title}</h3><span class="star">${'★'.repeat(save.stars[i-1])}${'☆'.repeat(3-save.stars[i-1])}</span>`;b.onclick=()=>beginMode(i,selectedDifficulty,false);$('chapters').append(b)}const eb=document.createElement('button');eb.className='chapter-card';eb.style.borderColor='#f2c76e';eb.innerHTML=`<span class="number" style="color:#f2c76e">VÔ TẬN · ENDLESS</span>${icon('ancient')}<h3>Đền Đại Ngàn</h3><span class="star" style="color:#89e0a6">Kỷ lục: Wave ${save.bestEndlessWave||0}</span>`;eb.onclick=()=>beginMode(5,selectedDifficulty,true);$('chapters').append(eb)}

function buildProps(lvl){
 if(propStage===lvl.index&&stageProps.length)return;
 propStage=lvl.index;stageProps=[];
 let seed=7109+lvl.index*313;
 const rand=()=>{seed=(seed*1664525+1013904223)>>>0;return seed/4294967296};
 const cols=[0,1,2,3,0,1,0,3,0,1],rows=[0,0,0,0,1,1,1,0,0,1];
 const segDist=(p,a,b)=>{const dx=b.x-a.x,dy=b.y-a.y,n=dx*dx+dy*dy,t=n?Math.max(0,Math.min(1,((p.x-a.x)*dx+(p.y-a.y)*dy)/n)):0;return Math.hypot(p.x-a.x-t*dx,p.y-a.y-t*dy)};
 for(let tries=0;tries<260&&stageProps.length<24;tries++){
  const x=.25+rand()*18.8,y=.25+rand()*9.8,pt={x,y};
  if(Math.hypot(x-19,y-5)<2.25)continue;
  if(lvl.routes.some(r=>r.points.some((b,i)=>i&&segDist(pt,r.points[i-1],b)<.96)))continue;
  if(lvl.pads.some(p=>Math.hypot(p.position.x-x,p.position.y-y)<1.12))continue;
  if(stageProps.some(p=>Math.hypot(p.x-x,p.y-y)<1.25))continue;
  const pick=Math.floor(rand()*cols.length);
  let col=cols[pick],row=rows[pick];
  if(lvl.index===2&&rand()<.35){col=3;row=0}
  if(lvl.index>=4&&rand()<.25){col=1;row=0}
  const size=(col===1&&row===1?78:col===0&&row===1?54:60)+rand()*14;
  stageProps.push({col,row,x,y,size,phase:rand()*Math.PI*2});
 }
 if(!ambientMotes){ambientMotes=Array.from({length:26},(_,i)=>({x:rand(),y:rand(),vx:(i%3===0?.012+rand()*.014:(rand()-.5)*.016),vy:(i%3===0?.018+rand()*.016:(rand()-.5)*.012),phase:rand()*Math.PI*2,size:i%3===0?6+rand()*4:5+rand()*6,leaf:i%3===0}))}
}

function toggleSpeed(){gameSpeed=gameSpeed===1?2:1;if($('speed'))$('speed').textContent='Tốc độ: '+gameSpeed+'x';sound('ui_click',.2)}
function begin(index){beginMode(index,selectedDifficulty,false)}
function beginMode(index,difficulty,endless){if(!ready)return;closeModal();const raw=invoke('BeginMode',index,difficulty,!!endless);if(!raw){toast('Không thể mở màn chơi.');return}level=JSON.parse(invoke('Level',index));buildProps(level);mode='play';choice=skill=selected=-1;gameSpeed=1;if($('speed'))$('speed').textContent='Tốc độ: 1x';lastResult=false;lastKills=0;lastWaveAudio=0;prevTowerShots.clear();prevAdaptAudio.clear();combatVfx.reset();$('menu').hidden=true;$('play').hidden=false;setState(raw);$('chapter-no').textContent=(endless?'CHẾ ĐỘ VÔ TẬN':'CHƯƠNG '+String(index).padStart(2,'0'))+(difficulty===1?' · KHÓ':'');$('chapter-title').textContent=level.title;window.scrollTo({top:0,behavior:'smooth'});if(index===1&&!endless)openModal('LỜI GỌI CỦA CÂY MẸ','Đại Ngàn cần bạn.','<p>Linh Hồn Rừng: “Nếu Cây Mẹ ngã xuống, sự sống ở Đại Ngàn cũng sẽ tắt. Hãy dùng Sinh Khí để đánh thức những người bảo vệ khu rừng.”</p><p>An: “Tôi sẽ giữ con đường này. Chỉ cho tôi cách bắt đầu.”</p>',[{label:'Đánh thức người bảo vệ',primary:true,run:closeModal}])}
function pause(){if(!state||mode!=='play'||state.phase>2)return;if(state.phase!==2)command('pause');openModal('NGHỈ MỘT CHÚT','Đại Ngàn đang chờ.','<p>Địch, tài nguyên và mọi đồng hồ đã dừng.</p>',[{label:'Tiếp tục',primary:true,run:closeModal},{label:'Chơi lại',run:()=>beginMode(level.index,state.difficulty||0,!!state.endless)},{label:'Về menu',run:showMenu}],()=>{if(state.phase===2)command('pause')})}
function showResult(){
 if(state.endless){
  openModal('KẾT THÚC VÔ TẬN',`Đạt Wave ${state.wave}`,`<p>${state.message}</p><div class="stats">Kỷ lục cao nhất: Wave ${save.bestEndlessWave||state.wave} · ${state.difficulty===1?'KHÓ':'THƯỜNG'}<br>Địch tiêu diệt: ${state.kills} · Tháp đã trồng: ${state.planted}<br>Thời gian: ${Math.floor(state.elapsed/60)} phút ${Math.floor(state.elapsed%60)} giây<br>Thưởng wave: ${state.rewards} Sinh Khí</div>`,[{label:'Chơi lại Vô tận',primary:true,run:()=>beginMode(5,state.difficulty||0,true)},{label:'Chọn chương',run:showMenu}]);
  return;
 }
 const won=state.phase===3,stars=won?(state.hp/state.maxHp>=.8?3:state.hp/state.maxHp>=.5?2:1):0;
 const actions=[];
 if(won&&level.index===5){
  actions.push({label:'Chơi tiếp Vô tận (Wave 6+)',primary:true,run:()=>{lastResult=false;closeModal();command('endless');$('chapter-no').textContent='CHẾ ĐỘ VÔ TẬN'+(state.difficulty===1?' · KHÓ':'')}});
  actions.push({label:'Chơi lại',run:()=>beginMode(5,state.difficulty||0,false)});
 }else{
  actions.push({label:won&&level.index<5?'Chương tiếp theo':'Thử lại',primary:true,run:()=>beginMode(won&&level.index<5?level.index+1:level.index,state.difficulty||0,false)});
 }
 actions.push({label:'Chọn chương',run:showMenu});
 openModal(won?'ĐẠI NGÀN VẪN ĐỨNG VỮNG':'MỘT CHIẾN THUẬT MỚI',won?(level.index===5?'Khu rừng đã được bảo vệ.':'Bạn đã giữ được lời hứa.'):'Hãy thử lại, An.',`<p>${state.message}</p><div class="stats">${'★'.repeat(stars)}${'☆'.repeat(3-stars)} · ${state.difficulty===1?'CHẾ ĐỘ KHÓ':'THƯỜNG'}<br>Địch tiêu diệt: ${state.kills} · Tháp đã trồng: ${state.planted}<br>HP cây: ${Math.ceil(state.hp)} / ${state.maxHp}<br>Thời gian: ${Math.floor(state.elapsed/60)} phút ${Math.floor(state.elapsed%60)} giây<br>Thưởng wave thực nhận: ${state.rewards} Sinh Khí</div>`,actions);
}
function towerUnlocked(i){return i===0||i===3||(i===1&&level.index>=2)||((i===2||i===4)&&level.index>=3)}

function renderHud(){
 if(!state)return;
 const hpPct=Math.max(0,Math.min(100,100*state.hp/(state.maxHp||100)));
 $('hp').textContent=Math.ceil(state.hp)+' / '+state.maxHp;
 if($('hp-fill')){$('hp-fill').style.width=hpPct+'%';$('hp-fill').style.background=hpPct>=50?'#8de0a8':hpPct>=25?'#edc472':'#eb6555';}
 $('energy').textContent=state.energy;
 $('wave').textContent=state.tutorial===2?'ĐANG HƯỚNG DẪN · QUÁI CHỜ NÂNG CẤP':(state.endless?`VÔ TẬN WAVE ${state.wave} · SỐNG ${state.enemies.length} · CÒN ${state.remaining}`:`WAVE ${state.wave} / 5 · SỐNG ${state.enemies.length} · CÒN ${state.remaining}`);
 $('clock').textContent=`${Math.floor(state.elapsed/60)}:${String(Math.floor(state.elapsed%60)).padStart(2,'0')}`;
 $('message').textContent=state.message;
 const tutorials=['Bạn có thể tự trồng Cây Gai, hoặc nhấn Bắt đầu để tự trồng và nâng cấp tháp đầu tiên (110 Sinh Khí).','Nhấn Bắt đầu wave. Sinh Khí đã được giữ lại cho bước nâng cấp.','Quái đang chờ hướng dẫn. Nhấn nút Nâng cấp Cây Gai & cho quái vào bên dưới (60 Sinh Khí).'];
 const nextWaveDef=state.nextWave||(level?.waves?.[state.wave]||null);
 const nextWaveStr=(()=>{if(!nextWaveDef?.groups)return '';const m=new Map();for(const g of nextWaveDef.groups)m.set(g.kind,(m.get(g.kind)||0)+g.count);return [...m.entries()].map(([k,c])=>`${c} ${enemyNames[k]}`).join(' • ')})();
 $('tutorial').textContent=state.tutorial<4?tutorials[state.tutorial]:(state.phase===0&&nextWaveStr?`Đợt tới: ${nextWaveStr}`:level.subtitle);
 $('start-wave').hidden=state.phase!==0&&state.tutorial!==2;$('start-wave').disabled=state.phase>1;
 $('start-wave').textContent=state.tutorial===2?'Nâng cấp Cây Gai & cho quái vào':state.tutorial===0?'Bắt đầu wave 1 · Gai cấp 2 (110)':state.wave?`Bắt đầu sớm +10 · ${Math.ceil(state.prepare)}s`:'Bắt đầu wave 1';
 $('repair').disabled=state.phase!==0||!!state.repaired||state.hp>=state.maxHp||state.energy<60;
 if(!$('tower-bar').children.length)names.forEach((name,i)=>{const b=document.createElement('button');b.className='tower-card';b.innerHTML=`<span class="hotkey">${i+1}</span>${icon(sprites[i])}${name}<small></small>`;b.onclick=()=>{choice=choice===i?-1:i;skill=selected=-1;renderHud()};$('tower-bar').append(b)});
 [...$('tower-bar').children].forEach((b,i)=>{const un=towerUnlocked(i);b.classList.toggle('active',choice===i);b.classList.toggle('unaffordable',un&&state.energy<cost[i]);b.disabled=!un||state.phase>1;b.querySelector('small').textContent=un?cost[i]+' Sinh Khí':'Mở ở màn '+(i===1?2:3)});
 const ti=state.towers.findIndex(t=>t.pad===selected),t=state.towers[ti];$('tower-panel').hidden=!t;
 if(t){const panel=$('tower-panel');if(panel.dataset.pad!==String(selected)||Number(panel.dataset.lvl||0)!==t.level){panel.dataset.pad=String(selected);panel.dataset.lvl=String(t.level);panel.innerHTML='<h3></h3><p></p>';
  if(t.level===2){
   for(const br of [1,2]){const b=document.createElement('button');b.className='full';b.dataset.act='up'+br;b.onclick=()=>{const current=state.towers.findIndex(x=>x.pad===selected);command('upgrade',current,br);sound('tower_upgrade',.32);renderHud()};panel.append(b)}
   for(const act of ['priority','sell']){const b=document.createElement('button');b.className='full';b.dataset.act=act;b.onclick=()=>{const current=state.towers.findIndex(x=>x.pad===selected);command(act,current);if(act==='sell'){selected=-1;sound('tower_sell',.3)}else sound('ui_click',.22);renderHud()};panel.append(b)}
  }else{
   for(const act of ['upgrade','priority','sell']){const b=document.createElement('button');b.className='full';b.dataset.act=act;b.onclick=()=>{const current=state.towers.findIndex(x=>x.pad===selected);command(act,current,1);if(act==='sell'){selected=-1;sound('tower_sell',.3)}else if(act==='upgrade')sound('tower_upgrade',.32);else sound('ui_click',.22);renderHud()};panel.append(b)}
  }}
  const evo=t.level===3&&t.branch?` (${branchNames[t.kind][t.branch-1]})`:'';
  panel.querySelector('h3').textContent=names[t.kind]+' · Cấp '+t.level+evo;
  const dmg=t.kind===0?(t.level===3?(t.branch===2?14:18):[8,12,18][t.level-1]):t.kind===1?4:t.kind===4?6:(t.kind===2?(t.level===1?15:t.level===2?20:(t.branch===2?24:35)):(t.level===3?(t.branch===2?110:155):[60,90,130][t.level-1]));
  const perf=t.kind===2?`Đã tạo: +${t.energyProduced||0} SK`:`Tổng ST: ${Math.round(t.totalDamage||0)} · Hạ: ${t.kills||0}`;
  const desc=t.kind===2?`Tạo ${dmg} SK / 10s${t.level===3&&t.branch===2?' (+15% tốc bắn)':''}`:`ST ${dmg} · ${t.kind===1?'Làm chậm':t.kind===3?'Bẫy AoE':t.kind===4?'Độc':'Đơn/Đa'}`;
  const aXp=(t.adaptXp||[]),aTier=t.adaptationTier||0,aKind=t.adaptation||0;
  const curXp=aKind>0?(aXp[aKind-1]||0):Math.max(0,...(t.kind===2?[aXp[4]||0]:aXp.slice(0,4)));
  const nextXp=aTier>=3?60:[12,30,60][aTier];
  const aPct=aTier>=3?100:Math.max(0,Math.min(100,curXp/nextXp*100));
  const aLabel=aTier>0?`Thích nghi: ${adaptNames[aKind]} ${adaptRoman(aTier)} (${adaptBonus(aKind,aTier)})`:`Thích nghi: Đang học theo địch (${Math.floor(curXp)}/${nextXp})`;
  panel.querySelector('p').innerHTML=`${desc}<br><small style="color:#f5d684">${perf}</small><br><small style="color:${aTier>=3?'#f5d684':'#78f5d4'}">${aLabel}</small><span style="display:block;height:5px;margin-top:4px;border-radius:3px;background:#081c17;overflow:hidden"><i style="display:block;height:100%;width:${aPct}%;background:${aTier>=3?'#f5d684':'#78f5d4'}"></i></span>`;
  const buttons=panel.querySelectorAll('button');
  if(t.level===2){
   const costUp=up[t.kind][1];
   buttons[0].textContent=`A: ${branchNames[t.kind][0]} · ${costUp}`;buttons[0].title=branchDesc[t.kind][0];buttons[0].disabled=state.phase>1||state.energy<costUp;
   buttons[1].textContent=`B: ${branchNames[t.kind][1]} · ${costUp}`;buttons[1].title=branchDesc[t.kind][1];buttons[1].disabled=state.phase>1||state.energy<costUp;
   buttons[2].textContent='Ưu tiên: '+['Gần cây','Gần nhất','Máu cao'][t.priority];buttons[2].disabled=t.kind===2||t.kind===3||state.phase>1;
   buttons[3].textContent='Bán +'+Math.floor(t.spent*.6);buttons[3].disabled=state.tutorial<4||state.phase>1;
  }else{
   buttons[0].textContent=t.level<3?'Nâng cấp · '+up[t.kind][t.level-1]:'Đã tiến hóa tối đa';buttons[0].disabled=t.level>=3||state.phase>1||state.energy<up[t.kind][Math.min(1,t.level-1)];
   buttons[1].textContent='Ưu tiên: '+['Gần cây','Gần nhất','Máu cao'][t.priority];buttons[1].disabled=t.kind===2||t.kind===3||state.phase>1;
   buttons[2].textContent='Bán +'+Math.floor(t.spent*.6);buttons[2].disabled=state.tutorial<4||state.phase>1;
  }}
 const skeys=['Q','W','E'];
 if(!$('skills').children.length)skillNames.forEach((name,i)=>{const b=document.createElement('button');b.onclick=()=>{if(i===2){command('skill',i);sound('skill_cast',.32);}else{skill=skill===i?-1:i;choice=selected=-1;sound('ui_click',.2);renderHud()}};$('skills').append(b)});
 [...$('skills').children].forEach((b,i)=>{const unlocked=level.index>=i+3;b.classList.toggle('active',skill===i);b.disabled=!unlocked||state.phase!==1||state.cooldowns[i]>0||state.energy<skillCost[i];b.textContent=unlocked?`[${skeys[i]}] ${skillNames[i]} · ${skillCost[i]}${state.cooldowns[i]>0?' · '+Math.ceil(state.cooldowns[i])+'s':''}`:`${skillNames[i]} · Mở ở màn ${i+3}`});
 const boss=state.enemies.find(e=>e.kind===8);$('boss').hidden=!boss;if(boss){$('boss-label').textContent='TITAN LUMBER-X · GIAI ĐOẠN '+boss.phase+(boss.phase===3?' · OVERDRIVE':'');$('boss-hp').style.width=(100*boss.hp/boss.maxHp)+'%';$('boss-hp').style.background=boss.phase===3?'#ef634d':'#e3a376';}
}

function pos(p){return {x:(p.x+.5)*60,y:(p.y+.5)*60}}
function circle(p,r,color,width=2,dashed=false){ctx.save();ctx.strokeStyle=color;ctx.lineWidth=width;if(dashed)ctx.setLineDash([7,5]);ctx.beginPath();ctx.arc(p.x,p.y,r,0,Math.PI*2);ctx.stroke();ctx.restore()}
function shadow(x,y,w,h,a=.45){ctx.save();ctx.fillStyle=`rgba(4,10,8,${a})`;ctx.beginPath();ctx.ellipse(x,y,w,h,0,0,Math.PI*2);ctx.fill();ctx.restore()}
function drawSprite(name,x,y,w,h=w,alpha=1,flipX=false){
 const index=sprites.indexOf(name);
 if(index>=0&&image.painted?.complete&&image.painted.naturalWidth){const atlas=image.painted,sw=atlas.naturalWidth/5,sh=atlas.naturalHeight,dw=Math.min(w,h*sw/sh),dh=dw*sh/sw;ctx.save();ctx.globalAlpha=alpha;ctx.drawImage(atlas,index*sw,0,sw,sh,x+(w-dw)/2,y+h-dh,dw,dh);ctx.restore();return;}
 const im=image[name];if(!im?.complete||!im.naturalWidth)return;
 ctx.save();ctx.globalAlpha=alpha;
 if(flipX){ctx.translate(x+w/2,y+h/2);ctx.scale(-1,1);ctx.drawImage(im,-w/2,-h/2,w,h);}else ctx.drawImage(im,x,y,w,h);
 ctx.restore();
}

function draw(){
 if(!state||!level)return;
 const nowSec=performance.now()*.001;
 ctx.clearRect(0,0,1200,660);
 if(image['battlefield-painted']?.complete&&image['battlefield-painted'].naturalWidth)ctx.drawImage(image['battlefield-painted'],0,0,1200,660);
 else{ctx.fillStyle='#1d362c';ctx.fillRect(0,0,1200,660);}

 // Subtle stage tint
 const wash=level.index===2?'rgba(10,36,46,.16)':level.index===3?'rgba(62,20,10,.18)':level.index===4?'rgba(22,16,46,.16)':level.index===5?'rgba(10,30,30,.18)':null;
 if(wash){ctx.fillStyle=wash;ctx.fillRect(0,0,1200,660);}

 // Stage 2 forest stream
 if(level.index===2){
  const pts=[{x:-.8,y:6.2},{x:2.4,y:6.4},{x:5.5,y:8.2},{x:10.5,y:9.3},{x:15.5,y:9.8}].map(pos);
  ctx.save();ctx.lineCap='round';ctx.lineJoin='round';
  for(const [w,c] of [[32,'rgba(16,48,56,.65)'],[22,'rgba(40,112,132,.75)'],[8,`rgba(115,216,225,${.24+.14*Math.sin(nowSec*2.5)})`]]){ctx.beginPath();pts.forEach((p,i)=>i?ctx.lineTo(p.x,p.y):ctx.moveTo(p.x,p.y));ctx.lineWidth=w;ctx.strokeStyle=c;ctx.stroke();}
  ctx.restore();
 }

 // Smooth rounded-corner organic dirt roads
 const traceSmoothRoute=(pts,rad=25)=>{
  ctx.beginPath();
  if(pts.length<2)return;
  ctx.moveTo(pts[0].x,pts[0].y);
  for(let i=1;i<pts.length-1;i++){
   const prev=pts[i-1],curr=pts[i],next=pts[i+1];
   const ax=curr.x-prev.x,ay=curr.y-prev.y,bx=next.x-curr.x,by=next.y-curr.y;
   const la=Math.hypot(ax,ay)||1,lb=Math.hypot(bx,by)||1,r=Math.min(rad,la*.46,lb*.46);
   ctx.lineTo(curr.x-ax/la*r,curr.y-ay/la*r);
   ctx.quadraticCurveTo(curr.x,curr.y,curr.x+bx/lb*r,curr.y+by/lb*r);
  }
  ctx.lineTo(pts[pts.length-1].x,pts[pts.length-1].y);
 };
 for(const route of level.routes){
  const pts=route.points.map(pos);
  ctx.save();ctx.lineJoin='round';ctx.lineCap='round';
  for(const [width,color] of [[54,'rgba(12,22,16,.52)'],[44,'#383124'],[34,'#6b5b3f'],[23,'#8e7b56'],[11,'rgba(164,142,98,.45)']]){
   traceSmoothRoute(pts,26);ctx.lineWidth=width;ctx.strokeStyle=color;ctx.stroke();
  }
  // Animated red dashed path-direction overlay during Prepare phase
  if(state.phase===0&&state.wave<5){
   ctx.setLineDash([12,16]);ctx.lineDashOffset=-nowSec*46;
   traceSmoothRoute(pts,26);ctx.lineWidth=5.5;ctx.strokeStyle='rgba(46,10,10,.45)';ctx.stroke();
   traceSmoothRoute(pts,26);ctx.lineWidth=3.2;ctx.strokeStyle='rgba(242,74,58,.82)';ctx.stroke();
   ctx.setLineDash([]);
  }
  ctx.restore();
 }

 // Grounded environmental props
 const propsImg=image['props-painted'];
 if(propsImg?.complete&&propsImg.naturalWidth){
  for(const pr of stageProps){
   const p=pos(pr);shadow(p.x,p.y+pr.size*.24,pr.size*.4,pr.size*.15,.36);
   const sway=(pr.row===1&&(pr.col===0||pr.col===1)&&!reducedMotion)?Math.sin(nowSec*1.7+pr.phase)*.025:0;
   ctx.save();ctx.translate(p.x,p.y+pr.size*.2);if(sway)ctx.rotate(sway);
   ctx.drawImage(propsImg,pr.col*256,pr.row*256,256,256,-pr.size/2,-pr.size*.88,pr.size,pr.size);
   ctx.restore();
  }
 }

 // Spawn portals + hovered wave preview tooltip
 let hoveredPortal=-1;
 level.routes.forEach((route,ri)=>{
  if(route.points.length<2)return;
  const ex=Math.max(.25,Math.min(18.75,route.points[0].x+.55)),ey=Math.max(.4,Math.min(9.6,route.points[0].y+.1)),p=pos({x:ex,y:ey});
  if(mouse&&Math.hypot(mouse.x-p.x,mouse.y-p.y)<36)hoveredPortal=ri;
  if(state.phase===0&&(state.endless||state.wave<5)||hoveredPortal===ri){circle(p,hoveredPortal===ri?34:29,hoveredPortal===ri?'#f8d868':'rgba(244,110,82,.65)',hoveredPortal===ri?3:2,hoveredPortal!==ri);}
  if(propsImg?.complete&&propsImg.naturalWidth){shadow(p.x,p.y+14,26,9,.42);ctx.drawImage(propsImg,2*256,256,256,256,p.x-30,p.y-36,60,60);}
  ctx.fillStyle=hoveredPortal===ri?'#ffe080':`rgba(244,152,98,${.55+.45*Math.sin(nowSec*4)})`;ctx.font='bold 14px Guardian';ctx.textAlign='center';ctx.fillText(route.points[0].y<0?'▼':route.points[0].y>10?'▲':'▶',p.x,p.y+6);
 });

 // Organic circular carved stone rune build pads
 const firstNormalPad=level.pads.findIndex(x=>!x.trap&&!x.polluted);
 const hoveredPadIdx=mouse?findPad(mouse):-1;
 level.pads.forEach((p,i)=>{
  const v=pos(p.position);
  if(p.polluted){
   shadow(v.x,v.y+10,29,12,.52);
   if(propsImg?.complete&&propsImg.naturalWidth)ctx.drawImage(propsImg,3*256,256,256,256,v.x-29,v.y-28,58,58);
   else{ctx.fillStyle='#5c3a58';ctx.beginPath();ctx.ellipse(v.x,v.y,26,23,0,0,Math.PI*2);ctx.fill();}
   return;
  }
  const occupied=state.towers.some(t=>t.pad===i);
  const eligible=choice>=0&&!occupied&&p.trap===(choice===3);
  const hovered=i===hoveredPadIdx;
  const runeCol=p.trap?'#ffca4d':'#72f2a8';
  const rimCol=p.trap?'#705d40':'#52645a';
  shadow(v.x,v.y+8,31,17,.5);
  if(eligible){
   const pulse=.5+.5*Math.sin(nowSec*5.2+i*.7);
   const affordable=state.energy>=cost[choice];
   ctx.save();
   ctx.strokeStyle=affordable?(p.trap?`rgba(255,202,77,${hovered?.9:.32+pulse*.28})`:`rgba(105,245,162,${hovered?.9:.32+pulse*.28})`):'rgba(240,108,92,.72)';
   ctx.lineWidth=hovered?4.5:3;
   ctx.beginPath();ctx.ellipse(v.x,v.y+1,hovered?34:30+pulse*2.5,hovered?29:25.5+pulse*2,0,0,Math.PI*2);ctx.stroke();
   ctx.restore();
  }
  const sc=(eligible&&hovered)?1.07:1;
  ctx.save();ctx.translate(v.x,v.y+2);ctx.scale(sc,sc);
  if(choice>=0&&!eligible&&!occupied)ctx.globalAlpha=.72;
  ctx.fillStyle=p.trap?'#4f412c':'#3b4740';ctx.strokeStyle=rimCol;ctx.lineWidth=2.5;
  ctx.beginPath();ctx.ellipse(0,0,28,24,0,0,Math.PI*2);ctx.fill();ctx.stroke();
  ctx.fillStyle=p.trap?'#352b1c':'#242f2a';
  ctx.beginPath();ctx.ellipse(0,0,18.5,15.5,0,0,Math.PI*2);ctx.fill();
  ctx.strokeStyle=runeCol;ctx.lineWidth=1.8;ctx.globalAlpha*=0.82;
  ctx.beginPath();ctx.ellipse(0,0,21,17.8,0,0,Math.PI*2);ctx.stroke();
  ctx.beginPath();
  if(p.trap){ctx.moveTo(0,-8);ctx.lineTo(8,0);ctx.lineTo(0,8);ctx.lineTo(-8,0);ctx.closePath();}
  else{ctx.moveTo(0,-7);ctx.lineTo(6.5,0);ctx.lineTo(0,7);ctx.lineTo(-6.5,0);ctx.closePath();}
  ctx.stroke();
  ctx.restore();
  if(state.tutorial===0&&i===firstNormalPad&&!occupied){const pulse=.5+.5*Math.sin(nowSec*6);circle(v,32+pulse*4,`rgba(138,224,166,${.5+pulse*.45})`,2.5);}
 });

 // Towers (~15% larger with dark oval shadow & subtle elemental base rim glow)
 const towerGlow=['#8fe880','#75e0ff','#fadc68','#ff9447','#aef56b'];
 for(const t of state.towers){
  const p=pos(level.pads[t.pad].position),baseSize=108+t.level*7;
  shadow(p.x,p.y+15,34+t.level*3,13,.56);
  ctx.save();ctx.fillStyle=towerGlow[t.kind];ctx.globalAlpha=.18+(t.level-1)*.08+.05*Math.sin(nowSec*2.6+t.pad);
  ctx.beginPath();ctx.ellipse(p.x,p.y+10,32+t.level*2,17+t.level,0,0,Math.PI*2);ctx.fill();ctx.restore();
  const tierCol=t.level===3?(t.branch===2?'#7de2ff':'#f2c76e'):t.level===2?'#89d9a4':'#688c77';
  if(t.level>=2)circle({x:p.x,y:p.y+8},26+t.level*2,tierCol,t.level===3?2.5:1.8);
  if(state.ultimate>0&&t.kind!==2&&t.kind!==3){
   ctx.save();ctx.fillStyle=`rgba(255,216,108,${.24+.16*Math.sin(nowSec*7+t.pad)})`;ctx.beginPath();ctx.arc(p.x,p.y,38,0,Math.PI*2);ctx.fill();ctx.restore();
  }
  if(state.tutorial===2&&t.kind===0){const pulse=.5+.5*Math.sin(nowSec*6);circle(p,35+pulse*5,`rgba(244,200,108,${.6+pulse*.4})`,2.5);}

  const sc=combatVfx.scaleForPad(t.pad),sway=reducedMotion?0:Math.sin(nowSec*2.1+t.pad*1.1)*.022;
  ctx.save();ctx.translate(p.x,p.y+28+combatVfx.recoil(t.pad));ctx.rotate(sway);ctx.scale(sc.sx,sc.sy);
  drawSprite(sprites[t.kind],-baseSize/2,-baseSize,baseSize,baseSize,t.locked>0?.65:1);
  ctx.restore();

  for(let lv=0;lv<t.level;lv++){const ox=p.x-(t.level-1)*6+lv*12;ctx.fillStyle=tierCol;ctx.beginPath();ctx.arc(ox,p.y+25,3.5,0,Math.PI*2);ctx.fill();}
  if(t.kind===3&&state.phase===1){const iv=[8,7,6][t.level-1],fr=Math.min(1,(t.clock||0)/iv);ctx.fillStyle='#14241e';ctx.fillRect(p.x-16,p.y+17,32,3);ctx.fillStyle=fr>=.98?'#f2c76e':'#d98d4a';ctx.fillRect(p.x-16,p.y+17,32*fr,3);}
  if(t.jammed||t.locked>0){ctx.fillStyle=t.locked>0?'rgba(56,22,18,.9)':'rgba(38,24,62,.9)';ctx.strokeStyle=t.locked>0?'#f07454':'#ba92f2';ctx.lineWidth=1;ctx.beginPath();ctx.roundRect(p.x-28,p.y-64,56,16,4);ctx.fill();ctx.stroke();ctx.fillStyle='#f8dec8';ctx.font='bold 10px Guardian';ctx.textAlign='center';ctx.fillText(t.locked>0?'KHÓA '+t.locked.toFixed(1):'NHIỄU',p.x,p.y-53);}
 }

 // Fires (4-frame animated flames)
 const fxSheet=image['fx-spritesheet'];
 for(const f of state.fires){
  const p=pos(f.position);
  if(f.warning>0){circle(p,28+Math.sin(nowSec*10)*3,'#f5c56c',2.5);ctx.fillStyle='#f7d17e';ctx.font='bold 16px Guardian';ctx.textAlign='center';ctx.fillText(Math.ceil(f.warning),p.x,p.y+5);}
  else{
   ctx.save();ctx.fillStyle=`rgba(255,120,36,${.28+.12*Math.sin(nowSec*11)})`;ctx.beginPath();ctx.ellipse(p.x,p.y+4,28,14,0,0,Math.PI*2);ctx.fill();ctx.restore();
   if(fxSheet?.complete&&fxSheet.naturalWidth){const fr=Math.floor(nowSec*10)%4;ctx.drawImage(fxSheet,fr*256,0,256,256,p.x-32,p.y-52,64,64);}else drawSprite('kenney_296',p.x-25,p.y-40,50,65);
   circle(p,28,'rgba(240,98,42,.7)',1.5);
  }
 }

 // Enemies
 for(const e of state.enemies){
  const p=pos(e.position),hover=e.kind===2||e.kind===4,size=e.kind===8?106:e.kind>=5?80:50;
  const bob=reducedMotion?0:(hover?Math.sin(nowSec*4.5+e.id)*4.5:Math.abs(Math.sin((e.progress||0)*10))*2.5);
  shadow(p.x,p.y+(hover?size*.42:size*.32),size*.38,size*.14,hover?.34:.48);
  if(e.kind===4)circle(p,150,'rgba(174,142,226,.38)',2,true);
  if(e.shockWarning>0){ctx.save();ctx.fillStyle=`rgba(255,124,56,${.18+(1-e.shockWarning/2)*.22})`;ctx.beginPath();ctx.arc(p.x,p.y,180,0,Math.PI*2);ctx.fill();ctx.restore();circle(p,180,'#f28642',2.5);}
  if(e.kind===8&&e.phase===3){ctx.save();ctx.fillStyle=`rgba(255,70,48,${.26+.14*Math.sin(nowSec*12)})`;ctx.beginPath();ctx.arc(p.x,p.y,68,0,Math.PI*2);ctx.fill();ctx.restore();}

  const flip=combatVfx.isFlipped(e.id),flashing=combatVfx.isFlashing(e.id);
  if(!image[enemySprites[e.kind]]?.naturalWidth){ctx.fillStyle='#c8654c';ctx.strokeStyle='#efd4a0';ctx.lineWidth=3;ctx.beginPath();ctx.roundRect(p.x-size/2,p.y-size/2-bob,size,size,5);ctx.fill();ctx.stroke();}
  else{
   ctx.save();if(flashing)ctx.filter='brightness(1.85)';else if(e.rootTime>0)ctx.filter='hue-rotate(155deg) brightness(1.15)';else if(e.poisonTime>0)ctx.filter='hue-rotate(65deg) saturate(1.4)';
   drawSprite(enemySprites[e.kind],p.x-size/2,p.y-size/2-bob,size,size,1,flip);ctx.restore();
  }
  if(e.poisonTime>0)circle({x:p.x,y:p.y-bob},size*.44,'#9fe06e',2);
  if((e.slowTime||0)>0&&e.rootTime<=0)circle({x:p.x,y:p.y-bob},size*.48,'#8cdcf5',2,true);
  if(e.rootTime>0)circle({x:p.x,y:p.y-bob},size*.54,'#9ce6fc',3.5);
  const bw=e.kind===8?74:e.kind>=5?54:40,by=p.y-size/2-11-bob;
  ctx.fillStyle='rgba(8,18,14,.92)';ctx.fillRect(p.x-bw/2-1,by-1,bw+2,6);
  ctx.fillStyle=e.kind>=5?'#e7bc85':'#8ee0a6';ctx.fillRect(p.x-bw/2,by,bw*Math.max(0,Math.min(1,e.hp/e.maxHp)),4);
 }

 // Mother Tree
 const tree=pos({x:19,y:5}),tScale=reducedMotion?1:1+Math.sin(nowSec*2.1)*.014,tSize=174*tScale;
 shadow(tree.x,tree.y+22,68,22,.56);
 ctx.save();ctx.fillStyle=(state.treeFlash||0)>0?'rgba(255,110,90,.42)':`rgba(105,240,180,${.22+.09*Math.sin(nowSec*2.2)})`;ctx.beginPath();ctx.arc(tree.x,tree.y-20,86,0,Math.PI*2);ctx.fill();
 if((state.treeFlash||0)>0)ctx.filter='brightness(1.3) sepia(.4)';
 drawSprite('ancient',tree.x-tSize/2,tree.y-tSize+34,tSize,tSize);ctx.restore();

 combatVfx.draw(ctx,fxSheet);
 combatVfx.drawExtras(ctx,image,enemySprites,nowSec);

 // Ambient fireflies & leaves
 if(ambientMotes&&!reducedMotion){
  if(state.phase!==2){ambientTime+=1/60;for(const m of ambientMotes){m.x=(m.x+m.vx*.016+Math.sin(ambientTime*1.4+m.phase)*.0001+1)%1;m.y=(m.y+m.vy*.016+1)%1;}}
  ctx.save();
  for(const m of ambientMotes){const pulse=.45+.55*Math.sin(nowSec*2.8+m.phase);ctx.fillStyle=m.leaf?(level.index===3?`rgba(242,140,64,${.3+pulse*.25})`:`rgba(140,218,122,${.28+pulse*.22})`):(level.index===3?`rgba(255,160,64,${.25+pulse*.35})`:`rgba(170,245,182,${.22+pulse*.35})`);ctx.beginPath();ctx.ellipse(m.x*1200,m.y*660,m.size/2,m.leaf?m.size*.3:m.size/2,m.phase,0,Math.PI*2);ctx.fill();}
  ctx.restore();
 }

 const shade=ctx.createRadialGradient(600,330,190,600,330,690);shade.addColorStop(0,'#02081100');shade.addColorStop(1,'#02081138');ctx.fillStyle=shade;ctx.fillRect(0,0,1200,660);
 if(selected>=0){const t=state.towers.find(t=>t.pad===selected);if(t){const sp=pos(level.pads[t.pad].position),sr=t.kind===3?(t.level===3?120:90):180;ctx.fillStyle='rgba(155,224,172,.11)';ctx.beginPath();ctx.arc(sp.x,sp.y,sr,0,Math.PI*2);ctx.fill();circle(sp,sr,'rgba(186,235,172,.78)',2,true);}}
 if(mouse&&(choice>=0||skill>=0)&&state.phase<2&&$('modal').hidden){
  if(skill>=0){const sr=skill===0?180:120;ctx.fillStyle='rgba(115,216,255,.15)';ctx.beginPath();ctx.arc(mouse.x,mouse.y,sr,0,Math.PI*2);ctx.fill();circle(mouse,sr,'rgba(140,230,255,.88)',2,true);}
  else{const pad=findPad(mouse),valid=pad>=0&&!level.pads[pad].polluted&&level.pads[pad].trap===(choice===3)&&!state.towers.some(t=>t.pad===pad)&&state.energy>=cost[choice];const c=pad>=0?pos(level.pads[pad].position):mouse,r=choice===3?90:180,col=valid?'#8be0a4':'#f07c6a';ctx.fillStyle=valid?'rgba(139,224,164,.14)':'rgba(240,124,106,.14)';ctx.beginPath();ctx.arc(c.x,c.y,r,0,Math.PI*2);ctx.fill();circle(c,r,col,2,true);drawSprite(sprites[choice],c.x-35,c.y-55,70,70,.72);}
 }
 if(hoveredPortal>=0&&(state.nextWave||level?.waves?.[state.wave])){
  const wDef=state.nextWave||level.waves[state.wave];
  const route=level.routes[hoveredPortal],ex=Math.max(.25,Math.min(18.75,route.points[0].x+.55)),ey=Math.max(.4,Math.min(9.6,route.points[0].y+.1)),pp=pos({x:ex,y:ey});
  const counts=new Map();let cursor=0;const rc=level.routes.length||1;
  for(const g of wDef.groups||[])for(let i=0;i<g.count;i++){const ln=g.kind>=5?0:cursor++%rc;if(ln===hoveredPortal)counts.set(g.kind,(counts.get(g.kind)||0)+1)}
  const rows=[...counts.entries()],tw=238,th=44+Math.max(1,rows.length)*26,tx=Math.max(8,Math.min(1200-tw-8,pp.x+24)),ty=Math.max(8,Math.min(660-th-8,pp.y-th*.4));
  ctx.save();ctx.fillStyle='rgba(8,22,18,.95)';ctx.strokeStyle='#f2c76e';ctx.lineWidth=1.5;ctx.beginPath();ctx.roundRect(tx,ty,tw,th,8);ctx.fill();ctx.stroke();
  ctx.textAlign='left';ctx.fillStyle='#f2c76e';ctx.font='bold 12px Guardian';ctx.fillText(state.endless?`CỔNG ${hoveredPortal+1} · VÔ TẬN ĐỢT ${state.wave+1}`:`CỔNG ${hoveredPortal+1} · ĐỢT ${state.wave+1} / 5`,tx+12,ty+22);
  if(!rows.length){ctx.fillStyle='#90ada0';ctx.font='12px Guardian';ctx.fillText('Không có địch ở cổng này',tx+12,ty+48);}
  else rows.forEach(([k,cnt],idx)=>{const ry=ty+46+idx*26;drawSprite(enemySprites[k],tx+10,ry-15,22,22);ctx.fillStyle=k>=5?'#f2c76e':'#e0efe0';ctx.font='bold 12px Guardian';ctx.textAlign='left';ctx.fillText(enemyNames[k],tx+38,ry);ctx.fillStyle=k>=5?'#ff8e66':'#89e0a6';ctx.textAlign='right';ctx.fillText('x'+cnt,tx+tw-12,ry)});
  ctx.restore();
 }
}
function findPad(p){return level.pads.findIndex(a=>{const v=pos(a.position);return Math.hypot(v.x-p.x,v.y-p.y)<29})}
function point(e){const r=canvas.getBoundingClientRect();return {x:(e.clientX-r.left)*1200/r.width,y:(e.clientY-r.top)*660/r.height}}
canvas.addEventListener('pointermove',e=>mouse=point(e));canvas.addEventListener('pointerleave',()=>mouse=null);canvas.addEventListener('contextmenu',e=>{e.preventDefault();choice=skill=selected=-1;renderHud()});canvas.addEventListener('click',e=>{if(!state||state.phase>1||!$('modal').hidden)return;const p=point(e),pad=findPad(p);if(skill>=0){command('skill',skill,0,p.x/60-.5,p.y/60-.5);skill=-1;sound('skill_cast',.32)}else if(choice>=0){const before=state.planted;command('plant',choice,pad);if(state.planted>before)sound('plant')}else{selected=state.towers.some(t=>t.pad===pad)?pad:-1;renderHud()}});
function startOrAdvanceWave(){
if(state.tutorial===0){const pad=level.pads.findIndex(p=>!p.trap&&!p.polluted);command('plant',0,pad);if(state.tutorial===0)return;}
if(state.phase===0)command('wave');
if(state.tutorial===2){const index=state.towers.findIndex(t=>t.kind===0);if(index>=0){selected=state.towers[index].pad;command('upgrade',index);}}
choice=skill=-1;renderHud();sound('wave');
}
$('start-wave').onclick=startOrAdvanceWave;$('repair').onclick=()=>{command('repair');sound('plant')};$('pause').onclick=pause;if($('speed'))$('speed').onclick=toggleSpeed;if($('bestiary'))$('bestiary').onclick=()=>openBestiary(0);if($('diff-normal'))$('diff-normal').onclick=()=>{selectedDifficulty=0;renderChapters()};if($('diff-hard'))$('diff-hard').onclick=()=>{selectedDifficulty=1;renderChapters()};$('back-menu').onclick=showMenu;$('home').onclick=e=>{e.preventDefault();if(ready)showMenu()};$('choose').onclick=()=>$('chapters').scrollIntoView({behavior:'smooth'});$('continue').onclick=()=>begin(Math.min(save.unlocked,save.stars.findIndex(s=>!s)+1||save.unlocked));$('close-modal').onclick=closeModal;
function openBestiary(tab=0){
 const wasPlaying=mode==='play'&&state&&state.phase<2;if(wasPlaying)command('pause');
 const body=tab===0
  ? `<div style="max-height:360px;overflow:auto;display:grid;gap:8px">${enemyNames.map((n,i)=>{const [hp,sp,dm,rw,ar]=enemyStats[i];return `<div style="display:flex;gap:10px;align-items:center;padding:8px;border:1px solid #305040;border-radius:8px;background:#0a1d18"><img src="assets/${enemySprites[i]}.png" width="42" height="42" alt=""><div><b>${n}</b> <small style="color:#f2c76e">(${enemyTags[i]})</small><br><small>HP ${hp} · Tốc ${sp} · Giáp ${ar}% · ST ${dm} · +${rw} SK</small><br><small style="color:#89e0a6">Mẹo: ${enemyTips[i]}</small></div></div>`}).join('')}</div>`
  : `<div style="max-height:360px;overflow:auto;display:grid;gap:8px">${names.map((n,i)=>`<div style="padding:10px;border:1px solid #305040;border-radius:8px;background:#0a1d18"><b>${n}</b> <small style="color:#f2c76e">(${cost[i]} SK · Nâng: ${up[i][0]} / ${up[i][1]})</small><br><small><b>A — ${branchNames[i][0]}:</b> ${branchDesc[i][0]}</small><br><small><b>B — ${branchNames[i][1]}:</b> ${branchDesc[i][1]}</small></div>`).join('')}<div style="padding:10px;border:1px solid #78f5d4;border-radius:8px;background:#0a221d"><b style="color:#78f5d4">Thực Vật Thích Nghi (3 Bậc: 12 / 30 / 60 XP)</b><br><small>Mỗi tháp tự học và chuyển hướng theo địch gặp nhiều nhất: Phá Giáp (Xe Ủi) · Phản Xạ (Scout/Drone) · Kháng Nhiễu (Jammer) · Diệt Boss (Titan) · Cộng Sinh (Hoa Sinh Khí).</small></div></div>`;
 openModal('SỔ TAY ĐẠI NGÀN',tab===0?'Địch & Boss (9)':'Tháp & Tiến hóa (5)',body,[{label:'Địch & Boss',primary:tab===0,run:()=>openBestiary(0)},{label:'Tháp & Tiến hóa',primary:tab===1,run:()=>openBestiary(1)},{label:'Đóng',run:closeModal}],()=>{if(wasPlaying&&state.phase===2)command('pause')});
}
$('sound').onclick=()=>{soundOn=!soundOn;$('sound').textContent='Âm thanh: '+(soundOn?'bật':'tắt');if(soundOn)music.play().catch(()=>{});else music.pause()};$('help').onclick=()=>{if(!ready)return;const wasPlaying=mode==='play'&&state.phase<2;if(wasPlaying)command('pause');openModal('CẨM NANG NGƯỜI GÁC RỪNG','Đánh thức người bảo vệ.','<p>Chọn tháp ở thanh dưới (phím 1–5), rồi nhấp ô xanh để trồng. Quả Nổ dùng ô vàng. Ô tím bị ô nhiễm không thể xây.</p><p>Nhấp một tháp để nâng cấp, đổi ưu tiên hoặc bán. Dùng Nấm Băng cùng Cây Độc để giữ địch trong vùng bắn.</p><p>Sinh Khí chỉ tự hồi trong wave. Sửa cây giữa wave. Kỹ năng mở từ màn 3 (Q / W / E); Space bắt đầu wave.</p><p>Chuột phải để hủy; Esc hủy thao tác hoặc tạm dừng. Mỗi màn có ba sao nếu giữ ít nhất 80% HP cây.</p>',[{label:'Đã hiểu',primary:true,run:closeModal}],()=>{if(wasPlaying&&state.phase===2)command('pause')})};
function upgrades(){openModal('PHÚC LÀNH CỦA ĐẠI NGÀN',available()+' sao khả dụng','<p>Dùng sao tốt nhất để mở nâng cấp vĩnh viễn. Mỗi nhánh chỉ mua một lần.</p>',['Tấn công +10% sát thương','Phòng thủ +20 HP cây','Kinh tế +30 Sinh Khí đầu màn'].map((n,i)=>({label:n+(save.upgrades[i]?' · Đã mua':' · 3 sao'),run:()=>{persist(invoke('Command','buy',i,0,0,0));upgrades();renderChapters()}})))}$('upgrade-menu').onclick=upgrades;
window.addEventListener('keydown',e=>{if(!ready)return;if(e.key==='Escape'){if(!$('modal').hidden){closeModal();return}if(mode!=='play')return;if(choice>=0||skill>=0||selected>=0){choice=skill=selected=-1;renderHud()}else pause();return}if(mode!=='play'||!$('modal').hidden||!state||state.phase>1)return;if(e.key>='1'&&e.key<='5'){const i=Number(e.key)-1;if(towerUnlocked(i)){choice=choice===i?-1:i;skill=selected=-1;renderHud()}}else if(e.key===' '&&state.phase===0){e.preventDefault();startOrAdvanceWave()}else if(e.key==='q'||e.key==='Q'){if(level.index>=3&&state.phase===1&&state.cooldowns[0]<=0&&state.energy>=skillCost[0]){skill=skill===0?-1:0;choice=selected=-1;renderHud()}}else if(e.key==='w'||e.key==='W'){if(level.index>=4&&state.phase===1&&state.cooldowns[1]<=0&&state.energy>=skillCost[1]){skill=skill===1?-1:1;choice=selected=-1;renderHud()}}else if(e.key==='f'||e.key==='F'){toggleSpeed()}else if(e.key==='e'||e.key==='E'){if(level.index>=5&&state.phase===1&&state.cooldowns[2]<=0&&state.energy>=skillCost[2]){command('skill',2);sound('wave')}}});
document.addEventListener('visibilitychange',()=>{if(document.hidden&&ready&&mode==='play'&&state.phase<2&&$('modal').hidden)pause()});
function loop(now){const delta=lastTime?(now-lastTime)/1000:0;lastTime=now;if(ready&&mode==='play'){
acc+=delta;if(acc>=1/30){if($('modal').hidden&&state.phase<2){try{setState(invoke('Frame',Math.min(acc,.2)*gameSpeed))}catch(error){mode='error';openModal('KHÔNG THỂ TIẾP TỤC','Phiên chơi gặp lỗi.','<p>Hãy tải lại trang để khởi động. Tiến trình các chương đã hoàn thành vẫn được giữ.</p>');console.error(error)}}acc=0}draw()}requestAnimationFrame(loop)}
window.guardian={boot:async()=>{try{for(const name of [...sprites,...enemySprites,'battlefield-painted','turrets-painted','props-painted','fx-spritesheet','ancient','kenney_20','kenney_22','kenney_130','kenney_131','kenney_136','kenney_245','kenney_246','kenney_249','kenney_250','kenney_270','kenney_271','kenney_296']){const im=new Image();im.src='assets/'+name+'.png';image[name]=im;if(name==='turrets-painted')image.painted=im}let raw='{}';try{raw=localStorage.getItem(SAVE_KEY)||'{}';JSON.parse(raw)}catch{try{raw=localStorage.getItem(BAK_KEY)||'{}';JSON.parse(raw);toast('Đã khôi phục tiến trình từ bản sao lưu.')}catch{raw='{}'}}persist(invoke('Init',raw));ready=true;$('loading').hidden=true;showMenu();requestAnimationFrame(loop)}catch(error){$('load-text').textContent='Không thể khởi động. Hãy tải lại trang hoặc thử Chrome/Edge mới nhất.';console.error(error)}},getState:()=>state,getVfxStats:()=>combatVfx.stats()};
})();
