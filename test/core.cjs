// Connect the exact client to a temporary SQLite file without a browser.
const {DatabaseSync}=require('node:sqlite');
const fs=require('node:fs'),os=require('node:os'),path=require('node:path');
const assert=require('node:assert/strict');
const sql=require('../assets/sql.json'),config=require('../assets/config.json');
const {createStore,level}=new Function('config',fs.readFileSync('assets/core.js','utf8')+
  '\nreturn {createStore,level};')(config);
const file=path.join(fs.mkdtempSync(path.join(os.tmpdir(),'void-test-')),'test.db');
let connection,now=new Date(2026,11,31,23,59,59);
function open(){
 connection=new DatabaseSync(file);
 connection.exec('PRAGMA foreign_keys=ON');
}
async function send(batch){
 connection.exec('BEGIN IMMEDIATE');
 try{
   const rows=batch.map(([key,...args])=>{
     const statement=connection.prepare(sql[key]);
     const params=args.map(String);
     if(sql[key].includes('?1')){
       return statement.all(Object.fromEntries(params.map((v,i)=>['?'+(i+1),v])));
     }
     return statement.all(...params);
   });
   connection.exec('COMMIT');return rows;
 }catch(e){connection.exec('ROLLBACK');throw e}
}
const db=createStore(send,()=>now);
const total=async()=> (await db.query('total'))[0].total;
async function test(){
 open();
 await send(config.migrations[0].map(k=>[k]));
 await db.journal('2026-12-30','До миграции','Хорошо');
 await db.migrate();await db.migrate();
 assert.equal((await db.query('allNotes'))[0].body,'До миграции');
 assert.equal((await db.query('version'))[0].user_version,2);
 console.log('PASS migration 1 -> 2, repeat');
 const day=db.today();
 const task={id:'t',kind:'task',title:'A',plan:'2026-12-29',days:127,xp:20,skill:'S',priority:0,steps:''};
 const habit={...task,id:'h',kind:'habit',title:'B'};
 await db.save(task,true);await db.save(habit,true);
 task.plan='2026-12-30';await db.save(task,false);
 assert.equal(await total(),0);
 await db.mark('t');await db.mark('t');assert.equal(await total(),20);
 await db.mark('h',false);await db.mark('h',false);assert.equal(await total(),30);
 await db.mark('h');await db.mark('h');assert.equal(await total(),40);
 await db.journal(day,'Повторное открытие 🚀','Хорошо');
 const [items,,marks,pages,history]=await db.load(day,true);
 assert.equal(items.length,2);assert.equal(marks[0].n,2);
 assert.equal(pages.length,2);assert.equal(history.length,2);
 assert.equal(history[0].day,day);assert.equal(history[0].utc,now.toISOString());
 assert.equal(history.find(r=>r.item==='t').plan,task.plan);
 console.log('PASS move, double tap, 10+10, independent aggregates');
 connection.close();open();await db.migrate();
 assert.equal(await total(),40);
 assert.equal((await db.load(day,true))[5][0].body,'Повторное открытие 🚀');
 await db.save({...habit,xp:40,skill:'New'},false);
 assert.equal((await db.query('skills'))[0].xp,40);
 await db.undo('h',day);assert.equal(await total(),20);
 await db.undo('t',day);await db.undo('t',day);
 const result=await db.load(day,true);
 assert.equal(await total(),0);assert.equal(result[2].length,0);
 assert.equal(result[5][0].mood,'Хорошо');
 console.log('PASS restart, edited reward, undo last, journal preserved');
 await db.mark('t');await db.mark('h');
 now=new Date(2027,0,1,0,0,1);
 await db.mark('t');await db.mark('h');
 assert.equal(await total(),100);
 assert.equal((await db.load(day,true))[2][0].n,2);
 assert.equal((await db.load(db.today(),true))[2][0].n,1);
 assert.equal((await db.load(db.today(),true))[3].length,0);
 assert.equal((await db.load(db.today(),true))[5].length,0);
 await db.save({...habit,id:'off',days:1},true);await db.mark('off');
 assert.equal(await total(),100);
 await db.archive('h',true);assert.equal((await db.query('archived')).length,1);
 assert.equal((await db.load(day,true))[4].length,2);await db.archive('h',false);
 await assert.rejects(send([['undo','t',day],['edit','A',day,127,99,'',0,'','t']]));
 assert.equal(await total(),100);
 assert.deepEqual([0,99,100,249,250,449,450].map(n=>level(n).number),[1,1,2,2,3,3,4]);
 const image='data:image/jpeg;base64,'+'A'.repeat(740000);
 const style={width:2,height:280,colors:{card:'#445566'},opacity:55,x:43,y:39,zoom:150};
 await db.saveWidget('narrow','task',style,image);
 await db.saveWidget('wide','task',{width:9,height:320},'');
 await db.saveWidget('global','palette',{a:'#bcb7e5'},'');
 connection.close();open();await db.migrate();
 const mobile=(await db.widgets('narrow'))[0];
 assert.equal(mobile.photo===image,true);
 assert.deepEqual(JSON.parse(mobile.style),style);
 assert.equal(JSON.parse((await db.widgets('wide'))[0].style).width,9);
 await db.clearWidget('narrow','task');
 assert.equal((await db.widgets('narrow')).length,0);
 assert.equal((await db.widgets('wide')).length,1);
 assert.equal((await db.widgets('global')).length,1);
 assert.equal(await total(),100);
 assert.equal((await db.load(day,true))[5].length,1);
 console.log('PASS widget sizes, photo, theme, screen separation, reset and restart');
 const {yearCells,nightInfo,adjustBox,particle}=new Function('window','media',
  ['core','health','studio','orbit'].map(f=>fs.readFileSync('assets/'+f+'.js','utf8')).join('\n')+
  '\nreturn {yearCells,nightInfo,adjustBox,particle}')({addEventListener(){}},{fonts:[]});
 const night=nightInfo(new Date(2026,11,31,23,30),new Date(2027,0,1,7,15));
 assert.equal(night.key,'2027-01-01');assert.equal(night.fields[3],465);
 await db.saveWidget('sleep','timer',{utc:'2026-12-31T20:00:00Z'},'');
 await db.healthWrite(night.key,[night.fields,['count',7891],['water',1700],['mood',4],['energy',3]],true);
 assert.equal((await db.widgets('sleep')).length,0);
 await db.healthWrite(night.key,[['count',8012]]);
 assert.equal((await db.healthYear(2026)).length,0);
 const metrics=await db.healthYear(2027);
 assert.equal(yearCells(2027,metrics,'minutes')[0].value,465);
 assert.equal(yearCells(2027,metrics,'steps')[0].value,8012);
 assert.equal(yearCells(2028,[],'steps').length,366);
 assert.equal(yearCells(2027,[],'steps').length,365);
 assert.throws(()=>nightInfo(new Date(2027,1,2),new Date(2027,1,1)));
 for(const w of [360,1366]){
  const box={x:0,y:0,w:.5,h:200};
  assert.equal(adjustBox(box,'move',w,99,w,true).x,.5);
  assert.equal(adjustBox(box,'move',0,99,w,true).y,100);
  assert.equal(adjustBox(box,'move',0,99,w,false).y,99);
  assert.equal(adjustBox(box,'resize',0,-500,w,false).h,120);
 }
 for(const kind of ['saturn','hole','galaxy','sphere','dna','wave','cube','stars']){
  for(let j=0;j<1000;j++)assert(particle(kind,j,-24).every(Number.isFinite));
 }
 await db.replaceFont('x'.repeat(990000));
 assert.equal((await db.widgets('ownFont')).length,2);
 await db.replaceFont('short');
 assert.equal((await db.widgets('ownFont')).length,1);
 await db.saveWidget('interface','font',{index:3},'');
 connection.close();open();
 assert.equal((await db.healthDay(night.key)).steps,8012);
 assert.equal(JSON.parse((await db.widgets('interface'))[0].style).index,3);
 console.log('PASS sleep, step correction, years, grid/free drag, particle math and fonts');
 await db.remove(day);assert.equal((await db.load(day,true))[5].length,0);
 console.log('PASS midnight, year/month boundary, day off, archive, transaction rollback, levels, delete');
}
test().finally(()=>{connection.close();fs.unlinkSync(file);fs.rmdirSync(path.dirname(file))});