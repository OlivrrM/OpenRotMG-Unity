// Run with node Tests/WebTransport.js. No credentials or game servers involved.
const assert = require("node:assert/strict");
const vm = require("node:vm");
const fs = require("node:fs");
const path = require("node:path");
const source = fs.readFileSync(path.join(__dirname,"../Web/online.js"),"utf8");

function setup(origin) {
  const calls = [], sockets = [];
  class WebSocket {
    static CONNECTING = 0;
    static OPEN = 1;
    constructor(url) { this.url=url; this.sent=[]; this.readyState=0; sockets.push(this); }
    connect() { this.readyState=1; this.onopen(); }
    send(frame) { this.sent.push(new Uint8Array(frame)); }
    close() { this.readyState=3; }
    receive(...bytes) { this.onmessage({data:Uint8Array.from(bytes).buffer}); }
  }
  const context = {
    WebSocket, crypto:{getRandomValues(){}}, JSEncrypt:function(){}, location:{origin},
    fetch:async function(url,options){
      calls.push({url,options});
      return {ok:true,headers:{get(){return null;}},arrayBuffer:async()=>new Uint8Array([65,66]).buffer};
    },
    document:{getElementById(){return {};}},
    addEventListener(){}, ArrayBuffer, AbortController, Uint8Array
  };
  context.window=context;
  vm.runInNewContext(source,context);
  return {bridge:context.realmBridge,calls,sockets};
}

async function check() {
  const api="https://game.openrotmg.org/legacy-api/native-char/list";
  for (const name of ["https://olivrrm.github.io","http://localhost:37851","https://openrotmg.org.invalid"]) {
    const {bridge:b,calls,sockets}=setup(name);
    assert(!b.available);
    assert.equal(b.post(api,new Uint8Array(5)),0);
    assert.equal(b.open(),0);
    assert.equal(calls.length+sockets.length,0);
  }
  for (const direct of [false,true]) {
    const {bridge:b,calls,sockets}=setup(direct?"https://openrotmg.org":"http://127.0.0.1:37851");
    assert(b.available);
    assert.equal(b.post(api+"?extra",new Uint8Array(0)),0);
    assert.equal(b.post("https://example.org/",new Uint8Array(0)),0);
    const form=new Uint8Array([1,2]);
    const req=b.post(api,form);
    form.fill(0);
    assert.equal(b.length(req),0);
    await new Promise(resolve=>setImmediate(resolve));
    assert.equal(calls.length,1);
    assert.equal(calls[0].options.redirect,"error");
    assert.equal(calls[0].options.credentials,"omit");
    assert.equal(calls[0].url,direct?api:"/legacy-api/native-char/list");
    assert.deepEqual([...calls[0].options.body],[1,2]);
    const output=new Uint8Array(3);
    assert.equal(b.read(req,output),1);
    assert.deepEqual([...output],[1,65,66]);
    b.close(req);
    for (const action of ["register","verify","sendVerifyEmail","changePassword","forgotPassword"]) {
      const path="/legacy-api/account/"+action;
      const handle=b.post("https://game.openrotmg.org"+path,new Uint8Array([9]));
      assert(handle>0);
      await new Promise(resolve=>setImmediate(resolve));
      assert.equal(calls[calls.length-1].url,direct?"https://game.openrotmg.org"+path:path);
      b.close(handle);
    }
    assert.equal(b.post("https://game.openrotmg.org/legacy-api/account/unknown",new Uint8Array([1])),0);
    const id=b.open(), socket=sockets[0];
    assert.equal(socket.url,direct?"wss://game.openrotmg.org/game":"ws://127.0.0.1:37851/game");
    const hello=new Uint8Array([0,0,0,5,17]);
    assert.equal(b.send(id,hello),1);
    hello.fill(0);
    socket.connect();
    assert.deepEqual([...socket.sent[0]],[0,0,0,5,17]);
    socket.receive(0,0);
    socket.receive(0,6,1);
    assert.equal(b.length(id),0);
    socket.receive(2,0,0,0,5,3);
    assert.equal(b.length(id),6);
    const frame=new Uint8Array(6);
    assert.equal(b.read(id,frame),1);
    assert.deepEqual([...frame],[0,0,0,6,1,2]);
    assert.equal(b.length(id),5);
    const next=b.open();
    b.close(id);
    assert.equal(b.length(id),-1);
    assert.equal(b.length(next),0);
    sockets[1].receive(0,16,0,1);
    assert.equal(b.length(next),-1);
    assert.equal(sockets[1].readyState,3);
    b.close(next);
  }
  console.log("WebGL transport tests passed");
}
check().catch(e=>{console.error(e);process.exitCode=1;});
