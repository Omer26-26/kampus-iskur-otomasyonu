const {readFileSync}=require('node:fs');
const vm=require('node:vm');
const assert=require('node:assert/strict');
function setup({cards=false,url='http://localhost/Program?year=2026&view=plan'}={}){
 const ready=[],events={},location={};let address=new URL(url);
 function sync(){for(const key of ['href','pathname','search','hash'])location[key]=address[key];}sync();
 function element(dataset={}){return {dataset,attributes:{},handlers:{},classList:{toggle(){}},setAttribute(k,v){this.attributes[k]=v;},removeAttribute(k){delete this.attributes[k];},addEventListener(k,v){this.handlers[k]=v;},focus(){this.focused=true;},scrollIntoView(){this.scrolled=true;}};}
 const names=['overview','plan','leave','attendance','tasks','registration','assignment','reports','management','calendar','profile'];
 const links=names.map(name=>element({workspaceView:name}));
 const tabs=names.map(name=>element({panelTarget:name}));
 const panels=Object.fromEntries(names.map(name=>[name,element()]));
 const card={querySelectorAll:()=>tabs,querySelector:selector=>panels[selector.match(/"(\w+)"/)[1]]};
 const title=element(),empty=element(),records=element(),checkin=element(),viewField=element();
 const sections=names.map(name=>element({workspaceSection:name}));
 const shared=element({workspaceSection:'registration plan leave attendance tasks'});sections.push(shared);
 const root={dataset:{userRole:'STUDENT'},querySelectorAll:selector=>selector==='[data-workspace-section]'?sections:selector==='.program-student'&&cards?[card]:[],querySelector:selector=>({'[data-workspace-heading]':records,'[data-workspace-title]':title,'[data-workspace-empty-title]':empty,'#program-records':records,'#program-checkin':checkin,'input[name="view"]':viewField}[selector])};
 const document={title:'Genel bakış - Üniversite',addEventListener:(name,fn)=>ready.push(fn),querySelector:()=>root,querySelectorAll:selector=>selector==='[data-workspace-view]'?links:[],getElementById:()=>null};
 const history={pushState:(_,__,value)=>{address=new URL(value,address);sync();}};
 vm.runInNewContext(readFileSync('wwwroot/js/program.js','utf8'),{document,window:{addEventListener:(name,fn)=>events[name]=fn},location,history,URL,URLSearchParams,console});ready.forEach(fn=>fn());
 return {document,sections,shared,links,tabs,panels,title,empty,records,checkin,viewField,location,events,setUrl(value){address=new URL(value,address);sync();},click(name,extra={}){let prevented=false;links[names.indexOf(name)].handlers.click({button:0,preventDefault(){prevented=true;},...extra});return prevented;}};
}
const blank=setup();assert.equal(blank.title.textContent,'Çalışma planı');assert.match(blank.empty.textContent,/Çalışma planı/);console.log('PASS: Boş katılımda doğrudan plan URL başlığı');
assert.equal(blank.click('leave'),true);assert.equal(blank.title.textContent,'İzin işlemleri');assert.equal(blank.records.focused,true);assert.match(blank.location.search,/year=2026/);assert.match(blank.location.search,/view=leave/);assert.equal(blank.viewField.value,'leave');console.log('PASS: Boş katılımda menü çalışır, filtre ve seçili görünüm korunur');
blank.setUrl('?view=plan');blank.events.popstate();assert.equal(blank.title.textContent,'Çalışma planı');console.log('PASS: Geri/ileri görünümü geri yükler');
const before=blank.location.href;assert.equal(blank.click('tasks',{ctrlKey:true}),false);assert.equal(blank.location.href,before);console.log('PASS: Ctrl tıklama normal yeni sekme davranışını korur');
const full=setup({cards:true});assert.equal(full.panels.plan.hidden,false);assert.equal(full.panels.overview.hidden,true);full.click('tasks');assert.equal(full.panels.tasks.hidden,false);assert.equal(full.panels.plan.hidden,true);console.log('PASS: Kayıtlı katılımda doğru panel açılır');
full.tabs[2].handlers.click();assert.equal(full.panels.leave.hidden,false);console.log('PASS: Kart sekmesi URL ve panelleri birlikte değiştirir');
full.click('attendance');assert.equal(full.checkin.open,true);assert.equal(full.panels.attendance.hidden,false);console.log('PASS: Devam görünümü QR bölümünü açar');
const legacy=setup({url:'http://localhost/Program#leave'});assert.equal(legacy.title.textContent,'İzin işlemleri');console.log('PASS: Eski yer imi bağlantıları çalışır');
for(const name of ['overview','profile','registration','calendar','plan','assignment','leave','attendance','tasks','reports','management']){
 blank.click(name);
 assert.equal(blank.sections.find(s=>s.dataset.workspaceSection===name).hidden,false);
 assert.equal(blank.shared.hidden,!blank.shared.dataset.workspaceSection.split(' ').includes(name));
 assert.equal(blank.sections.filter(s=>s!==blank.shared&&!s.hidden).length,1);
 assert.equal(blank.document.title,blank.records.textContent+' - Üniversite');
 console.log('PASS: '+name+' yalnız kendi içeriğini gösterir ve sekme başlığını günceller');
}
const report=setup({url:'http://localhost/Program?view=plan#program-reports'});assert.equal(report.title.textContent,'Dönem raporları');assert.equal(report.shared.hidden,true);console.log('PASS: Eski rapor bağlantısı gerçek rapor ekranını açar');
const fromCalendar=setup({url:'http://localhost/Program?view=calendar&calendarMode=week&day=2026-10-22'});fromCalendar.click('plan');assert.equal(fromCalendar.location.search.includes('calendarMode'),false);assert.equal(fromCalendar.location.search.includes('day='),false);console.log('PASS: Takvim kip ve gün bilgisi başka ekrana taşınmaz');
console.log('RESULT: 21 gezinme kontrolü başarılı.');


