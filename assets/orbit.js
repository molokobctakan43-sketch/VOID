'use strict';
const shapes={none:'Выкл.',saturn:'Сатурн',hole:'Чёрная дыра',galaxy:'Галактика',sphere:'Сфера',dna:'ДНК',wave:'Волна',cube:'Куб',stars:'Созвездия',griffith:'Гриффит',custom:'Своя картинка'};
const skyStart={profile:'saturn',scene:'none',wall:'none',speed:60,density:950,size:1.4,glow:24,
  tint:'#bcb7e5',direction:1,fps:30,mouse:true,burst:true,cycle:true,saver:false};
let sky={},art='',sparks=[],previousXP=-1,cosmos=[],frameId,skyClock=0,stamp=0;
const drawings=new Map();
function dotCloud(source){
  return new Promise(resolve=>{
    const image=new Image();
    image.onload=()=>{
      const c=document.createElement('canvas');c.width=c.height=176;
      const context=c.getContext('2d');
      const ratio=Math.min(176/image.width,176/image.height);
      const w=image.width*ratio,h=image.height*ratio;
      context.drawImage(image,(176-w)/2,(176-h)/2,w,h);
      const data=context.getImageData(0,0,176,176).data,points=[];
      for(let n=0;n<data.length;n+=4){
        if(data[n+3]<100)continue;
        const light=(data[n]+data[n+1]+data[n+2])/765;
        if(light>.974&&source.startsWith('data:image/png'))continue;
        points.push({x:(n/4%176-88)/88,y:(Math.floor(n/704)-88)/88,z:light*.12,c:'rgb('+data[n]+','+data[n+1]+','+data[n+2]+')'});
      }
      let seed=444;
      for(let i=points.length-1;i>0;i--){
        seed=seed*16807%2147483647;const j=seed%(i+1);[points[i],points[j]]=[points[j],points[i]];
      }
      resolve(points);
    };
    image.onerror=()=>resolve([]);image.src=source;
  })
}
function particle(kind,i,t){
  const turn=Math.PI*2,a=i*2.3999632+t,r=(i*.61803398875)%1,b=(i*.754877666)%1;
  let x,y,z;
  if(kind==='saturn'){
    if(i%5<3){
      const h=r*2-1,s=Math.sqrt(1-h*h);
      x=.61*s*Math.cos(a);y=.61*h;z=.61*s*Math.sin(a);
      return [x,y,z,.16+.55*Math.max(0,z-x-y)+.27*Math.sin(41*y+Math.cos(a)*.4)]
    }
    const radius=.76+.35*r+(r>.63?.04:0),theta=a+t*(1-r);
    x=radius*Math.cos(theta);z=radius*Math.sin(theta);y=z*.19+(b-.5)*.015;
  }else if(kind==='hole'||kind==='galaxy'){
    const d=kind==='hole'?.3+.8*r:Math.sqrt(r);
    const angle=kind==='hole'?a+t/d:i%4*turn/4+7*d+t+(b-.5)*.65;
    x=d*Math.cos(angle);z=d*Math.sin(angle);y=z*(kind==='hole'?.24:.65)+(b-.5)*.1;
    if(kind==='hole'&&z<0)y-=.33*Math.exp(-x*x*10);
  }else if(kind==='sphere'){
    y=(r*2-1)*.8;const radius=Math.sqrt(Math.max(0,.64-y*y))*(1+.07*Math.sin(t*3+i*.01));
    x=radius*Math.sin(a);z=radius*Math.cos(a);
  }else if(kind==='cube'){
    const j=i%3,points=[.58*(i%2?1:-1),.58*(Math.floor(i/2)%2?1:-1),1.16*r-.58];
    x=points[j];y=points[(j+1)%3];z=points[(j+2)%3];
    const c=Math.cos(t),s=Math.sin(t);[x,z]=[x*c-z*s,x*s+z*c];[y,z]=[y*.88-z*.475,y*.475+z*.88]
  }else if(kind==='dna'){
    y=2*r-1;const angle=y*6+t+(i%2)*Math.PI;
    const d=i%7===0?b*.48:.48;x=d*Math.sin(angle);z=d*Math.cos(angle);
  }else if(kind==='wave'){
    x=r*2-1;z=b*2-1;y=.18*Math.sin(x*6+z*2+t*2)+.15*Math.cos(z*5-t)+z*.36
  }else{
    x=2.4*((r+t*.006+10)%1)-1.2;y=b*2-1;z=Math.sin(i+t);
  }
  return [x,y,z,Math.min(1,.65+z*.3)];
}
function renderObject(ctx,kind,t,point){
  const w=ctx.canvas.width,h=ctx.canvas.height,c=sky.tint;
  ctx.clearRect(0,0,w,h);
  if(kind==='none')return;
  const radius=Math.min(w,h)*.433;
  const portrait=kind==='griffith'||kind==='custom'||kind==='draft';
  const image=drawings.get(kind)||[];
  const count=Math.min(portrait?image.length:Infinity,Math.round(sky.density*(portrait?6:1)*(sky.saver?.5:1)));
  ctx.save();ctx.translate(w*.5,h*.5);ctx.scale(radius,radius);
  const glow=ctx.createRadialGradient(0,0,.1,0,0,1.15);
  glow.addColorStop(0,c);glow.addColorStop(1,c+'00');ctx.globalAlpha=sky.glow/140;ctx.fillStyle=glow;ctx.fillRect(-1.2,-1.2,2.4,2.4);
  if(['saturn','galaxy','hole'].includes(kind))ctx.rotate(-.38);
  const objects=[];
  const scatter=sky.cycle?Math.pow((1+Math.cos(t*.6+Math.PI))*.5,12):0;
  const side=kind==='stars'?Math.max(1,w/h):1,vertical=kind==='stars'?Math.max(1,h/w):1;
  for(let i=0;i<count;i++){
    let x,y,z,light,color=c;
    if(portrait){
      const p=image[i],dist=scatter*(i%31)/17;
      x=p.x+dist*Math.cos(i*12+t);y=p.y+dist*Math.sin(i*12+t);
      z=p.z;light=.95;color=p.c;
    }else{
      [x,y,z,light]=particle(kind,i,t);
      if(kind==='saturn'&&z<0&&x*x+y*y<.3721)continue;
      if(kind==='hole'&&x*x+y*y<.079)continue;
    }
    x*=side;y*=vertical;
    if(sky.mouse&&point){
      const dx=x-point.x,dy=y-point.y,force=Math.max(0,1-Math.hypot(dx,dy)/.32);
      x+=dx*force*1.2;y+=dy*force*1.2
    }
    if(kind==='stars'&&i<75){
      ctx.globalAlpha=.32;ctx.strokeStyle=c;ctx.lineWidth=.005;
      for(const p of objects)if((p.x-x)**2+(p.y-y)**2<.09){
        ctx.beginPath();ctx.moveTo(p.x,p.y);ctx.lineTo(x,y);ctx.stroke()
      }
      objects.push({x,y})
    }
    ctx.fillStyle=color;ctx.globalAlpha=Math.max(.06,Math.min(1,light));
    const size=sky.size*(portrait?.023:.013)*(1+z*.32);
    ctx.fillRect(x-size/2,y-size/2,size,size)
  }
  if(kind==='griffith'){
    for(let i=0;i<16;i++){
      const x=.85*Math.sin(i*3.7+t*.52),y=(i*.618+t*.17+100)%2.4-1.2;
      ctx.save();ctx.translate(x,y);ctx.rotate(Math.sin(i+t)*1.3);
      ctx.globalAlpha=.74;ctx.fillStyle='#f5f4ff';ctx.beginPath();
      ctx.moveTo(0,-.09);ctx.quadraticCurveTo(.053,0,0,.09);ctx.quadraticCurveTo(-.022,0,0,-.09);ctx.fill();ctx.restore()
    }
  }
  ctx.restore()
}
function tickSky(now){
  frameId=0;
  if(document.hidden||!cosmos.length)return;
  const delay=1000/(sky.saver?12:sky.fps);
  if(now-stamp>=delay-1){
    skyClock+=Math.min(now-stamp,100)*sky.speed*.000011*sky.direction;stamp=now;
    for(const obj of cosmos){
      const node=obj.canvas,rect=node.getBoundingClientRect();
      if(rect.bottom<0||rect.top>innerHeight||!rect.width)continue;
      const scale=Math.min(2,devicePixelRatio,1450/Math.max(rect.width,rect.height));
      const w=Math.round(rect.width*scale),h=Math.round(rect.height*scale);
      if(node.width!==w||node.height!==h){node.width=w;node.height=h}
      renderObject(obj.ctx,obj.kind,skyClock,obj.point);
    }
  }
  if(sky.speed>0)frameId=requestAnimationFrame(tickSky);
}
function startSky(){
  cancelAnimationFrame(frameId);stamp=0;cosmos=[];
  const scene=cardNode('scene');scene.hidden=sky.scene==='none';
  const profile=cardNode('profile').querySelector('canvas');
  profile.hidden=sky.profile==='none';
  for(const [node,k] of [[profile,'profile'],[$('stage'),'scene'],[$('wallpaper'),'wall']]){
    node.hidden=sky[k]==='none';
    if(node.hidden)continue;
    const obj={canvas:node,kind:sky[k],ctx:node.getContext('2d'),point:null};cosmos.push(obj);
    node.onpointermove=e=>{
      const r=node.getBoundingClientRect(),l=Math.min(r.width,r.height)*.433;
      obj.point={x:(e.clientX-r.left-r.width/2)/l,y:(e.clientY-r.top-r.height/2)/l}
    };
    node.onpointerleave=node.onpointerup=()=>obj.point=null;
  }
  frameId=requestAnimationFrame(tickSky)
}
function awardEffect(total){
  if(previousXP>=0&&total>previousXP&&sky.burst&&!sky.saver){
    const host=$('xp');
    for(let n=0;n<22;n++){
      const s=el('i','xpSpark');host.append(s);
      const end='translate('+Math.cos(n*2.4)*(40+n*2)+'px,'+(Math.sin(n*2.4)*62-26)+'px) scale(.2)';
      s.animate([{transform:'translate(0,0)',opacity:1},{transform:end,opacity:0}],{duration:800+n*8,easing:'ease-out'}).onfinish=()=>s.remove()
    }
  }
  previousXP=total
}
function orbitEditor(){
  dialog('Живые объекты');
  const host=$('content'),draft={...sky};
  let source=art,choice='profile',previewId=0,cloud=drawings.get('custom');
  const canvas=el('canvas','sampleSky');canvas.width=560;canvas.height=250;host.append(canvas);
  const context=canvas.getContext('2d');
  let sampleTime=-100;
  const sample=now=>{
    if(!host.contains(canvas)||!$('modal').open)return;
    if(now-sampleTime<1000/(draft.saver?12:draft.fps)){previewId=requestAnimationFrame(sample);return}
    sampleTime=now;
    const old=sky;sky=draft;
    renderObject(context,draft[choice]==='custom'&&source!==art?'draft':draft[choice],now*.000011*draft.speed*draft.direction,null);sky=old;
    previewId=requestAnimationFrame(sample)
  };
  previewId=requestAnimationFrame(sample);
  $('modal').addEventListener('close',()=>cancelAnimationFrame(previewId),{once:true});
  const pickers={};
  for(const [k,label] of [['profile','Досье'],['scene','Отдельный виджет'],['wall','Живые обои']]){
    pickers[k]=chooseOption(host,label,shapes,draft[k],v=>{draft[k]=v;choice=k});
  }
  const file=el('input');file.hidden=true;file.type='file';file.accept='image/*';
  const status=el('small','warning');
  file.onchange=async()=>{
    try{
      const pic=await photoCopy(file.files[0]);cloud=await dotCloud(pic);
      drawings.set('draft',cloud);source=pic;draft.scene='custom';choice='scene';pickers.scene.value='custom';
      status.textContent='Фотография подготовлена'
    }catch{status.textContent='Не удалось прочитать фото'}
  };
  host.append(file,btn('＋ Фото в частицы','Фото в частицы',()=>file.click(),'secondary'),status);
  const color=el('input');color.type='color';color.value=draft.tint;color.oninput=()=>draft.tint=color.value;
  const label=el('label','', 'Цвет частиц');label.append(color);host.append(label);
  for(const [k,name,min,max,step] of [['speed','Скорость',0,150,5],['size','Размер',.5,4,.1],['density','Количество',150,3200,50],['glow','Свечение',0,100,5],['fps','Кадров/с',10,60,5]])
    inputRange(host,name,draft[k],min,max,step,v=>draft[k]=v);
  flag(host,'Обратное вращение',draft.direction<0,v=>draft.direction=v?-1:1);
  for(const [k,title] of Object.entries({mouse:'Реакция на касания и мышь',cycle:'Распад портрета и сборка',burst:'Частицы при получении XP',saver:'Экономия заряда · 12 кадров/с'}))
    flag(host,title,draft[k],v=>draft[k]=v);
  const preset=el('div','photoTools');
  for(let i=1;i<=3;i++){
    const k='preset'+i;
    preset.append(btn('Запомнить '+i,'Сохранить пресет '+i,async()=>{await persist('presets',k,draft);status.textContent='Сохранено в слот '+i}),
      btn('Применить '+i,'Загрузить пресет '+i,async()=>{
        const p=await setting('presets',k,{});if(!p.profile){status.textContent='Слот пуст';return}
        if(Object.values(p).includes('custom')&&!source){status.textContent='Сначала выберите фото';return}
        Object.assign(draft,p);await save()
      }))
  }
  host.append(preset);
  async function save(){
    if(Object.values(draft).includes('custom')&&!source){status.textContent='Выберите фотографию';return}
    if(source!==art)await db.saveWidget('particles','art',{},source);
    if(cloud)drawings.set('custom',cloud);art=source;
    await persist('interface','sky',draft);sky=draft;closeModal();startSky();await placeBoard();
  }
  const foot=el('div','editorFoot');
  foot.append(btn('Выключить всё','Выключить анимации',async()=>{draft.scene=draft.profile=draft.wall='none';draft.burst=false;await save()}),
    btn('Применить','Сохранить эффекты',save,'primary'));host.append(foot);
}
async function initOrbit(){
  const wall=el('canvas');wall.id='wallpaper';document.body.prepend(wall);
  sky=await setting('interface','sky',{...skyStart,speed:matchMedia('(prefers-reduced-motion: reduce)').matches?0:60});
  const images=await db.widgets('particles');art=images[0]?.photo||'';
  drawings.set('griffith',await dotCloud('data:image/png;base64,'+media.portrait));
  if(art)drawings.set('custom',await dotCloud(art));
  $('sceneEdit').onclick=$('orbitBtn').onclick=orbitEditor;
  previousXP=parseInt($('xp').textContent)||0;
  startSky();document.addEventListener('visibilitychange',()=>{if(!document.hidden)startSky()});
}