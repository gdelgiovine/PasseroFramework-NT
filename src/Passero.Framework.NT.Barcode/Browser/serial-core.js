/* PasseroFramework-NT, MIT. Transport only; GS1 interpretation stays in C#. */
(function (root) {
    "use strict";
    const maxFrame = 8192;
    // Wisej embeds this script once per control. Share only object-identity leases
    // within the same JS realm; browser permissions and native exclusivity remain authoritative.
    const leaseKey = Symbol.for("Passero.Serial.PortLeases");
    const leases = root[leaseKey] ??= new WeakMap();
    class SerialFramer {
        constructor(emit, fail, idleMs = 300) {
            if (!Number.isInteger(idleMs) || idleMs < 0 || idleMs > 5000) throw new RangeError("idleMs");
            this.emit = emit; this.fail = fail; this.idleMs = idleMs;
            this.bytes = []; this.discard = false; this.timer = null;
        }
        push(bytes) {
            for (const byte of bytes) {
                if (byte === 13 || byte === 10) { this.flush(); continue; }
                if (this.discard) continue;
                if (this.bytes.length === maxFrame) {
                    this.bytes = []; this.discard = true; this.fail("Barcode frame exceeds limit.");
                } else this.bytes.push(byte);
            }
            clearTimeout(this.timer);
            if (this.idleMs && (this.bytes.length || this.discard))
                this.timer = setTimeout(() => this.flush(), this.idleMs);
        }
        flush() {
            clearTimeout(this.timer); this.timer = null;
            const bytes = this.bytes; const discard = this.discard;
            this.bytes = []; this.discard = false;
            if (!discard && bytes.length) this.emit(btoa(String.fromCharCode(...bytes)));
        }
        reset() { clearTimeout(this.timer); this.timer = null; this.bytes = []; this.discard = false; }
    }

    class SerialScanner {
        constructor(options, callbacks, serial = root.navigator?.serial) {
            this.serial = serial;
            this.options = options;
            this.callbacks = callbacks;
            this.port = null; this.reader = null; this.opening = false;
            this.closing = false; this.disposed = false; this.loop = null;
            this.lastPort = null;
            this.framer = new SerialFramer(x => this.callbacks.scan(x), x => this.callbacks.error(x), options.idleMs);
            this.onDisconnect = e => {
                if (e.target === this.port || e.port === this.port) void this.disconnect();
            };
            this.serial?.addEventListener("disconnect", this.onDisconnect);
        }
        async connect(reconnect = false) {
            if (this.disposed || this.opening || this.closing || this.port) return false;
            if (!this.serial || !root.isSecureContext && root.location) {
                this.callbacks.error("Web Serial unavailable in this context."); return false;
            }
            this.opening = true;
            let port = null;
            try {
                const filter = {};
                if (this.options.vendorId) filter.usbVendorId = this.options.vendorId;
                if (this.options.productId) filter.usbProductId = this.options.productId;
                if (filter.usbProductId && !filter.usbVendorId) throw new Error("USB product filter requires vendor.");
                // requestPort must be called directly from a user gesture, before any await.
                if (reconnect) {
                    const ports = await this.serial.getPorts();
                    port = ports.includes(this.lastPort) ? this.lastPort : null;
                    if (!port) throw new Error("No previously selected port; select again.");
                } else {
                    port = await this.serial.requestPort(Object.keys(filter).length ? {filters:[filter]} : {});
                }
                if (this.disposed || this.closing) return false;
                if (leases.has(port)) throw new Error("Serial port already reserved.");
                leases.set(port, this);
                await port.open({baudRate:this.options.baudRate, dataBits:this.options.dataBits ?? 8,
                    stopBits:this.options.stopBits ?? 1, parity:this.options.parity ?? "none",
                    flowControl:this.options.flowControl ?? "none"});
                if (this.disposed || this.closing) { await port.close(); return false; }
                this.port = port; this.lastPort = port;
                this.loop = this.readLoop(port);
                this.callbacks.connected(JSON.stringify(port.getInfo()));
                return true;
            } catch (e) {
                if (this.port === port && this.port) await this.disconnect();
                if (!this.disposed) this.callbacks.error(String(e?.message || e));
                return false;
            } finally {
                if (port && this.port !== port && leases.get(port) === this) leases.delete(port);
                this.opening = false;
                if (!this.port) this.closing = false;
            }
        }
        async readLoop(port) {
            let reader;
            try {
                if (!port.readable) throw new Error("Serial stream unavailable.");
                reader = port.readable.getReader(); this.reader = reader;
                while (!this.closing && !this.disposed) {
                    const {value, done} = await reader.read();
                    if (done || this.closing || this.disposed) break;
                    if (value) this.framer.push(value);
                }
            } catch (e) {
                if (!this.closing && !this.disposed) this.callbacks.error(String(e?.message || e));
            } finally {
                this.framer.reset();
                if (reader) { try { reader.releaseLock(); } catch {} }
                this.reader = null;
                try { await port.close(); } catch (e) {
                    if (!this.disposed) this.callbacks.error(String(e?.message || e));
                }
                if (leases.get(port) === this) leases.delete(port);
                if (this.port === port) this.port = null;
                this.closing = false;
                if (!this.disposed) this.callbacks.disconnected();
            }
        }
        async disconnect() {
            this.closing = true;
            this.framer.reset();
            if (this.reader) { try { await this.reader.cancel(); } catch {} }
            if (this.loop) await this.loop;
            if (!this.opening) this.closing = false;
        }
        async dispose() {
            if (this.disposed) return;
            this.disposed = true;
            this.serial?.removeEventListener("disconnect", this.onDisconnect);
            await this.disconnect();
            this.lastPort = null;
        }
    }
    const api = {SerialScanner, SerialFramer};
    if (typeof module !== "undefined" && module.exports) module.exports = api;
    else root.PasseroSerial = api;
})(globalThis);
