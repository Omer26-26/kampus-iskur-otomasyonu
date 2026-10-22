const {readFileSync}=require('node:fs');
const vm=require('node:vm');
const assert=require('node:assert/strict');
(async()=>{
    let now=1800000000000, requests=0, tick, resolve, reject, cleared=false;
    const events={};
    const element=()=>({textContent:'',innerHTML:'',dataset:{tokenUrl:'/Program/Token?id=synthetic'},setAttribute(){},removeAttribute(){},replaceChildren(){this.innerHTML='';}});
    const output=element(),status=element(),token=element();
    const document={hidden:false,getElementById:id=>({qr:output,status,token}[id])};
    const context={document,window:{addEventListener:(name,handler)=>events[name]=handler},Date:class extends Date{static now(){return now;}},AbortController,TypeError,Error,Number,Math,
        setInterval:fn=>{tick=fn;return 1;},clearInterval:()=>{cleared=true;},setTimeout:()=>2,clearTimeout(){},
        fetch:()=>{requests++;return new Promise((yes,no)=>{resolve=yes;reject=no;});}};
    vm.runInNewContext(readFileSync('wwwroot/js/qr.js','utf8'),context);
    const flush=()=>new Promise(setImmediate);
    assert.equal(requests,1);
    tick();tick();assert.equal(requests,1);
    console.log('PASS: Bekleyen QR isteği sırasında ikinci istek başlatılmaz');
    resolve({ok:true,json:async()=>({svg:'<svg/>',token:'signed-token',expires:now/1000+30})});await flush();
    assert.equal(token.textContent,'signed-token');assert.equal(output.innerHTML,'<svg/>');
    console.log('PASS: Geçerli QR ve elle giriş kodu birlikte gösterilir');
    now+=30000;tick();assert.equal(token.textContent,'');assert.equal(output.innerHTML,'');assert.equal(requests,2);
    console.log('PASS: Süresi biten görsel ve elle giriş kodu birlikte temizlenir');
    reject(new TypeError('offline'));await flush();
    for(let i=0;i<4;i++){now+=1000;tick();}assert.equal(requests,2);
    now+=1000;tick();assert.equal(requests,3);
    console.log('PASS: Bağlantı hatasında en az beş saniye beklenir');
    resolve({ok:false,status:403});await flush();assert.equal(token.textContent,'');assert.match(status.textContent,/yetkisi/);
    console.log('PASS: Yetki hatası başarı sayılmaz ve eski kod kalmaz');
    document.hidden=true;now+=6000;tick();assert.equal(requests,3);
    console.log('PASS: Gizli sekmede yeni ağ isteği başlatılmaz');
    events.pagehide();assert.equal(cleared,true);assert.equal(token.textContent,'');
    console.log('PASS: Sayfadan ayrılırken zamanlayıcı ve kod temizlenir');
    console.log('RESULT: 7 QR istemci kontrolü başarılı.');
})().catch(error=>{console.error(error);process.exitCode=1;});
