'use strict';
const $=id=>document.getElementById(id);
const el=(tag,cls='',text='')=>{
  const e=document.createElement(tag);e.className=cls;e.textContent=text;return e;
};
function btn(text,title,action,cls=''){
  const b=el('button',cls,text);b.type='button';b.title=title;
  b.setAttribute('aria-label',title);b.onclick=action;return b;
}
const fmt=(key,fields)=>asDate(key).toLocaleDateString('ru-RU',fields);
const short=key=>fmt(key,{day:'numeric',month:'short',year:'numeric'});
const weekdays=['Пн','Вт','Ср','Чт','Пт','Сб','Вс'];
const db=createStore(transport());
let selected=db.today(), current=selected, items=[], busy=false, revision=0;
let lastNext=0;
const drafts=new Map();
function fail(){
  $('error').hidden=false;
  $('error').textContent='Не удалось сохранить или прочитать данные. Проверьте место на диске и повторите действие.';
}
window.addEventListener('unhandledrejection',fail);
window.addEventListener('error',fail);
function dialog(title,html=''){
  $('caption').textContent=title;$('content').innerHTML=html;
  if(!$('modal').open)$('modal').showModal();
  $('modal').scrollTop=0;
}
function closeModal(){$('modal').close()}
$('close').onclick=closeModal;
window.voidBack=()=>{if($('modal').open){closeModal();return true}if(editing){finishBoard(false);return true}return false};
async function update(action,read=false){
  if(busy)return;
  busy=true;
  try{await action();closeModal();await refresh(read)}
  catch{fail()}finally{busy=false}
}
const lastPress=new Map();
function toggle(i,full=true){
  const now=Date.now();
  if(busy||now-(lastPress.get(i.id)||0)<420)return;
  lastPress.set(i.id,now);
  update(()=>i.done&&i.full?db.undo(i.id,i.done):db.mark(i.id,full));
}
function drawItems(kind){
  const list=items.filter(i=>i.kind===kind);
  const node=$(kind+'s');node.replaceChildren();
  $(kind+'Count').textContent=list.filter(i=>i.full).length+' / '+list.length;
  if(!list.length)node.append(el('p','empty',kind==='habit'?'На сегодня привычек нет.':'Задач пока нет.'));
  for(const i of list){
    const row=el('div','item'+(i.full?' checked':''));
    const check=btn('',(i.full?'Отменить: ':'Выполнить: ')+i.title,()=>toggle(i),'check');
    check.append(el('span','',i.full?'✓':i.done?'−':''));
    const edit=btn('','Изменить: '+i.title,()=>editor(kind,i),'grow');
    const meta=[];
    if(kind==='task'){
      if(i.priority)meta.push('↑ Важно');
      if(i.plan!==current)meta.push('План '+short(i.plan));
      if(i.steps)meta.push('Шагов: '+i.steps.split('\n').length);
    }else meta.push(i.days===127?'Ежедневно':weekdays.filter((_,n)=>i.days&(1<<n)).join(' '));
    if(i.skill)meta.push(i.skill);
    if(i.done)meta.push(i.full?'Готово':'Минимум');
    edit.append(el('span','title',i.title),el('span','meta',meta.join(' · ')));
    row.append(check,edit);
    if(kind==='habit'&&!i.done)row.append(btn('½','Выполнить минимум',()=>toggle(i,false),'reward'));
    if(i.done&&!i.full)row.append(btn('↶','Отменить минимум',()=>update(()=>db.undo(i.id,i.done))));
    row.append(el('span','reward','+'+(i.earned||i.xp)+' XP'));node.append(row);
    if(kind==='task'&&i.steps&&!i.full){
      const lines=i.steps.split('\n');
      lines.forEach((line,index)=>{
        if(!line.trim())return;
        const checked=line.startsWith('[x] '),name=checked?line.slice(4):line;
        const part=btn((checked?'☑  ':'☐  ')+name,name,()=>{
          const steps=lines.map((s,n)=>n!==index?s:checked?name:'[x] '+name).join('\n');
          update(()=>db.save({...i,steps},false));
        },'subtask');
        part.setAttribute('aria-pressed',checked);node.append(part);
      });
    }
  }
}
function drawNext(){
  const i=items.find(i=>!i.full&&i.plan<=current);
  const node=$('next');node.replaceChildren();
  node.append(el('h3','',i?i.title:items.length?'На сегодня всё готово':'С чего начнём?'));
  if(i)node.append(btn(i.full?'Готово':'Выполнить  +'+(i.done?i.earned:i.xp)+' XP','Выполнить следующий шаг',()=>{
    if(Date.now()-lastNext<500)return;
    lastNext=Date.now();toggle(i);
  },'primary'));
  else node.append(btn('＋ Создать задачу','Создать задачу',()=>{if(Date.now()-lastNext>=500)editor('task')},'primary'));
}
function drawMonth(events,notes){
  const first=startOfMonth(selected), end=startOfMonth(selected,1);
  const month=fmt(first,{month:'long',year:'numeric'}).replace(' г.','');
  $('month').textContent=month[0].toUpperCase()+month.slice(1);
  const node=$('days');node.replaceChildren();
  weekdays.forEach(w=>node.append(el('b','',w)));
  for(let n=0;n<weekday(first);n++)node.append(el('span'));
  for(let d=asDate(first);dateKey(d)<end;d.setDate(d.getDate()+1)){
    const day=dateKey(d), event=events.find(e=>e.day===day), note=notes.some(e=>e.day===day);
    const b=btn(String(d.getDate()),short(day)+(event?' · '+event.xp+' XP':'')+(note?' · Дневник':''),()=>choose(day),
      (current===day?'now ':'')+(day===selected?'sel':''));
    b.dataset.day=day;
    const marks=el('span','marks');
    if(event)marks.append(el('i'));if(note)marks.append(el('em'));
    b.append(marks);node.append(b);
  }
}
function drawHistory(history){
  const node=$('history');node.replaceChildren();
  node.append(el('p','reward',short(selected)+' · '+history.reduce((n,e)=>n+e.xp,0)+' XP'));
  if(!history.length)node.append(el('p','muted','Выполненных дел нет'));
  for(const e of history){
    const row=el('div','item'), label=el('div','grow',e.title);
    label.append(el('small','meta',(e.kind==='task'?'Задача · план '+short(e.plan):'Привычка')+(e.full?'':' · минимум')+' · +'+e.xp+' XP'));
    row.append(label,btn('↶','Отменить выполнение',()=>update(()=>db.undo(e.item,e.day))));
    node.append(row);
  }
}
async function refresh(read=false){
  read=read||$('body').disabled;
  const ticket=++revision,day=selected;
  if(read){$('body').disabled=$('mood').disabled=true}
  const [list,[{total}],events,notes,history,pages]=await db.load(day,read);
  if(ticket!==revision)return;
  items=list;
  $('date').textContent=fmt(current,{weekday:'long',day:'numeric',month:'long'});
  const lv=level(total);
  $('level').textContent='Уровень '+lv.number;
  $('bar').style.width=(100*lv.xp/lv.cost)+'%';
  if(window.studioReady)awardEffect(total);
  $('xp').textContent=total+' XP · ещё '+(lv.cost-lv.xp)+' ›';
  drawItems('task');drawItems('habit');drawNext();drawMonth(events,notes);drawHistory(history);
  $('selected').textContent=short(day);
  if(read){
    const note=drafts.get(day)||pages[0];
    $('body').value=note?.body||'';$('mood').value=note?.mood||'';
    $('status').textContent=drafts.has(day)?'Сохраняю…':note?'Сохранено':'Новая запись';
    $('body').disabled=$('mood').disabled=false;
  }
  $('erase').disabled=!notes.some(n=>n.day===day)&&!drafts.has(day);
}
function choose(day){selected=day;return refresh(true)}
function saveNote(){
  const day=selected,body=$('body').value,mood=$('mood').value;
  const draft={body,mood};drafts.set(day,draft);
  $('status').textContent='Сохраняю…';
  db.journal(day,body,mood).then(()=>{
    if(drafts.get(day)!==draft)return;
    drafts.delete(day);
    if(selected===day){
      $('status').textContent='Сохранено';$('erase').disabled=false;
      const marks=document.querySelector('.sel .marks');
      if(marks&&!marks.querySelector('em'))marks.append(el('em'));
    }
  }).catch(()=>{if(selected===day)$('status').textContent='Ошибка записи';fail()});
}
$('body').oninput=$('mood').onchange=saveNote;
$('erase').onclick=()=>{
  const day=selected;
  dialog('Удалить запись?', '<p>Запись за '+short(day)+' и настроение будут удалены. Опыт сохранится.</p><div class="actions"><button id="cancel">Отмена</button><button id="confirm" class="primary">Удалить</button></div>');
  $('cancel').onclick=closeModal;
  $('confirm').onclick=()=>update(async()=>{await db.remove(day);drafts.delete(day)},true);
};
$('search').onclick=async()=>{
  const pages=await db.query('allNotes');
  dialog('Поиск в дневнике','<input type="search" id="term" aria-label="Поиск" autocomplete="off" placeholder="Текст или дата"><div id="results"></div>');
  const draw=()=>{
    const q=$('term').value.toLowerCase().trim();
    const node=$('results');node.replaceChildren();
    for(const p of pages.filter(p=>(p.day+' '+short(p.day)+' '+p.body+' '+p.mood).toLowerCase().includes(q))){
      node.append(btn(short(p.day)+' · '+(p.body||p.mood).slice(0,75),'Открыть '+p.day,()=>{closeModal();choose(p.day)}));
    }
    if(!node.childNodes.length)node.append(el('p','muted','Записей нет'));
  };
  $('term').oninput=draw;draw();$('term').focus();
};
$('prev').onclick=()=>choose(startOfMonth(selected,-1));
$('following').onclick=()=>choose(startOfMonth(selected,1));
$('today').onclick=()=>choose(current);
$('addHabit').onclick=()=>editor('habit');$('addTask').onclick=()=>editor('task');
$('archive').onclick=async()=>{
  const list=await db.query('archived');dialog('Архив');
  if(!list.length)$('content').append(el('p','muted','Архив пуст'));
  for(const i of list){
    const row=el('div','item');
    row.append(el('div','grow',i.title),btn('Вернуть','Восстановить',()=>update(()=>db.archive(i.id,false))));$('content').append(row);
  }
};
$('xp').onclick=async()=>{
  const skills=await db.query('skills');dialog('Опыт по навыкам');
  if(!skills.length)$('content').append(el('p','muted','Выполните первое дело, чтобы получить опыт.'));
  for(const s of skills)$('content').append(el('p','',(s.skill||'Без навыка')+' · '+s.xp+' XP'));
};
$('settings').onclick=()=>{
  dialog('Настройки','<p>Данные хранятся локально на этом устройстве.</p><button class="secondary" id="toggleDone"></button>');
  $('content').prepend(btn('Виджеты и фото','Настроить виджеты',()=>openWidgets(),'primary'));
  for(const [name,action] of [['Шрифты',typeEditor],['Раскладка',editBoard],['Живые объекты',orbitEditor],['Здоровье',healthEditor]])$('content').append(btn(name,name,()=>{closeModal();action()},'secondary'));
  const draw=()=>{$('toggleDone').textContent=config.hide?'Показывать выполненные':'Скрывать выполненные'};
  $('toggleDone').onclick=()=>{config.hide=!config.hide;document.body.classList.toggle('hide',config.hide);draw()};
  draw();
};
function editor(kind,i){
  const habit=kind==='habit';
  dialog(i?'Редактировать':habit?'Новая привычка':'Новая задача',
    '<form id="form"><label>Название<input id="title" maxlength="160" required autocomplete="off"></label>'+
    (habit?'<label>Дни недели</label><div id="week"></div>':
    '<label>Дата плана<input id="plan" type="date" required min="1900-01-01" max="9999-12-31"></label>'+
    '<label>Приоритет<select id="priority"><option value="0">Обычный</option><option value="1">Высокий</option></select></label>'+
    '<label>Подзадачи, по одной на строке<textarea rows="2" id="steps"></textarea></label>')+
    '<label>Сложность<select id="reward"><option value="10">Легко · 10 XP</option><option value="20">Обычно · 20 XP</option><option value="40">Сложно · 40 XP</option></select></label>'+
    '<label>Навык<input id="skill" maxlength="50" placeholder="Необязательно" autocomplete="off"></label>'+
    '<div id="warning" role="alert"></div><div class="actions">'+(i?'<button type="button" id="stash">В архив</button>':'')+'<button class="primary" type="submit">Сохранить</button></div></form>');
  $('title').value=i?.title||'';$('reward').value=i?.xp||20;$('skill').value=i?.skill||'';
  let days=i?.days??127;
  if(habit)weekdays.forEach((w,n)=>{
    const mask=1<<n;
    const b=btn(w,w,()=>{days^=mask;b.classList.toggle('on',!!(days&mask));b.setAttribute('aria-pressed',!!(days&mask))},days&mask?'on':'');
    b.setAttribute('aria-pressed',!!(days&mask));$('week').append(b);
  });
  else{
    $('plan').value=i?.plan||current;$('priority').value=i?.priority||0;$('steps').value=i?.steps||'';
    if(i?.done)$('plan').disabled=true;
  }
  if(i)$('stash').onclick=()=>update(()=>db.archive(i.id,true));
  $('form').onsubmit=e=>{
    e.preventDefault();
    const title=$('title').value.trim();
    if(!title||!days){$('warning').textContent=title?'Выберите хотя бы один день':'Введите название';return}
    const id=i?.id||Array.from(crypto.getRandomValues(new Uint8Array(16)),n=>n.toString(16).padStart(2,'0')).join('');
    const data={kind,id,title,days,plan:habit?i?.plan||current:$('plan').value,
      xp:Number($('reward').value),skill:$('skill').value,
      priority:habit?0:Number($('priority').value),steps:habit?'':$('steps').value.trim()};
    update(()=>db.save(data,!i));
  };
  $('title').focus();
}
function midnight(){
  const now=db.today();
  if(now!==current){
    const follow=current===selected;current=now;
    if(follow)selected=now;refresh(follow);
  }
}
function drawPlanet(){
  const c=document.querySelector('.profile canvas').getContext('2d');
  let seed=37;
  const random=()=>((seed=seed*16807%2147483647)/2147483647);
  c.translate(140,130);c.rotate(-0.4);
  for(let y=-128;y<128;y+=3)for(let x=-140;x<140;x+=3){
    const radius=Math.hypot(x,y),ring=Math.hypot(x,y*3.8);
    const z=Math.sqrt(Math.max(0,1-radius*radius/6800));
    let light=radius<82?Math.max(0.03,(-x-y)/125+z*0.14+0.1*Math.sin(y/5+z*8)):0;
    if(radius>80&&radius<83)light=.9;
    if((radius>82||y>0)&&ring>100&&ring<147)light=(Math.sin(ring*.53)+1)*.35+.08;
    if(random()<light||random()<.004){
      c.fillStyle=random()<.3?'#ececf1':'#aaa2dc';c.fillRect(x,y,2.3,2.3);
    }
  }
}
async function boot(){
  $('logo').textContent=document.title=config.name;
  $('body').disabled=$('mood').disabled=true;
  await db.migrate();await refresh(true);await initWidgets();await initStudio();
  setInterval(midnight,5000);document.addEventListener('visibilitychange',midnight);
  window.ready=true;
}
boot();