(async()=>{
 const sleep=ms=>new Promise(r=>setTimeout(r,ms));
 const assert=(ok,label)=>{if(!ok)throw Error(label)};
 const wait=async(fn,label)=>{for(let i=0;i<150;i++){if(fn())return;await sleep(40)}throw Error(label)};
 const send=result=>window.chrome.webview.postMessage('TEST:'+result);
 try{
  await wait(()=>window.ready,'boot');
  const sync=()=>wait(()=>!busy&&!drafts.size&&!$('body').disabled,'busy');
  const total=()=>Number($('xp').textContent.split(' ')[0]);
  const hit=async selector=>{document.querySelector(selector).click();await sync()};
  const enter=async(kind,name)=>{
   $(kind).click();$('title').value=name;$('skill').value='Тест';
   $('form').requestSubmit();await sync();
  };
  if(!items.length){
   await enter('addHabit','Тестовая привычка');await enter('addTask','Тестовая задача');
   assert(items.length===2,'insert');
   const c=document.querySelector('#tasks .check');c.click();c.click();await sync();
   assert(total()===20,'double');
   await hit('#habits button.reward');assert(total()===30,'half');
   await sleep(450);await hit('#habits .check');assert(total()===40,'full');
   $('body').value='Проверка сохранения 🪐';$('body').dispatchEvent(new Event('input'));
   await choose(startOfMonth(current,-1));await sync();assert(!$('body').value,'wrong day');
   await choose(current);await sync();
   assert(document.querySelector('.sel em')&&document.querySelector('.sel i'),'marks');
   assert($('body').value==='Проверка сохранения 🪐','autosave');
   send('PASS1');
  }else{
   assert(items.length===2&&total()===40&&$('body').value==='Проверка сохранения 🪐','restart');
   await hit('#tasks .check');await hit('#habits .check');
   assert(!total()&&!document.querySelector('.sel i')&&document.querySelector('.sel em'),'undo');
   $('search').click();await wait(()=>$('term'),'search');$('term').value='ПРОВЕРКА';$('term').oninput();
   assert($('results').querySelector('button'),'find');closeModal();
   $('erase').click();$('cancel').click();assert($('body').value,'cancel delete');
   $('erase').click();await hit('#confirm');assert(!$('body').value&&!document.querySelector('.sel em'),'delete');
   send('PASS2');
  }
 }catch(e){send('FAIL '+e.message.slice(0,60))}
})();