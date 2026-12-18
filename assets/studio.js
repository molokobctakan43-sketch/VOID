'use strict';
const typeNames=media.fonts.map(f=>f[0]);
const available=new Map(), pendingFaces=new Map();
let face={index:0,weight:400,spacing:0,zoom:100,glow:0}, board={},editing=false;
const boardNode=()=>document.querySelector('.grid');
const cardNode=id=>boardNode().querySelector('.'+id);
const setting=async (scope,key,initial)=>{
  const row=(await db.widgets(scope)).find(x=>x.id===key);
  return row?{...initial,...JSON.parse(row.style)}:JSON.parse(JSON.stringify(initial));
};
const persist=(scope,key,value)=>db.saveWidget(scope,key,value,'');
function inputRange(parent,text,value,min,max,step,callback){
  const wrap=el('label','slider'),line=el('span','row',text),read=el('output','',value),input=el('input');
  input.type='range';Object.assign(input,{min,max,step,value});
  input.oninput=()=>{read.textContent=input.value;callback(+input.value)};
  line.append(read);wrap.append(line,input);parent.append(wrap);return input;
}
function chooseOption(parent,label,values,current,callback){
  const line=el('label','',label),select=el('select');
  for(const [id,name] of Object.entries(values))select.add(new Option(name,id));
  select.value=current;select.onchange=()=>callback(select.value);
  line.append(select);parent.append(line);return select;
}
function flag(parent,title,value,callback){
  const line=el('label','flag'),box=el('input');box.type='checkbox';box.checked=value;
  box.onchange=()=>callback(box.checked);line.append(box,document.createTextNode(title));parent.append(line);
  return box;
}
function bytes(text){return Uint8Array.from(atob(text),c=>c.charCodeAt(0))}
function requestFont(id,online){
  if(id<2)return Promise.resolve(media.attached[id]);
  if(id===6)return db.widgets('ownFont').then(rows=>rows.sort((a,b)=>+a.id-+b.id).map(v=>v.photo).join(''));
  if(pendingFaces.has(id))return pendingFaces.get(id).promise;
  let done;
  const promise=new Promise(resolve=>done=resolve);
  pendingFaces.set(id,{done,promise});
  if(window.VoidRuntime)window.VoidRuntime.requestFont(id,online);
  else if(window.chrome?.webview)window.chrome.webview.postMessage('font:'+id+':'+Number(online));
  else finishFont(id,'');
  return promise;
}
function finishFont(id,b64){
  const item=pendingFaces.get(id);
  if(item){pendingFaces.delete(id);item.done(b64)}
}
if(window.chrome?.webview)window.chrome.webview.addEventListener('message',event=>{
  const raw=event.data;
  if(typeof raw==='string'&&raw.startsWith('face:'))finishFont(Number(raw[5]),raw.slice(7))
});
window.fontResult=id=>finishFont(id,window.VoidRuntime.fontBytes(id));
async function useFont(id,online=false,raw=null){
  if(available.has(id)&&!raw)return true;
  try{
    const value=raw||await requestFont(id,online);
    if(!value)return false;
    const font=new FontFace('VoidFace'+id,bytes(value));
    await font.load();
    if(available.has(id))document.fonts.delete(available.get(id));
    document.fonts.add(font);available.set(id,font);return true;
  }catch{return false}
}
function fontStack(id){return '"VoidFace'+id+'","VoidFace0",Consolas,monospace'}
function stylize(target,data){
  target.style.setProperty('--mono',fontStack(data.index));
  target.style.setProperty('--weight',data.weight);
  target.style.setProperty('--step',data.spacing+'px');
  target.style.setProperty('--tsize',data.zoom/100);
  target.style.setProperty('--light',data.glow?'0 0 '+data.glow+'px color-mix(in srgb,var(--a) 60%,transparent)':'none');
}
function widgetType(parent,data,change){
  const names=Object.fromEntries(typeNames.map((v,i)=>[i,v]));
  if(available.has(6))names[6]='Свой шрифт';
  const select=chooseOption(parent,'Шрифт виджета',{'-1':'Общий',...names},data.font??-1,async id=>{
    if(+id<0){delete data.font;change();return}
    if(await useFont(+id,true)){data.font=+id;change()}
    else{select.value=data.font??-1;parent.append(el('p','warning','Для первой загрузки нужен интернет.'))}
  });
}
async function typeEditor(){
  dialog('Шрифты');
  const host=$('content'),draft={...face};
  const preview=el('div','fontPreview','Сегодня · Привычки\nСъешь ещё этих мягких булок\n07:30  /  +20 XP   { VOID }');
  const info=el('small','muted','Первые два встроены. Остальные загружаются один раз из Google Fonts и GNU Unifont. Записи остаются на устройстве.');
  const choices=el('div','fontGrid'),status=el('small','warning');
  host.append(preview,choices,info,status);
  function draw(){
    choices.replaceChildren();
    const names=available.has(6)?[...typeNames,'Свой шрифт']:typeNames;
    names.forEach((name,id)=>{
      const b=btn(name+(available.has(id)?'':' ↓'),name,async()=>{
        if(!available.has(id))status.textContent='Загрузка…';
        if(await useFont(id,true)){draft.index=id;status.textContent='';draw()}
        else status.textContent='Шрифт недоступен. Проверьте интернет или выберите файл.';
      },draft.index===id?'picked':'');
      b.style.fontFamily=fontStack(id);choices.append(b);
    });
    stylize(preview,draft);
  }
  draw();
  const loadAll=btn('Загрузить все шрифты','Сохранить все шрифты офлайн',async()=>{
    loadAll.disabled=true;status.textContent='Загрузка…';
    const results=await Promise.all([2,3,4,5].map(id=>useFont(id,true)));
    status.textContent=results.every(Boolean)?'Все шесть доступны офлайн':'Загружены не все. Можно повторить.';
    loadAll.disabled=false;draw();
  },'secondary');
  host.append(loadAll);
  const input=el('input');input.type='file';input.accept='.ttf,.otf,.woff,.woff2';input.hidden=true;
  input.onchange=async()=>{
    const f=input.files[0];if(!f)return;
    try{
      if(f.size>8000000)throw Error();
      const value=await new Promise((resolve,reject)=>{const r=new FileReader();r.onerror=reject;r.onload=()=>resolve(r.result.split(',')[1]);r.readAsDataURL(f)});
      if(!await useFont(6,false,value))throw Error();
      await db.replaceFont(value);draft.index=6;status.textContent='Файл добавлен на устройство';draw();
    }catch{status.textContent='Нужен файл шрифта до 8 МБ.'}
  };
  host.append(input,btn('＋ Свой файл','Добавить TTF или OTF',()=>input.click()));
  for(const [key,label,min,max,step] of [['zoom','Размер, %',80,130,5],['weight','Насыщенность',400,800,100],['spacing','Интервал, px',0,2,.25],['glow','Свечение, px',0,12,1]]){
    inputRange(host,label,draft[key],min,max,step,v=>{draft[key]=v;stylize(preview,draft)});
  }
  const terms=el('details');terms.append(el('summary','','Лицензии'),el('pre','notice',media.ofl));host.append(terms);
  const foot=el('div','editorFoot');
  foot.append(btn('Отмена','Закрыть',closeModal),btn('Применить','Применить шрифт',async()=>{
    await persist('interface','font',draft);face=draft;stylize(document.documentElement,face);closeModal();
  },'primary'));host.append(foot)
}
async function initStudio(){
  face=await setting('interface','font',face);
  await Promise.all([0,1,face.index].filter((id,i,a)=>a.indexOf(id)===i).map(id=>useFont(id)));
  stylize(document.documentElement,face);
  $('typeBtn').onclick=typeEditor;
  $('arrange').onclick=editBoard;
  await initHealth();await initOrbit();
  window.studioReady=true;
  await placeBoard();
  for(let i=2;i<=6;i++)if(i!==face.index)useFont(i).then(ok=>{if(ok&&$('content').querySelector('.fontGrid')&&$('modal').open){
    const b=$('content').querySelectorAll('.fontGrid button')[i];if(b)b.textContent=typeNames[i];
  }});
}
const boardDefaults={grid:true,cards:{},hidden:[],manual:false};
let undoList=[],redoList=[],original,activePanel='habit',boardMode;
const clone=v=>JSON.parse(JSON.stringify(v));
function boardIds(){return Object.keys(panels).filter(id=>!cardNode(id).hidden)}
function measureBoard(){
  const w=boardNode().clientWidth;
  const cards={};
  for(const id of boardIds()){
    const node=cardNode(id);
    cards[id]={x:node.offsetLeft/w,y:node.offsetTop,w:node.offsetWidth/w,h:node.offsetHeight,z:1,lock:false};
  }
  return cards;
}
function applyBoard(){
  const grid=boardNode();
  grid.classList.toggle('manual',board.manual);
  const width=grid.clientWidth;
  let end=0;
  for(const id of Object.keys(panels)){
    const node=cardNode(id),box=board.cards[id];
    node.classList.toggle('offGrid',board.hidden.includes(id));
    const font=layout[id]?.font;
    if(font!=null){
      node.style.setProperty('--mono',fontStack(font));node.style.fontFamily=fontStack(font);
    }else{node.style.removeProperty('--mono');node.style.fontFamily=''}
    node.classList.toggle('positioned',!!(board.manual&&box));
    node.classList.toggle('selectedPanel',editing&&id===activePanel);
    if(board.manual&&box){
      const w=Math.max(Math.min(140,width),Math.min(width,box.w*width));
      node.style.setProperty('--x',Math.max(0,Math.min(width-w,box.x*width))+'px');
      node.style.setProperty('--y',box.y+'px');
      node.style.setProperty('--w',w+'px');node.style.setProperty('--h',box.h+'px');
      node.style.setProperty('--z',box.z);
      if(!node.hidden&&!board.hidden.includes(id))end=Math.max(end,box.y+box.h+12);
    }
  }
  grid.style.height=board.manual?(end+(editing?220:0))+'px':'';
}
function addMissing(){
  let end=Math.max(0,...Object.values(board.cards).map(c=>c.y+c.h+12));
  for(const id of boardIds())if(!board.cards[id]){
    const node=cardNode(id);
    board.cards[id]={x:0,y:end,w:1,h:Math.max(150,node.offsetHeight||260),z:1,lock:false};
    end+=board.cards[id].h+12;
  }
}
async function placeBoard(){
  if(editing&&mode!==boardMode)finishBoard(false);
  if(!editing){
    const target=mode,loaded=await setting('boards',mode,boardDefaults);
    if(target!==mode)return;
    board=loaded;
  }
  if(board.manual)addMissing();
  applyBoard();
}
function remember(){
  undoList.push(clone(board));if(undoList.length>50)undoList.shift();redoList=[];
}
function historyBoard(back){
  const src=back?undoList:redoList,dst=back?redoList:undoList;
  if(!src.length)return;
  dst.push(clone(board));board=src.pop();paintEditor()
}
function adjustBox(item,type,dx,dy,width,snap){
  const round=(v,unit)=>snap?Math.round(v/unit)*unit:v;
  const xStep=width/(width<650?8:24);
  if(type==='resize')return {...item,w:Math.max(0,Math.min(1-item.x,Math.max(140,round(item.w*width+dx,xStep))/width)),h:Math.max(120,Math.min(1800,round(item.h+dy,20)))};
  return {...item,x:Math.max(0,Math.min(1-item.w,round(item.x*width+dx,xStep)/width)),y:Math.max(0,Math.min(16000,round(item.y+dy,20)))};
}
function grip(id,type){
  const b=btn(type==='resize'?'◢':'⠿ '+panels[id],type==='resize'?'Изменить размер':'Переместить '+panels[id],()=>{},'grip '+type);
  b.onpointerdown=e=>{
    if(!editing||e.button!==0)return;
    activePanel=id;applyBoard();$('targetPanel').value=id;
    const before=clone(board.cards[id]);updateTools();
    if(before.lock)return;
    const x=e.clientX,y=e.clientY,scroll=scrollY;
    b.setPointerCapture(e.pointerId);let moved=false;
    b.onpointermove=event=>{
      if(!b.hasPointerCapture(event.pointerId))return;
      const dx=event.clientX-x,dy=event.clientY-y+scrollY-scroll;
      if(!moved&&Math.abs(dx)+Math.abs(dy)<4)return;
      if(!moved){remember();moved=true}
      if(event.clientY>innerHeight-46)window.scrollBy(0,14);
      if(event.clientY<90)window.scrollBy(0,-14);
      board.cards[id]=adjustBox(before,type,dx,dy,boardNode().clientWidth,board.grid);applyBoard();
    };
    b.onpointerup=()=>{b.onpointermove=null;updateTools()};
    b.onpointercancel=()=>{if(moved)historyBoard(true)};
  };
  b.onkeydown=e=>{
    if(!['ArrowUp','ArrowDown','ArrowRight','ArrowLeft'].includes(e.key)||board.cards[id].lock)return;
    e.preventDefault();remember();
    const width=boardNode().clientWidth,unit=board.grid?width/(width<650?8:24):5;
    board.cards[id]=adjustBox(board.cards[id],type,e.key==='ArrowLeft'?-unit:e.key==='ArrowRight'?unit:0,
      e.key==='ArrowUp'?-20:e.key==='ArrowDown'?20:0,width,board.grid);applyBoard();updateTools();
  };
  return b;
}
function updateTools(){
  const box=board.cards[activePanel];if(!box)return;
  $('lockCard').textContent=box.lock?'Открепить':'Закрепить';
  $('hideCard').textContent=board.hidden.includes(activePanel)?'Показать':'Скрыть';
  $('snap').textContent=board.grid?'Сетка ✓':'Свободно';
  $('backward').disabled=!undoList.length;$('forward').disabled=!redoList.length;
  for(const id of ['front','behind','hideCard'])$(id).disabled=box.lock;
  boardNode().classList.toggle('snapped',board.grid);
}
function paintEditor(){
  applyBoard();updateTools();
  for(const id of boardIds()){
    const node=cardNode(id);
    node.querySelectorAll('.grip').forEach(n=>n.remove());
    node.append(grip(id,'move'));
    if(!board.cards[id].lock)node.append(grip(id,'resize'));
  }
}
function editBoard(){
  if(editing)return;
  closeModal();original=clone(board);boardMode=mode;
  if(!board.manual)board.cards=measureBoard();
  addMissing();board.manual=true;editing=true;undoList=[];redoList=[];
  const bar=$('editBar');bar.hidden=false;bar.replaceChildren();
  document.body.classList.add('editing');boardNode().classList.add('rearrange');
  for(const node of boardNode().querySelectorAll('section'))node.scrollTop=0;
  const select=el('select');select.id='targetPanel';select.setAttribute('aria-label','Выбрать блок');
  for(const id of boardIds())select.add(new Option(panels[id],id));
  if(!boardIds().includes(activePanel))activePanel=boardIds()[0];
  select.value=activePanel;select.onchange=()=>{activePanel=select.value;applyBoard();updateTools()};
  bar.append(select);
  const action=(id,label,fn)=>{const b=btn(label,label,fn);b.id=id;bar.append(b)};
  const modify=fn=>{remember();fn(board.cards[activePanel]);paintEditor()};
  action('snap','Сетка',()=>modify(()=>board.grid=!board.grid));
  action('lockCard','Закрепить',()=>modify(c=>c.lock=!c.lock));
  action('hideCard','Скрыть',()=>modify(()=>{const set=new Set(board.hidden);if(set.has(activePanel))set.delete(activePanel);else set.add(activePanel);board.hidden=[...set]}));
  action('front','Вперёд',()=>modify(c=>c.z=Math.max(...Object.values(board.cards).map(b=>b.z))+1));
  action('behind','Назад',()=>modify(c=>{for(const other of Object.values(board.cards))other.z++;c.z=1}));
  action('backward','↶',()=>historyBoard(true));action('forward','↷',()=>historyBoard(false));
  action('autoBoard','Авто',async()=>{board=clone(boardDefaults);await finishBoard(true)});
  action('cancelBoard','Отмена',()=>finishBoard(false));
  action('saveBoard','Готово',()=>finishBoard(true));$('saveBoard').className='primary';
  paintEditor();bar.scrollIntoView({block:'start'});
}
async function finishBoard(save){
  if(!editing)return;
  if(save)await persist('boards',boardMode,board);else board=original;
  editing=false;document.body.classList.remove('editing');
  $('editBar').hidden=true;boardNode().classList.remove('rearrange','snapped');
  boardNode().querySelectorAll('.grip').forEach(n=>n.remove());applyBoard();
}
window.addEventListener('keydown',e=>{
  if(!editing)return;
  if(e.key==='Escape')finishBoard(false);
  if((e.ctrlKey||e.metaKey)&&['z','y'].includes(e.key.toLowerCase())){
    e.preventDefault();historyBoard(e.key.toLowerCase()==='z'&&!e.shiftKey)
  }
});
window.addEventListener('resize',()=>{if(window.studioReady&&board.manual)applyBoard()});
