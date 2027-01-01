using Passero.Framework.NT.Barcode;
using Reader = Passero.Framework.NT.Barcode.WinFormsNT.BarcodeReader;
using Passero.Framework.NT.Barcode.WinFormsNT;
using ZXing;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

const string gtin = "09506000134352";
var raw = "]C101" + gtin + "1727010110LOT123\u001d21SERIAL";
var scan = BarcodeInterpreter.Decode(raw);
Check(scan.RawValue == raw && scan.AimPrefix == "]C1" && scan.Gs1Error is null,"AIM / GS1");
Check(scan.GetAiValue("01") == gtin && scan.GetAiValue("17") == "270101" &&
      scan.GetAiValue("10") == "LOT123" && scan.GetAiValue("21") == "SERIAL","AI extraction");
Check(BarcodeInterpreter.Decode("(01)" + gtin + "(10)LOT(21)SN").GetAiValue("21")=="SN","HRI");
Check(BarcodeInterpreter.Decode("https://example.test/01/"+gtin+"/10/A%2FB?17=270101").GetAiValue("10")=="A/B","Digital Link");
Check(BarcodeInterpreter.Decode("https://example.test/products/123").ApplicationIdentifiers.Count==0,"ordinary URL");
Check(BarcodeInterpreter.Decode("café").Value=="café","ordinary Unicode");
Check(BarcodeInterpreter.Decode("]C101"+gtin+"10Aé21B",legacySeparators:true).GetAiValue("21")=="B","legacy separator");
Check(BarcodeInterpreter.Decode("]C101123").Gs1Error is not null,"truncated");
Check(BarcodeInterpreter.Decode("(01)09506000134351").Gs1Error is not null,"check digit");
Check(BarcodeInterpreter.Decode("(10)A(10)B").Gs1Error is not null,"duplicate");
Check(BarcodeInterpreter.Decode("(99)A").Gs1Error is not null,"unknown AI");
Check(BarcodeInterpreter.Decode("(3103)000125").GetAiValue("3103")=="000125","decimal AI");
Check(BarcodeInterpreter.Decode("]C110A\u001d").Gs1Error is not null,"trailing separator");
Check(BarcodeInterpreter.Decode("]C110A21B").GetAiValue("10")=="A21B","never guess missing separators");

using var reader = new Reader();
int events = 0;
reader.ScanSuccess += (_, _) => events++;
foreach (var (format, value) in new[] {(BarcodeFormat.QR_CODE,"Passero QR"),
    (BarcodeFormat.CODE_128,"PRODUCT-123"),(BarcodeFormat.DATA_MATRIX,"Passero DM")})
{
    var matrix = new MultiFormatWriter().encode(value,format,320,160);
    var pixels = new byte[matrix.Width*matrix.Height];
    for (int y=0;y<matrix.Height;y++)
        for(int x=0;x<matrix.Width;x++)
            pixels[y*matrix.Width+x]=matrix[x,y] ? (byte)0 : (byte)255;
    var result = reader.ScanFrame(new(matrix.Width,matrix.Height,pixels));
    Check(result?.Value==value && result.Symbology==format.ToString(),$"decode {format}");
}
Check(events==3,"three events");
Check(reader.ScanFrame(new(32,32,Enumerable.Repeat((byte)255,1024).ToArray())) is null,"blank");
Check(events==3,"blank publishes no success");
try { reader.ScanFrame(new(10,10,new byte[99])); throw new Exception("Accepted invalid buffer"); }
catch (ArgumentException) { }
try { reader.ScanFrame(new(int.MaxValue,2,[])); throw new Exception("Accepted oversized frame"); }
catch (ArgumentException) { }
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
try { await reader.CaptureAsync(new EmptySource(),cancellation.Token); throw new Exception("Cancellation ignored"); }
catch (OperationCanceledException) { }
Check(await reader.CaptureAsync(new EmptySource()) is null,"no frame");
Check(reader.SubmitText("ABC").Value=="ABC" && events==4,"keyboard/serial text");
reader.Dispose();
try { reader.SubmitText("ABC"); throw new Exception("Accepted after dispose"); }
catch (ObjectDisposedException) { }
Console.WriteLine("PASS F21.4.8.1 barcode reader / GS1");

sealed class EmptySource : IBarcodeFrameSource
{
    public ValueTask<BarcodeFrame?> CaptureAsync(CancellationToken cancellationToken) => ValueTask.FromResult<BarcodeFrame?>(null);
}
