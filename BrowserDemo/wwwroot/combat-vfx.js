'use strict';
// Presentation only: listens to actual tower shot counters, never applies damage.
window.GuardianCombatVfx=class {
 constructor(){this.reset()}
 reset(){
  this.shots=new Map();this.levels=new Map();this.adaptKey=new Map();this.plantBorn=new Map();this.bloomClock=new Map();
  this.enemyHp=new Map();this.enemyPos=new Map();this.enemyKind=new Map();this.enemyFlip=new Map();
  this.flashUntil=new Map();this.dmgPopupAt=new Map();this.seenSkills=new Set();
  this.bursts=[];this.skillBursts=[];this.deaths=[];this.popups=[];
  this.time=0;this.emitted=0;this.drawn=0;this.lastWave=0;this.waveBannerAt=-10;this.waveBannerTitle='';this.waveBannerSub='';
 }
 sync(state,level){
  if(!state)return;
  this.time=state.elapsed||0;
  const towers=state.towers||[],pads=level?.pads||[],effects=state.effects||[],enemies=state.enemies||[];
  const active=new Set(towers.map(t=>t.pad));
  for(const key of this.shots.keys())if(!active.has(key)){this.shots.delete(key);this.levels.delete(key);this.adaptKey.delete(key);this.plantBorn.delete(key);this.bloomClock.delete(key);}

  if((state.wave||0)>this.lastWave){
   this.lastWave=state.wave;this.waveBannerAt=this.time;
   this.waveBannerTitle=`ĐỢT TẤN CÔNG ${state.wave} / 5`;
   this.waveBannerSub=state.wave===5?(level?.index===5?'CẢNH BÁO: TITAN LUMBER-X TIẾN VÀO RỪNG!':'Đợt cuối cùng • Giữ vững phòng tuyến!'):`Bảo vệ Cây Mẹ • ${state.remaining||0} mục tiêu`;
  }

  for(const t of towers){
   const padPos=pads[t.pad]?.position;
   const prevLvl=this.levels.get(t.pad);
   if(prevLvl===undefined){
    this.levels.set(t.pad,t.level||1);this.plantBorn.set(t.pad,this.time);
    this.adaptKey.set(t.pad,((t.adaptation||0)<<4)|(t.adaptationTier||0));
    if(padPos)this.skillBursts.push({kind:30,pos:{x:(padPos.x+.5)*60,y:(padPos.y+.5)*60},born:this.time,dur:.45});
   }else{
    if((t.level||1)>prevLvl){
     this.levels.set(t.pad,t.level);this.plantBorn.set(t.pad,this.time);
     if(padPos){
      const gp={x:(padPos.x+.5)*60,y:(padPos.y+.5)*60};
      this.skillBursts.push({kind:31,pos:gp,born:this.time,dur:.5});
      this.popups.push({x:gp.x,y:gp.y-38,text:`CẤP ${t.level}!`,color:'#f8d975',born:this.time,dur:.95});
     }
    }
    const ak=((t.adaptation||0)<<4)|(t.adaptationTier||0),prevAk=this.adaptKey.get(t.pad);
    if(prevAk!==undefined&&(t.adaptationTier||0)>0&&ak!==prevAk&&padPos){
     const aNames=['','PHÁ GIÁP','PHẢN XẠ','KHÁNG NHIỄU','DIỆT BOSS','CỘNG SINH'];
     const rom=t.adaptationTier===1?'I':t.adaptationTier===2?'II':'III';
     const gp={x:(padPos.x+.5)*60,y:(padPos.y+.5)*60};
     this.skillBursts.push({kind:32,pos:gp,born:this.time,dur:.65});
     this.popups.push({x:gp.x,y:gp.y-50,text:`THÍCH NGHI: ${aNames[t.adaptation]||''} ${rom}!`,color:'#78f5d4',born:this.time,dur:1.25});
    }
    this.adaptKey.set(t.pad,ak);
   }

   if(t.kind===2&&padPos){
    const prevClock=this.bloomClock.get(t.pad)??(t.clock||0);
    this.bloomClock.set(t.pad,t.clock||0);
    if((t.clock||0)<prevClock-.5){
     const gain=[15,20,30][(t.level||1)-1]||15;
     const gp={x:(padPos.x+.5)*60,y:(padPos.y+.5)*60};
     this.skillBursts.push({kind:13,pos:gp,born:this.time,dur:.7});
     this.popups.push({x:gp.x,y:gp.y-38,text:`+${gain}`,color:'#f5d466',born:this.time,dur:1.0});
    }
   }

   const previous=this.shots.get(t.pad)||0;this.shots.set(t.pad,t.shots);
   if(t.shots<=previous||t.kind===2||!padPos)continue;
   const fx=[...effects].reverse().find(f=>(f.kind===t.kind||t.kind===3&&f.kind===14)&&Math.hypot(f.from.x-padPos.x,f.from.y-padPos.y)<.1);
   if(!fx)continue;
   this.bursts.push({pad:t.pad,kind:t.kind,from:{x:(padPos.x+.5)*60,y:(padPos.y+.5)*60-30},to:{x:(fx.to.x+.5)*60,y:(fx.to.y+.5)*60},born:this.time,seed:t.shots*17+t.pad});
   this.emitted++;
  }

  // Skill / Shockwave / Harvest effects (keyed safely to avoid duplicates)
  for(const fx of effects){
   if(fx.kind!==10&&fx.kind!==11&&fx.kind!==12)continue;
   const key=`${fx.kind}:${fx.to.x.toFixed(2)}:${fx.to.y.toFixed(2)}:${Math.round((this.time-(fx.life||0))*5)}`;
   if(this.seenSkills.has(key))continue;
   this.seenSkills.add(key);
   this.skillBursts.push({kind:fx.kind,pos:{x:(fx.to.x+.5)*60,y:(fx.to.y+.5)*60},born:this.time,dur:.85});
  }
  if(this.seenSkills.size>60){const arr=[...this.seenSkills].slice(-30);this.seenSkills=new Set(arr);}

  // Enemy facing, hit-flash, damage popups, and death ghosts
  const alive=new Set();
  for(const e of enemies){
   alive.add(e.id);
   const oldPos=this.enemyPos.get(e.id);
   if(oldPos){const dx=e.position.x-oldPos.x;if(Math.abs(dx)>.001)this.enemyFlip.set(e.id,dx<0);}
   else if(level?.routes?.[e.route||0]?.points?.length>1){const pts=level.routes[e.route||0].points;this.enemyFlip.set(e.id,pts[1].x<pts[0].x);}
   this.enemyPos.set(e.id,{x:e.position.x,y:e.position.y});
   this.enemyKind.set(e.id,e.kind);

   const oldHp=this.enemyHp.get(e.id);
   if(oldHp!==undefined&&e.hp<oldHp-.1){
    this.flashUntil.set(e.id,this.time+.11);
    const dmg=oldHp-e.hp,lastPop=this.dmgPopupAt.get(e.id)??-10;
    if(this.time-lastPop>.28&&dmg>=2&&this.popups.length<45){
     this.dmgPopupAt.set(e.id,this.time);
     this.popups.push({x:(e.position.x+.5)*60+(((e.id*7)%5)-2)*3,y:(e.position.y+.5)*60-28,text:`-${Math.round(dmg)}`,color:e.poisonTime>0?'#b5f57a':'#faf3db',born:this.time,dur:.65});
    }
   }
   this.enemyHp.set(e.id,e.hp);
  }
  for(const id of this.enemyHp.keys()){
   if(!alive.has(id)){
    const lp=this.enemyPos.get(id),lk=this.enemyKind.get(id);
    if(lp&&Math.hypot(lp.x-19,lp.y-5)>.35){
     this.deaths.push({kind:lk,x:(lp.x+.5)*60,y:(lp.y+.5)*60,born:this.time,dur:.35,flip:!!this.enemyFlip.get(id)});
     const rewards=[5,10,8,30,15,50,70,80,200];
     const rw=rewards[lk]||5;
     if(this.popups.length<48)this.popups.push({x:(lp.x+.5)*60,y:(lp.y+.5)*60-26,text:`+${rw}`,color:'#f7d469',born:this.time,dur:.85});
    }
    this.enemyHp.delete(id);this.enemyPos.delete(id);this.enemyKind.delete(id);this.enemyFlip.delete(id);this.flashUntil.delete(id);this.dmgPopupAt.delete(id);
   }
  }

  this.bursts=this.bursts.filter(b=>this.time-b.born<.7).slice(-100);
  this.skillBursts=this.skillBursts.filter(s=>this.time-s.born<s.dur).slice(-40);
  this.deaths=this.deaths.filter(d=>this.time-d.born<d.dur).slice(-30);
  this.popups=this.popups.filter(p=>this.time-p.born<p.dur).slice(-48);
 }
 recoil(pad){const b=this.bursts.findLast(b=>b.pad===pad&&this.time-b.born<.14);return b?Math.sin((this.time-b.born)/.14*Math.PI)*5:0}
 scaleForPad(pad){
  const born=this.plantBorn.get(pad);if(born===undefined)return{sx:1,sy:1};
  const age=this.time-born;if(age<0||age>=.38)return{sx:1,sy:1};
  const t=age/.38,w=Math.sin(t*Math.PI*2.5)*(1-t)*.24;
  return{sx:1-w,sy:1+w};
 }
 isFlashing(id){const u=this.flashUntil.get(id);return u!==undefined&&this.time<u}
 isFlipped(id){return !!this.enemyFlip.get(id)}
 draw(ctx,fxSheet=null){
  this.drawn=0;
  for(const b of this.bursts){
   const age=this.time-b.born;if(age<0||age>.7)continue;
   this.drawn++;ctx.save();
   const color=b.kind===1?'#8de8ff':b.kind===4?'#a9f36b':b.kind===3?'#ffb46c':'#e8ef9e';
   ctx.globalCompositeOperation='lighter';ctx.strokeStyle=color;ctx.fillStyle=color;ctx.shadowColor=color;
   if(b.kind===3){
    const t=age/.7,alpha=1-t;ctx.globalAlpha=alpha;ctx.shadowBlur=16;ctx.lineWidth=5*(1-t)+1;
    ctx.beginPath();ctx.arc(b.from.x,b.from.y+30,15+t*100,0,Math.PI*2);ctx.stroke();
    if(fxSheet?.complete&&fxSheet.naturalWidth){const fr=Math.min(3,Math.floor(t*4)),sz=110+t*70;ctx.drawImage(fxSheet,fr*256,256,256,256,b.from.x-sz/2,b.from.y+30-sz/2,sz,sz);}
    this.sparks(ctx,{x:b.from.x,y:b.from.y+30},age,20,color,b.seed,120);
    ctx.restore();continue;
   }
   const flight=.28,t=Math.min(1,age/flight),dx=b.to.x-b.from.x,dy=b.to.y-b.from.y,len=Math.hypot(dx,dy)||1,x=b.from.x+dx*t,y=b.from.y+dy*t-(b.kind===4?Math.sin(t*Math.PI)*22:0);
   if(age<.12){ctx.globalAlpha=1-age/.12;ctx.shadowBlur=22;ctx.beginPath();ctx.arc(b.from.x,b.from.y,6+age*45,0,Math.PI*2);ctx.fill();ctx.globalAlpha=1}
   if(age<=flight){
    ctx.shadowBlur=12;ctx.lineWidth=b.kind===1?4:3;ctx.beginPath();ctx.moveTo(x-dx/len*24,y-dy/len*24);ctx.lineTo(x,y);ctx.stroke();
    ctx.save();ctx.translate(x,y);ctx.rotate(Math.atan2(dy,dx));
    if(b.kind===4){ctx.beginPath();ctx.ellipse(0,0,8,5,0,0,Math.PI*2);ctx.fill()}
    else{ctx.beginPath();ctx.moveTo(10,0);ctx.lineTo(-7,-5);ctx.lineTo(-3,0);ctx.lineTo(-7,5);ctx.closePath();ctx.fill()}
    ctx.restore();
   }else{
    const hit=age-flight,ht=Math.min(1,hit/.42);ctx.globalAlpha=Math.max(0,1-ht);ctx.shadowBlur=12;ctx.lineWidth=2;
    ctx.beginPath();ctx.arc(b.to.x,b.to.y,5+hit*(b.kind===1?75:45),0,Math.PI*2);ctx.stroke();
    if(fxSheet?.complete&&fxSheet.naturalWidth&&(b.kind===1||b.kind===4)){const fr=Math.min(3,Math.floor(ht*4)),row=b.kind===1?2:3,sz=60+ht*24;ctx.drawImage(fxSheet,fr*256,row*256,256,256,b.to.x-sz/2,b.to.y-sz/2,sz,sz);}
    this.sparks(ctx,b.to,hit,b.kind===1?12:8,color,b.seed,55);
    if(b.kind===1){ctx.translate(b.to.x,b.to.y);for(let i=0;i<6;i++){ctx.rotate(Math.PI/3);ctx.beginPath();ctx.moveTo(0,0);ctx.lineTo(0,15+hit*25);ctx.stroke()}}
   }
   ctx.restore();
  }
 }
 drawExtras(ctx,image,enemySprites,nowSec){
  // Skill bursts & plant rings
  for(const s of this.skillBursts){
   const t=Math.min(1,(this.time-s.born)/s.dur);
   ctx.save();ctx.globalAlpha=1-t;ctx.lineWidth=2.5;
   const col=s.kind===32?'#78f5d4':s.kind===10?'#7ee3ff':s.kind===11?'#75eb92':s.kind===12?'#ff863d':s.kind===13||s.kind===31?'#f7d66b':'#84e69f';
   const maxR=s.kind===10?180:s.kind===11?120:s.kind===12?180:s.kind===32?68:52;
   ctx.strokeStyle=col;ctx.beginPath();ctx.arc(s.pos.x,s.pos.y,12+t*maxR,0,Math.PI*2);ctx.stroke();
   if(s.kind===10){
    for(let i=0;i<8;i++){const a=i*Math.PI*.25,d=(.2+(i%3)*.28)*140,rx=s.pos.x+Math.cos(a)*d,ry=s.pos.y+Math.sin(a)*d-(1-t)*28;ctx.beginPath();ctx.moveTo(rx,ry);ctx.lineTo(rx-3,ry+12);ctx.stroke();}
   }
   ctx.restore();
  }
  // Death dissolve ghosts
  for(const d of this.deaths){
   const t=Math.min(1,(this.time-d.born)/d.dur),im=image[enemySprites[d.kind]];
   if(!im?.complete||!im.naturalWidth)continue;
   const size=(d.kind===8?106:d.kind>=5?80:50)*(1-t*.45);
   ctx.save();ctx.globalAlpha=(1-t)*.85;ctx.translate(d.x,d.y);if(d.flip)ctx.scale(-1,1);
   ctx.drawImage(im,-size/2,-size/2,size,size);ctx.restore();
  }
  // Floating popups
  ctx.save();ctx.font='bold 14px Guardian,system-ui,sans-serif';ctx.textAlign='center';
  for(const p of this.popups){
   const t=Math.min(1,(this.time-p.born)/p.dur),alpha=t<.7?1:Math.max(0,1-(t-.7)/.3),py=p.y-t*28;
   ctx.globalAlpha=alpha;ctx.fillStyle='#06120e';ctx.fillText(p.text,p.x+1,py+1);ctx.fillStyle=p.color;ctx.fillText(p.text,p.x,py);
  }
  ctx.restore();
  // Wave banner
  const bAge=this.time-this.waveBannerAt;
  if(bAge>=0&&bAge<2.4){
   const alpha=bAge<.3?bAge/.3:bAge>1.8?(2.4-bAge)/.6:1,y=22-(1-Math.min(1,bAge/.25))*10;
   ctx.save();ctx.globalAlpha=alpha;ctx.fillStyle='rgba(10,25,21,.9)';ctx.strokeStyle='#d6b468';ctx.lineWidth=1.5;
   ctx.beginPath();ctx.roundRect(350,y,500,66,10);ctx.fill();ctx.stroke();
   ctx.textAlign='center';ctx.fillStyle='#f5d684';ctx.font='bold 19px Guardian,system-ui,sans-serif';ctx.fillText(this.waveBannerTitle,600,y+28);
   ctx.fillStyle='#b8dfc8';ctx.font='12px Guardian,system-ui,sans-serif';ctx.fillText(this.waveBannerSub,600,y+49);
   ctx.restore();
  }
 }
 sparks(ctx,p,t,n,color,seed,speed){ctx.fillStyle=color;for(let i=0;i<n;i++){const a=i/n*Math.PI*2+seed*.7,d=t*speed*(.5+(i%4)*.2);ctx.beginPath();ctx.arc(p.x+Math.cos(a)*d,p.y+Math.sin(a)*d+t*t*45,Math.max(.5,3-t*4),0,Math.PI*2);ctx.fill()}}
 stats(){return {emitted:this.emitted,active:this.bursts.length,drawn:this.drawn,time:this.time}}
};
