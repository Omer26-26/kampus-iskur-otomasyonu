const {readFileSync}=require('node:fs');
const vm=require('node:vm');
const assert=require('node:assert/strict');
const token='123456789012345678901234567890ab.60000000.'+'a'.repeat(64);
const sample='https://iskur.example/Program?view=attendance&token='+token;
function setup(){
    const handlers={},events={};let ready,frame,stopped=0,submitted=0,decode=sample;
    const element=()=>({hidden:false,disabled:false,textContent:'',value:'',addEventListener(name,fn){this[name]=fn;}});
    const start=element(),stop=element(),camera=element(),payload=element(),submit=element(),status=element();
    const video={readyState:2,videoWidth:640,videoHeight:480,srcObject:null,play:async()=>{}};
    const elements={'[data-qr-start]':start,'[data-qr-stop]':stop,'[data-qr-camera]':camera,'[data-qr-video]':video,'[data-qr-payload]':payload,'[data-qr-submit]':submit,'[data-qr-camera-status]':status};
    const form={dataset:{locationConfigured:'true'},querySelector:selector=>elements[selector]||null,requestSubmit(button){assert.equal(button,undefined);submitted++;}};
    const media={getTracks:()=>[{stop(){stopped++;}}]};let getMedia=async()=>media;
    const document={hidden:false,querySelector:selector=>selector==='[data-dynamic-qr]'?form:null,addEventListener(name,fn){if(name==='DOMContentLoaded')ready=fn;else handlers[name]=fn;},createElement:()=>({getContext:()=>({drawImage(){},getImageData:()=>({data:new Uint8ClampedArray(4)})})})};
    const window={isSecureContext:true,jsQR:()=>decode?{data:decode}:null,addEventListener(name,fn){events[name]=fn;}};
    vm.runInNewContext(readFileSync('wwwroot/js/attendance-scanner.js','utf8'),{document,window,location:{origin:'https://iskur.example'},URL,navigator:{mediaDevices:{getUserMedia:()=>getMedia()}},requestAnimationFrame:fn=>{frame=fn;return 1;},cancelAnimationFrame(){},Uint8ClampedArray,Boolean,Math});ready();
    return {start,stop,camera,payload,submit,status,document,handlers,events,media,read:()=>frame(200),stopped:()=>stopped,submitted:()=>submitted,setMedia:fn=>{getMedia=fn;},setDecode:value=>{decode=value;},window};
}
(async()=>{
    let t=setup();await t.start.click();t.read();assert.equal(t.submitted(),1);assert.equal(t.payload.value,token);assert.equal(t.stopped(),1);console.log('PASS: Güncel dinamik QR tek kez gönderilir ve kamera kapanır');
    t=setup();t.setDecode('https://example.invalid/Program?token='+token);await t.start.click();t.read();assert.equal(t.submitted(),0);console.log('PASS: Başka kaynaktaki QR reddedilir');
    t=setup();t.setDecode('ISKUR:1:123456789012345678901234567890ab');await t.start.click();t.read();assert.equal(t.submitted(),0);console.log('PASS: Eski sabit afiş istemcide reddedilir');
    t=setup();let resolve;t.setMedia(()=>new Promise(r=>resolve=r));const pending=t.start.click();t.stop.click();resolve(t.media);await pending;assert.equal(t.stopped(),1);assert.equal(t.submitted(),0);console.log('PASS: Kamera açılırken iptal edilen akış kapanır');
    t=setup();await t.start.click();t.document.hidden=true;t.handlers.visibilitychange();assert.equal(t.stopped(),1);console.log('PASS: Gizli sekmede kamera kapanır');
    t=setup();t.setMedia(async()=>{const error=new Error();error.name='NotAllowedError';throw error;});await t.start.click();assert.match(t.status.textContent,/izni verilmedi/);console.log('PASS: Kamera izni reddi açıklanır');
    t=setup();t.window.isSecureContext=false;await t.start.click();assert.match(t.status.textContent,/HTTPS/);assert.equal(t.submitted(),0);console.log('PASS: Güvensiz bağlantıda kamera açılmaz');
    console.log('RESULT: 7 dinamik QR istemci kontrolü başarılı.');
})().catch(error=>{console.error(error);process.exitCode=1;});
