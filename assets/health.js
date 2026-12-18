'use strict';
const measures={minutes:'Сон',steps:'Шаги',water:'Вода',energy:'Энергия',mood:'Настроение'};
let wellness={},sleepStart=null;
const healthStart={enabled:true,minutes:true,steps:true,water:false,energy:false,mood:false,target:8000,hours:8};
const units={steps:'шагов',water:'мл',energy:'из 5',mood:'из 5'};
function duration(n){return Math.floor(n/60)+' ч '+pad(n%60)+' мин'}
function displayMetric(key,x){return x==null?'нет данных':key==='minutes'?duration(x):x+' '+units[key]}
function nightInfo(start,end){
  const minutes=Math.round((end-start)/60000);
  if(!Number.isFinite(minutes)||minutes<=0||minutes>24*60)throw Error('interval');
  return {key:dateKey(end),fields:['night',start.toISOString(),end.toISOString(),minutes,'']};
}
function yearCells(year,rows,key){
  const index=new Map(rows.map(r=>[r.day,r[key]])),cells=[];
  for(let d=new Date(year,0,1,12);d.getFullYear()===year;d.setDate(d.getDate()+1)){
    const day=dateKey(d);cells.push({day,value:index.get(day)??null})
  }
  return cells;
}
function localInput(d){return dateKey(d)+'T'+pad(d.getHours())+':'+pad(d.getMinutes())}
async function updateWell(){
  const panel=cardNode('well');
  panel.hidden=!wellness.enabled||!Object.keys(measures).some(k=>wellness[k]);
  if(panel.hidden)return;
  const row=await db.healthDay(db.today());
  const host=$('wellStats');host.replaceChildren();
  for(const [key,label] of Object.entries(measures)){
    if(!wellness[key])continue;
    const b=btn('',label,()=>healthEditor(key),'metric');b.append(el('span','',label),
      el('strong','',key==='minutes'&&sleepStart?'Таймер включён':displayMetric(key,row[key])));
    host.append(b);
  }
  if(wellness.minutes)host.append(btn(sleepStart?'Я проснулся':'Ложусь спать','Таймер сна',sleepToggle,'secondary'));
}
async function sleepToggle(){
  if(!sleepStart){
    sleepStart=new Date();
    try{await persist('sleep','timer',{utc:sleepStart.toISOString()})}
    catch(e){sleepStart=null;throw e}
    await updateWell();
  }else openHealthDay(db.today(),'minutes',sleepStart)
}
function openHealthDay(day,key,timer=null){
  db.healthDay(day).then(record=>{
    dialog(measures[key]+' · '+short(day));
    const host=$('content'),fields={};
    function field(id,title,type,value,min,max){
      const label=el('label','',title),input=el('input');input.type=type;input.value=value??'';
      if(min!=null){input.min=min;input.max=max}
      label.append(input);fields[id]=input;host.append(label);
    }
    if(key==='minutes'){
      const prior=asDate(day);prior.setDate(prior.getDate()-1);prior.setHours(23,0);
      const morning=asDate(day);morning.setHours(7,0);
      field('bed','Заснул','datetime-local',localInput(timer||(record.bed?new Date(record.bed):prior)));
      field('wake','Проснулся','datetime-local',localInput(timer?new Date():record.wake?new Date(record.wake):morning));
      field('quality','Качество сна, от 1 до 5','number',record.quality,1,5);
      host.append(el('small','muted','Сон записывается на дату пробуждения. Один основной интервал на день.'));
    }else field('metric',measures[key]+' · '+units[key],'number',record[key],['mood','energy'].includes(key)?1:0,
        ['mood','energy'].includes(key)?5:key==='water'?30000:300000);
    const warn=el('div','warning');host.append(warn);
    if(timer)host.append(btn('Сбросить таймер','Остановить без записи',async()=>{
      await db.clearWidget('sleep','timer');sleepStart=null;closeModal();await updateWell();
    }));
    const save=btn('Сохранить','Сохранить измерение',async()=>{
      if(Object.values(fields).some(f=>!f.checkValidity())){warn.textContent='Проверьте значения';return}
      let write;
      if(key==='minutes'){
        let info;
        try{info=nightInfo(new Date(fields.bed.value),new Date(fields.wake.value))}
        catch{warn.textContent='Проверьте время сна. Интервал должен быть в пределах суток.';return}
        if(info.key!==day){warn.textContent='Откройте дату пробуждения '+short(info.key);return}
        write=info.fields;write[4]=fields.quality.value;
      }else write=[key==='steps'?'count':key,fields.metric.value];
      if(timer&&record.minutes!=null&&save.dataset.confirm!=='1'){
        save.dataset.confirm='1';save.textContent='Заменить запись сна';return;
      }
      await db.healthWrite(day,[write],!!timer);if(timer)sleepStart=null;
      closeModal();await updateWell();
    },'primary');
    host.append(save);
    if(record[key]!=null&&!timer)host.append(btn('Убрать запись','Очистить за выбранный день',async e=>{
      if(!e.target.dataset.confirm){e.target.dataset.confirm='1';e.target.textContent='Подтвердить удаление';return}
      await db.healthWrite(day,[key==='minutes'?['night','','','','']:[key==='steps'?'count':key,'']]);
      closeModal();await updateWell();
    }));
  })
}
async function healthEditor(metric){
  const list=Object.keys(measures).filter(k=>wellness[k]);
  if(!wellness.enabled||!list.length)return healthOptions();
  let key=list.includes(metric)?metric:list[0],year=Number(db.today().slice(0,4));
  dialog('Здоровье');
  const host=$('content'),area=el('div');
  chooseOption(host,'Показатель',Object.fromEntries(list.map(k=>[k,measures[k]])),key,k=>{key=k;draw()});
  host.append(area,btn('Настроить показатели','Показатели и доступ к датчику',healthOptions,'secondary'));
  async function draw(){
    const rows=await db.healthYear(year);area.replaceChildren();
    const line=el('div','row');line.append(btn('‹','Предыдущий год',()=>{year--;draw()}),el('h3','',year),
      btn('›','Следующий год',()=>{year++;draw()}));area.append(line);
    const cells=yearCells(year,rows,key),values=cells.map(c=>c.value).filter(v=>v!=null);
    const sum=values.reduce((s,v)=>s+v,0);
    if(values.length)area.append(el('p','reward',key==='steps'?'Всего '+sum.toLocaleString('ru-RU')+' шагов':
        'Среднее · '+displayMetric(key,Math.round(sum/values.length))));
    const max=key==='minutes'?wellness.hours*60:key==='steps'?wellness.target:key==='water'?2000:5;
    const board=el('div','yearMap'),output=el('div','daySummary');
    function inspect(day){
      const cell=cells.find(c=>c.day===day);output.replaceChildren();
      const item=rows.find(r=>r.day===day);
      output.append(el('p','',short(day)+' · '+displayMetric(key,cell?.value)));
      if(key==='minutes'&&item?.quality)output.append(el('small','muted','Качество сна '+item.quality+' / 5'));
      if(day<=db.today())output.append(btn('Внести вручную','Изменить день',()=>openHealthDay(day,key),'secondary'));
    }
    for(let m=1;m<=12;m++){
      const month=el('div','ym');month.append(el('small','',fmt(year+'-'+pad(m)+'-01',{month:'short'})));
      const matrix=el('div','squares');
      for(const cell of cells.filter(c=>Number(c.day.slice(5,7))===m)){
        const b=btn('',short(cell.day)+' · '+displayMetric(key,cell.value),()=>inspect(cell.day));
        if(cell.day.endsWith('-01'))b.style.gridColumnStart=weekday(cell.day)+1;
        if(cell.value!=null)b.style.background='color-mix(in srgb,var(--a) '+Math.min(100,20+80*cell.value/max)+'%,var(--card))';
        if(cell.day===db.today())b.style.outline='1px solid var(--a)';
        const pick=b.onclick;
        b.onclick=()=>{date.value=cell.day;pick()};
        matrix.append(b);
      }
      month.append(matrix);board.append(month);
    }
    area.append(board,el('small','muted','Яркость показывает долю цели. Пустая ячейка означает отсутствие записи.'));
    const date=el('input');date.type='date';date.value=year===+db.today().slice(0,4)?db.today():year+'-01-01';
    date.max=db.today();date.onchange=()=>{if(date.value&&date.value<=db.today())openHealthDay(date.value,key)};
    area.append(date,output);inspect(date.value);
    if(key==='minutes')area.append(btn(sleepStart?'Я проснулся':'Ложусь спать','Таймер сна',async()=>{closeModal();await sleepToggle()},'primary'));
  }
  await draw()
}
function healthOptions(){
  dialog('Показатели');
  const host=$('content'),draft={...wellness};
  flag(host,'Показывать виджет',draft.enabled,v=>draft.enabled=v);
  for(const [k,title] of Object.entries(measures))flag(host,title,draft[k],v=>draft[k]=v);
  inputRange(host,'Цель в шагах',draft.target,1000,30000,500,v=>draft.target=v);
  inputRange(host,'Цель сна, ч',draft.hours,4,12,.5,v=>draft.hours=v);
  if(window.VoidRuntime){
    const enabled=window.VoidRuntime.pedometer();
    const note=el('p','muted','Датчик считает с момента включения. В фоне работает служба с уведомлением. Отключение шагов останавливает подсчёт.');
    host.append(note,btn(enabled?'Остановить шагомер':'Включить шагомер Android','Доступ к физической активности',()=>{
      window.VoidRuntime.steps(!enabled);closeModal()
    },'secondary'));
  }
  host.append(btn('Сохранить','Применить',async()=>{
    await persist('interface','health',draft);wellness=draft;
    if(!draft.steps&&window.VoidRuntime)window.VoidRuntime.steps(false);
    closeModal();await updateWell();await placeBoard();
  },'primary'))
}
async function initHealth(){
  wellness=await setting('interface','health',healthStart);
  const timer=await setting('sleep','timer',{});
  sleepStart=timer.utc?new Date(timer.utc):null;
  $('healthBtn').onclick=()=>(cardNode('well').hidden?healthOptions():healthEditor());
  $('wellOpen').onclick=()=>healthEditor();
  await updateWell();setInterval(()=>{if(!document.hidden&&!editing)updateWell()},30000);
  document.addEventListener('visibilitychange',()=>{if(!document.hidden)updateWell()});
}