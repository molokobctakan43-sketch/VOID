'use strict';
const pad = n => String(n).padStart(2, '0');
function dateKey(d) {
  return d.getFullYear()+'-'+pad(d.getMonth()+1)+'-'+pad(d.getDate());
}
function asDate(key) {return new Date(key+'T12:00:00')}
function startOfMonth(key,offset=0) {
  const d=asDate(key);
  return dateKey(new Date(d.getFullYear(),d.getMonth()+offset,1,12));
}
function weekday(key){return (asDate(key).getDay()+6)%7}
function level(xp){
  let number=1, cost=100;
  while(xp>=cost){xp-=cost; number++; cost+=50}
  return {number,cost,xp};
}
function createStore(send,clock=()=>new Date()){
  const today=()=>dateKey(clock());
  async function migrate(){
    const [[{user_version:v}]]=await send([['version']]);
    if(v>config.migrations.length) throw Error('schema');
    const updates=config.migrations.slice(v).flat().map(key=>[key]);
    await send([...updates,['widgetSchema'],['healthTable']]);
  }
  function save(i,isNew){
    let fields=[i.title.trim(),i.plan,i.days,i.xp,i.skill.trim(),i.priority,i.steps];
    return send([isNew?['create',i.id,i.kind,...fields]:['edit',...fields,i.id]]);
  }
  function mark(id,full=true){
    const now=clock(), day=dateKey(now), utc=now.toISOString();
    const batch=[['mark',day,utc,full?'1':'0',id,1<<weekday(day)]];
    if(full)batch.push(['upgrade',utc,id,day]);
    return send(batch);
  }
  function load(selected,read){
    const from=startOfMonth(selected),to=startOfMonth(selected,1),day=today();
    const batch=[['list',day,1<<weekday(day)],['total'],['month',from,to],
      ['pages',from,to],['history',selected]];
    if(read)batch.push(['read',selected]);
    return send(batch);
  }
  function journal(day,body,mood){
    return send([['note',day,body,mood,clock().toISOString()]]);
  }
  return {today,migrate,save,mark,load,journal,
    replaceFont:async raw=>send([['dropOwnFont'],...raw.match(/.{1,500000}/g).map((p,i)=>['putWidget','ownFont',String(i),'{}',p])]),
    healthDay:async key=>(await send([['healthDay',key]]))[0][0]||{},
    healthYear:async year=>(await send([['year',year+'-01-01',(year+1)+'-01-01']]))[0],
    healthWrite:(key,fields,stop=false)=>send([['dayInit',key],...fields.map(f=>[...f,key]),...(stop?[['clearWidget','sleep','timer']]:[])]),
    widgets:async screen=>(await send([['widgets',screen]]))[0],
    saveWidget:(screen,id,style,photo)=>send([['putWidget',screen,id,JSON.stringify(style),photo]]),
    clearWidget:(screen,id)=>send([['clearWidget',screen,id]]),
    undo:(id,date)=>send([['undo',id,date]]),
    archive:(id,flag)=>send([['archive',flag?1:0,id]]),
    remove:day=>send([['remove',day]]),
    query:async name=>(await send([[name]]))[0]};
}
function transport(){
  const waiting=new Map();
  let next=0;
  window.voidReply=raw=>{
    if(typeof raw==='string'&&raw.startsWith('face:'))return;
    const msg=typeof raw==='string'?JSON.parse(raw):raw;
    const pending=waiting.get(msg.id);
    if(!pending)return;
    waiting.delete(msg.id);
    if(msg.error)pending.reject(Error('storage'));else pending.resolve(msg.rows);
  };
  if(window.chrome?.webview)window.chrome.webview.addEventListener('message',e=>window.voidReply(e.data));
  return batch=>new Promise((resolve,reject)=>{
    const id=++next, data=JSON.stringify({id,batch});
    waiting.set(id,{resolve,reject});
    if(window.VoidHost)window.voidReply(window.VoidHost.call(data));
    else if(window.VoidDart)window.VoidDart.postMessage(data);
    else window.chrome.webview.postMessage(data);
  });
}