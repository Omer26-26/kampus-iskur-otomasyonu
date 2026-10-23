const {readFileSync}=require('node:fs');
const vm=require('node:vm');
const assert=require('node:assert/strict');
const sample='ISKUR:1:123456789012345678901234567890ab';
function setup(){
 const handlers={};const events={};let ready,frame,stopped=0,submitted=0,decode=sample;
 const element=()=>({hidden:false,disabled:false,textContent:'',value:'',addEventListener(name,fn){this[name]=fn;}});
 const start=element(),stop=element(),camera=element(),payload=element(),status=element();
 const video={readyState:2,videoWidth:640,videoHeight:480,srcObject:null,play:async()=>{}};
 const elements={'[data-qr-start]':start,'[data-qr-stop]':stop,'[data-qr-camera]':camera,'[data-qr-video]':video,'[data-qr-payload]':payload,'[data-qr-camera-status]':status};
 const form={dataset:{},querySelector:selector=>elements[selector]||null,requestSubmit(){submitted++;}};
 const media={getTracks:()=>[{stop(){stopped++;}}]};let getMedia=async()=>media;
 const document={hidden:false,querySelector:()=>form,addEventListener(name,fn){if(name==='DOMContentLoaded')ready=fn;else handlers[name]=fn;},createElement:()=>({getContext:()=>({drawImage(){},getImageData:()=>({data:new Uint8ClampedArray(4)})})})};
 const window={isSecureContext:true,jsQR:()=>decode?{data:decode}:null,addEventListener(name,fn){events[name]=fn;}};
 vm.runInNewContext(readFileSync('wwwroot/js/attendance-scanner.js','utf8'),{document,window,navigator:{mediaDevices:{getUserMedia:()=>getMedia()}},requestAnimationFrame:fn=>{frame=fn;return 1;},cancelAnimationFrame(){},Uint8ClampedArray,Boolean,Math});ready();
 return {start,stop,camera,payload,status,document,handlers,events,media,read:()=>frame(200),stopped:()=>stopped,submitted:()=>submitted,setMedia:fn=>{getMedia=fn;},setDecode:value=>{decode=value;}};
}
(async()=>{
 let t=setup();await t.start.click();t.read();assert.equal(t.submitted(),1);assert.equal(t.payload.value,sample);assert.equal(t.stopped(),1);assert.equal(t.camera.hidden,true);console.log('PASS QR okununca kamera durur ve tek gönderim yapılır');
 t=setup();t.setDecode('https://example.invalid');await t.start.click();t.read();assert.equal(t.submitted(),0);assert.match(t.status.textContent,/değil/);t.stop.click();assert.equal(t.stopped(),1);console.log('PASS Yabancı QR konum veya devam isteği başlatmaz');
 t=setup();let resolve;t.setMedia(()=>new Promise(r=>resolve=r));const pending=t.start.click();t.stop.click();resolve(t.media);await pending;assert.equal(t.stopped(),1);assert.equal(t.submitted(),0);console.log('PASS Kamera izni beklenirken iptal edilen akış açılan kamerayı kapatır');
 t=setup();await t.start.click();t.document.hidden=true;t.handlers.visibilitychange();assert.equal(t.stopped(),1);console.log('PASS Sekme gizlenince kamera kapanır');
 t=setup();t.setMedia(async()=>{const error=new Error();error.name='NotAllowedError';throw error;});await t.start.click();assert.match(t.status.textContent,/izni verilmedi/);assert.equal(t.start.disabled,false);console.log('PASS Kamera izni reddi açıklanır ve tekrar deneme açılır');
})().catch(error=>{console.error(error);process.exitCode=1;});
