import "./serial-core.js";
const sessions = new Map();
let next = 1;
export function create(baudRate, idleMs, vendorId, productId) {
    const id = next++;
    const queue = [];
    let scanner;
    const emit = (kind, data = "") => {
        if (queue.length >= 64) {
            queue.length = 0;
            queue.push("error:Serial scan queue overflow.");
            void scanner.disconnect();
        } else queue.push(kind + ":" + data);
    };
    scanner = new globalThis.PasseroSerial.SerialScanner({baudRate,idleMs,vendorId,productId}, {
        connected: v => emit("connected",v), disconnected: () => emit("disconnected"),
        scan: v => emit("scan",v), error: v => emit("error",v)
    });
    sessions.set(id,{scanner,queue});
    return id;
}
export function connect(id) { return sessions.get(id).scanner.connect(false); }
export function reconnect(id) { return sessions.get(id).scanner.connect(true); }
export function poll(id) { return sessions.get(id)?.queue.shift() ?? ""; }
export async function close(id) {
    const session = sessions.get(id);
    sessions.delete(id);
    if (session) await session.scanner.dispose();
}
