'use strict';
// A layout belongs to one screen class. Keep the global palette separate.
const panels={next:'Следующий шаг',profile:'Досье',habit:'Привычки',task:'Задачи',
  calendar:'Календарь',journal:'Дневник',photo:'Моё фото',well:'Здоровье',scene:'Живой объект'};
const themes={
  'Void':['#090a0d','#131419','#ececf1','#bcb7e5','#343640'],
  'Arch':['#090f16','#101b27','#e2f1ff','#59bef6','#2a5168'],
  'Tokyo':['#14151f','#1c2031','#d9e2ff','#a38bfa','#45486d'],
  'Nord':['#222932','#2e3744','#eceff4','#8fcecf','#506579'],
  'Forest':['#0b100e','#131e19','#daebdd','#a6ce98','#375744'],
  'Gruvbox':['#1b1916','#292521','#f2e4c3','#edaf5c','#5e513d'],
  'Paper':['#e6e5de','#faf9f4','#222622','#375947','#a4ada5']
};
const colorNames={bg:'Фон экрана',card:'Панель',fg:'Текст',a:'Акцент',line:'Рамка'};
const cols={next:7,profile:5,habit:6,task:6,calendar:6,journal:6,photo:12,well:6,scene:6};
const validHex=v=>/^#[0-9a-f]{6}$/i.test(v);
function palette(key){
  const values=themes[key]||themes.Void;
  return {...Object.fromEntries(Object.keys(colorNames).map((k,i)=>[k,values[i]])),radius:6};
}
function defaults(id,narrow){
  return {width:narrow?4:cols[id],height:id==='photo'?240:0,opacity:id==='photo'?100:30,
    zoom:100,x:50,y:50,colors:{},photo:''};
}
function luminance(hex){
  const [r,g,b]=[1,3,5].map(i=>parseInt(hex.slice(i,i+2),16)/255)
    .map(c=>c<=.04045?c/12.92:Math.pow((c+.055)/1.055,2.4));
  return .2126*r+.7152*g+.0722*b;
}
function contrast(a,b){
  const x=luminance(a),y=luminance(b);
  return (Math.max(x,y)+.05)/(Math.min(x,y)+.05);
}
function paint(node,values){
  for(const key of Object.keys(colorNames)){
    if(validHex(values[key]))node.style.setProperty('--'+key,values[key]);
    else node.style.removeProperty('--'+key);
  }
  if(values.radius!=null)node.style.setProperty('--round',Number(values.radius)+'px');
}
function paintPhoto(node,data){
  let img=node.querySelector(':scope > .matte > .backdrop');
  if(!data.photo){if(img)img.parentElement.remove();node.classList.remove('hasPhoto');return}
  if(!img){img=el('img','backdrop');img.alt='';const matte=el('div','matte');matte.append(img);node.prepend(matte)}
  if(img.getAttribute('src')!==data.photo)img.src=data.photo;
  img.style.objectPosition=data.x+'% '+data.y+'%';
  img.style.transformOrigin=data.x+'% '+data.y+'%';
  img.style.transform='scale('+data.zoom/100+')';
  img.style.opacity=data.opacity/100;
  node.classList.add('hasPhoto');
}
async function photoCopy(file){
  if(!file||file.size>50*1024*1024)throw Error('size');
  const bitmap=await createImageBitmap(file,{imageOrientation:'from-image'});
  try{
    const canvas=document.createElement('canvas');
    const scale=Math.min(1,1440/Math.max(bitmap.width,bitmap.height));
    canvas.width=Math.max(1,Math.round(bitmap.width*scale));
    canvas.height=Math.max(1,Math.round(bitmap.height*scale));
    const ctx=canvas.getContext('2d');
    ctx.fillStyle='#101116';ctx.fillRect(0,0,canvas.width,canvas.height);
    ctx.drawImage(bitmap,0,0,canvas.width,canvas.height);
    for(const quality of [.88,.74,.58,.4,.25]){
      const url=canvas.toDataURL('image/jpeg',quality);
      if(url.startsWith('data:image/jpeg;base64,')&&url.length<950000)return url;
    }
    throw Error('size');
  }finally{bitmap.close()}
}
let sizeQuery,layout={},theme=palette('Void'),mode='wide',generation=0;
function applyLayout(){
  paint(document.documentElement,theme);
  document.documentElement.style.colorScheme=luminance(theme.card)>.45?'light':'dark';
  for(const id of Object.keys(panels)){
    const node=document.querySelector('.grid > .'+id);
    const data=layout[id]||defaults(id,mode==='narrow');
    node.style.gridColumn='span '+data.width;
    node.style.height=data.height?Math.max(120,data.height)+'px':(id==='photo'?'240px':'');
    node.classList.toggle('fixed',!!data.height);
    node.classList.toggle('slim',mode==='narrow'&&data.width<4);
    paint(node,data.colors);paintPhoto(node,data);
    if(id==='photo')node.hidden=!data.photo;
  }
}
async function loadWidgets(){
  const ticket=++generation,screen=sizeQuery.matches?'narrow':'wide';
  const rows=await db.widgets(screen);
  if(ticket!==generation)return;
  mode=screen;layout={};
  for(const row of rows)if(Object.hasOwn(panels,row.id)){
    layout[row.id]={...defaults(row.id,mode==='narrow'),...JSON.parse(row.style),photo:row.photo};
  }
  applyLayout();if(window.studioReady)await placeBoard();
}
async function initWidgets(){
  const tick=()=>{$('clock').textContent=new Date().toLocaleTimeString('ru-RU',{hour:'2-digit',minute:'2-digit'})};
  tick();setInterval(tick,15000);
  sizeQuery=matchMedia('(max-width:850px)');
  const common=await db.widgets('global');
  const row=common.find(r=>r.id==='palette');
  if(row)theme={...theme,...JSON.parse(row.style)};
  await loadWidgets();
  sizeQuery.addEventListener('change',()=>loadWidgets());
  $('customize').onclick=()=>openWidgets();
  $('editPhoto').onclick=()=>openWidgets('photo');
}
function openWidgets(initial='habit'){
  const screen=mode,narrow=screen==='narrow',max=narrow?4:12;
  let id=initial;
  const pending={},resets=new Set();
  let draftTheme={...theme},themeDirty=false,editingTheme=false;
  dialog('Оформление',
    '<div class="tabs"><button id="widgetsTab">Виджеты</button><button id="themeTab">Тема</button></div>'+
    '<div id="options"></div><div class="editorFoot"><button id="resetStyle">Сбросить</button>'+
    '<button id="saveStyle" class="primary">Сохранить</button></div>');
  const host=$('options');
  const edit=()=>pending[id]||(pending[id]=JSON.parse(JSON.stringify(layout[id]||defaults(id,narrow))));
  function render(){
    $('widgetsTab').classList.toggle('active',!editingTheme);
    $('themeTab').classList.toggle('active',editingTheme);
    host.replaceChildren();
    const data=edit();
    if(!editingTheme){
      const select=el('select');select.id='whichPanel';select.setAttribute('aria-label','Выберите виджет');
      for(const [key,label] of Object.entries(panels))select.add(new Option(label,key));
      select.value=id;select.onchange=()=>{id=select.value;render()};host.append(select);
    }else{
      const choices=el('div','choices');
      for(const [key,colors] of Object.entries(themes)){
        const button=btn(key,key,()=>{draftTheme=palette(key);themeDirty=true;render()});
        button.style.background=colors[1];button.style.color=colors[3];
        button.style.borderColor=colors[4];choices.append(button);
      }
      host.append(choices);
    }
    const stage=el('div','miniStage'),preview=el('div','mini');
    const sample=el('div','sample');
    sample.append(el('b','',editingTheme?'Сегодня':panels[id]),el('span','',editingTheme?'Задачи   /   +20 XP':'◌  VOID'));
    if(id!=='photo'||editingTheme)preview.append(sample);
    stage.append(preview);host.append(stage);
    const warning=el('small','warning');host.append(warning);
    function previewStyle(){
      const colors=editingTheme?draftTheme:{...draftTheme,...data.colors};
      paint(stage,draftTheme);paint(preview,colors);preview.style.fontFamily=fontStack(data.font??face.index);preview.style.setProperty("--mono",preview.style.fontFamily);
      preview.style.width=(editingTheme?100:100*data.width/max)+'%';
      preview.style.height=(editingTheme||!data.height?84:Math.min(162,44+data.height*.15))+'px';
      if(!editingTheme)paintPhoto(preview,data);
      warning.textContent=contrast(colors.card,colors.fg)<4.5||contrast(colors.card,colors.a)<3?'Низкий контраст текста или акцента':'';
    }
    function change(){
      if(editingTheme)themeDirty=true;else resets.delete(id);
      previewStyle();
    }
    function range(parent,target,key,title,min,max,step,format){
      const label=el('label','slider'),line=el('span','row',title),value=el('output'),input=el('input');
      input.type='range';input.id='range-'+key;input.min=min;input.max=max;input.step=step;
      input.value=key==='height'&&target[key]?target[key]-80:target[key];value.textContent=format(target[key]);line.append(value);
      input.oninput=()=>{target[key]=key==='height'&&+input.value?+input.value+80:+input.value;value.textContent=format(target[key]);change()};
      label.append(line,input);parent.append(label);
    }
    if(!editingTheme){
      const min=narrow?2:3;
      range(host,data,'width','Ширина',min,max,1,n=>n+' / '+max);
      range(host,data,'height','Высота',0,720,40,v=>v?Math.max(120,v)+' px':'Авто');
      const area=el('div','photoTools');
      const file=el('input');file.type='file';file.accept='image/*';file.hidden=true;
      const pick=btn(data.photo?'Заменить фото':'＋ Добавить фото','Выбрать фотографию',()=>file.click(),'secondary');
      const feedback=el('small','warning');
      file.onchange=async()=>{
        if(!file.files.length)return;
        pick.disabled=$('saveStyle').disabled=true;pick.textContent='Обработка…';
        try{
          data.photo=await photoCopy(file.files[0]);
          if(!host.isConnected)return;
          change();render();
        }catch{
          feedback.textContent='Выберите другое изображение до 50 МБ. Подойдут JPG, PNG или WebP.';
          pick.textContent='Выбрать фото';
        }finally{if(host.isConnected){pick.disabled=false;$('saveStyle').disabled=false}}
      };
      area.append(file,pick);
      if(data.photo)area.append(btn('Убрать','Убрать фото',()=>{data.photo='';change();render()}));
      host.append(area,feedback);
      if(data.photo){
        range(host,data,'zoom','Масштаб',100,300,5,n=>n+'%');
        range(host,data,'x','По горизонтали',0,100,1,n=>n+'%');
        range(host,data,'y','По вертикали',0,100,1,n=>n+'%');
        range(host,data,'opacity','Видимость',5,100,5,n=>n+'%');
      }else if(id==='photo')host.append(el('small','muted','Карточка появится после добавления фото.'));
    }else range(host,draftTheme,'radius','Скругление',0,24,1,n=>n+' px');
    if(!editingTheme){widgetType(host,data,change)}
    if(editingTheme||id!=='photo'){
      const group=el('details');group.open=editingTheme;
      group.append(el('summary','',editingTheme?'Цвета темы':'Цвета этого виджета'));
      const target=editingTheme?draftTheme:data.colors;
      for(const [key,label] of Object.entries(colorNames)){
        if(!editingTheme&&key==='bg')continue;
        const line=el('div','tint'),picker=el('input'),hex=el('input');
        picker.type='color';picker.setAttribute('aria-label',label);
        hex.maxLength=7;hex.spellcheck=false;hex.setAttribute('aria-label',label+' HEX');
        picker.value=hex.value=target[key]||draftTheme[key];
        picker.oninput=()=>{target[key]=hex.value=picker.value;change()};
        hex.oninput=()=>{if(validHex(hex.value)){target[key]=picker.value=hex.value;change()}};
        hex.onblur=()=>{hex.value=picker.value};
        line.append(el('span','',label),picker,hex);group.append(line);
      }
      if(!editingTheme)group.append(btn('Взять цвета темы','Взять цвета темы',()=>{data.colors={};change();render()}));
      host.append(group);
    }
    previewStyle();
  }
  $('themeTab').onclick=()=>{editingTheme=true;render()};
  $('widgetsTab').onclick=()=>{editingTheme=false;render()};
  $('resetStyle').onclick=()=>{
    if(editingTheme){draftTheme=palette('Void');themeDirty=true}
    else{pending[id]=defaults(id,narrow);resets.add(id)}
    render();
  };
  $('saveStyle').onclick=async()=>{
    const save=$('saveStyle');save.disabled=true;
    try{
      if(themeDirty)await db.saveWidget('global','palette',draftTheme,'');
      for(const [key,value] of Object.entries(pending)){
        const {photo,...style}=value;
        if(resets.has(key))await db.clearWidget(screen,key);
        else if(JSON.stringify(value)!==JSON.stringify(layout[key]||defaults(key,narrow)))
          await db.saveWidget(screen,key,style,photo);
      }
      theme=draftTheme;await loadWidgets();closeModal();
    }catch{save.disabled=false;host.append(el('p','warning','Не удалось сохранить оформление. Проверьте место на диске.'))}
  };
  render();
}