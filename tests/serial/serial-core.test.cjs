const test = require("node:test");
const assert = require("node:assert/strict");
const {SerialFramer, SerialScanner} = require("../../src/Passero.Framework.NT.Barcode/Browser/serial-core.js");
const b = x => Buffer.from(x,"base64");
test("CRLF framing, packet boundaries, GS preserved, idle flush", async () => {
    const scans = [], errors = [];
    const framer = new SerialFramer(x => scans.push(b(x)),x=>errors.push(x),10);
    framer.push([65,29]); framer.push([66,13,10,67,13,68]);
    await new Promise(resolve=>setTimeout(resolve,30));
    assert.deepEqual(scans,[Buffer.from([65,29,66]),Buffer.from([67]),Buffer.from([68])]);
    assert.deepEqual(errors,[]);
});
test("overflow discards whole frame, recover at delimiter", () => {
    const scans = [], errors = [];
    const framer = new SerialFramer(x=>scans.push(b(x)),x=>errors.push(x),0);
    framer.push(new Uint8Array(8193));
    framer.push([65,13,66,10]);
    assert.equal(errors.length,1);
    assert.deepEqual(scans,[Buffer.from([66])]);
});
test("dispose cancels pending read, releases lock, removes listener", async () => {
    let events=[], close=0, remove=0, release=0, finish;
    const port={
        getInfo:()=>({usbVendorId:1,usbProductId:2}),
        open:async()=>{},
        close:async()=>{close++},
        readable:{getReader:()=>({
            read:()=>new Promise(resolve=>{finish=resolve}),
            cancel:async()=>finish({done:true}),
            releaseLock:()=>{release++}
        })}
    };
    const scanner = new SerialScanner({baudRate:9600,idleMs:0},{
        scan: x=>events.push(x), error:x=>events.push(x),
        connected:()=>events.push("connected"), disconnected:()=>events.push("disconnected")
    },{addEventListener(){},removeEventListener(){remove++},requestPort:async()=>port});
    assert.equal(await scanner.connect(),true);
    await scanner.dispose();
    assert.equal(close,1); assert.equal(remove,1); assert.equal(release,1);
    assert.deepEqual(events,["connected"]);
});
test("picker cancellation can retry", async () => {
    let errors=0, attempts=0;
    const scanner=new SerialScanner({baudRate:9600,idleMs:0},
        {scan(){},error(){errors++},connected(){},disconnected(){}},
        {addEventListener(){},removeEventListener(){},requestPort:async()=>{attempts++;throw new Error("cancel");}});
    assert.equal(await scanner.connect(),false);
    assert.equal(await scanner.connect(),false);
    assert.equal(attempts,2); assert.equal(errors,2);
    await scanner.dispose();
});
test("unsupported Web Serial reports failure without throwing", async () => {
    let errors=0;
    const scanner=new SerialScanner({baudRate:9600,idleMs:0},
        {scan(){},error(){errors++},connected(){},disconnected(){}},null);
    assert.equal(await scanner.connect(),false); assert.equal(errors,1);
    await scanner.dispose();
});

test("browser module exposes scan queue and closes selected port", async () => {
    globalThis.PasseroSerial = {SerialScanner,SerialFramer};
    const original = Object.getOwnPropertyDescriptor(globalThis,"navigator");
    let finish, reads = 0, closed = 0;
    const port = {
        getInfo:()=>({usbVendorId:5,usbProductId:7}), open:async()=>{},
        close:async()=>{closed++},
        readable:{getReader:()=>({
            read:()=> ++reads === 1 ? Promise.resolve({value:new Uint8Array([65,29,66,13]),done:false}) :
                new Promise(resolve=>{finish=resolve}),
            cancel:async()=>finish({done:true}),releaseLock(){}
        })}
    };
    Object.defineProperty(globalThis,"navigator",{configurable:true,value:{serial:{
        addEventListener(){},removeEventListener(){},requestPort:async()=>port
    }}});
    try {
        const module = await import("../../src/Passero.Framework.NT.Barcode/Browser/serial-browser.mjs");
        const id = module.create(9600,0,0,0);
        assert.equal(await module.connect(id),true);
        assert.match(module.poll(id),/^connected:/);
        assert.equal(module.poll(id),"scan:"+Buffer.from([65,29,66]).toString("base64"));
        assert.equal(module.poll(id),"");
        await module.close(id);
        assert.equal(closed,1);
    } finally {
        if (original) Object.defineProperty(globalThis,"navigator",original);
        else delete globalThis.navigator;
        delete globalThis.PasseroSerial;
    }
});

test("port lease shared between instances, released on close or open failure", async () => {
    const makePort = () => {
        let finish;
        return {opens:0, closes:0, fail:false, getInfo:()=>({usbVendorId:1,usbProductId:2}),
            async open(){this.opens++; if(this.fail) throw new Error("open failed");},
            async close(){this.closes++;},
            readable:{getReader:()=>({read:()=>new Promise(resolve=>{finish=resolve}),
                cancel:async()=>finish({done:true}),releaseLock(){}})}};
    };
    const a=makePort(), b=makePort();
    const errors=[];
    const make = port => new SerialScanner({baudRate:9600,idleMs:0},
        {scan(){},error:e=>errors.push(e),connected(){},disconnected(){}},
        {addEventListener(){},removeEventListener(){},requestPort:async()=>port});
    const first=make(a), second=make(a), other=make(b);
    try {
        assert.equal(await first.connect(),true);
        assert.equal(await second.connect(),false);
        assert.match(errors.at(-1),/reserved/);
        assert.equal(a.opens,1);
        assert.equal(await other.connect(),true);
        await first.disconnect();
        a.fail=true;
        assert.equal(await second.connect(),false);
        a.fail=false;
        assert.equal(await second.connect(),true);
        assert.equal(a.opens,3);
    } finally { await first.dispose(); await second.dispose(); await other.dispose(); }
});
