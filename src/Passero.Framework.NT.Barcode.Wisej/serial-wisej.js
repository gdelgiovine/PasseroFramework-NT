(function (ctl) {
    "use strict";
    const send = (method, arg) => {
        if (typeof ctl[method] === "function" && !(ctl.isDisposed && ctl.isDisposed()))
            try { ctl[method](arg, function () {}); } catch { /* owner may be closing */ }
    };
    let scanner = null;
    const getScanner = () => scanner ??= new globalThis.PasseroSerial.SerialScanner(__PASSERO_OPTIONS__, {
        connected: value => send("WebScannerLoaded",value),
        disconnected: () => send("WebScannerUnloaded",""),
        scan: value => send("BarcodeReadBase64",value),
        error: value => send("WebScannerError",value)
    });
    ctl.Connect = () => getScanner().connect(false);
    ctl.Reconnect = () => getScanner().connect(true);
    ctl.Disconnect = () => scanner?.disconnect();
    ctl.DisposeScanner = () => {
        const old = scanner; scanner = null;
        if (old) { send("WebScannerUnloaded",""); void old.dispose(); }
    };
    // Direct browser gesture; no server roundtrip before requestPort.
    ctl.addListener("click", () => {
        if (scanner && (scanner.port || scanner.opening)) void scanner.disconnect();
        else void ctl.Connect();
    });
    // Hidden/removed controls release their device; a subsequent click creates a new instance.
    ctl.addListener("disappear", ctl.DisposeScanner);
})(this);
