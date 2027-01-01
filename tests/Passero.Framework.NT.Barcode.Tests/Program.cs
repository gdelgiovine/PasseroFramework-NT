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
    var matrix = new MultiFormatWriter().encode(value,format,320,format == BarcodeFormat.DATA_MATRIX ? 320 : 160);
    const int quiet = 16;
    int width = matrix.Width + 2*quiet, height = matrix.Height + 2*quiet;
    var pixels = Enumerable.Repeat((byte)255,width*height).ToArray();
    for (int y=0;y<matrix.Height;y++)
        for(int x=0;x<matrix.Width;x++)
            pixels[(y+quiet)*width+x+quiet]=matrix[x,y] ? (byte)0 : (byte)255;
    var result = reader.ScanFrame(new(width,height,pixels));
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

var framer = new SerialFrameBuffer();
var frames = new List<byte[]>();
int overflows = 0;
framer.Append(new byte[] {65,29,66,13},frames.Add,()=>overflows++);
framer.Append(new byte[] {10,67,13,68},frames.Add,()=>overflows++);
framer.Flush(frames.Add);
Check(frames.Count == 3 && frames[0].SequenceEqual(new byte[] {65,29,66}) &&
    frames[1].SequenceEqual(new byte[] {67}) && frames[2].SequenceEqual(new byte[] {68}),"serial CRLF and GS");
framer.Append(new byte[SerialFrameDecoder.MaximumBytes+1],frames.Add,()=>overflows++);
framer.Append(new byte[] {13,69,10},frames.Add,()=>overflows++);
Check(overflows == 1 && frames.Count == 4 && frames[3].SequenceEqual(new byte[] {69}),"serial overflow recovery");
var base64 = Convert.ToBase64String(System.Text.Encoding.Latin1.GetBytes("]C110A\u001d21B"));
Check(SerialFrameDecoder.DecodeBase64(base64).GetAiValue("21")=="B","lossless GS transport");
Check(SerialFrameDecoder.DecodeBase64(Convert.ToBase64String(new byte[]{233})).Value=="é","Latin1 preserved");
Console.WriteLine("PASS F21.4.8.1 barcode reader / GS1 / serial framing");

await SerialRadTests.RunAsync().WaitAsync(TimeSpan.FromSeconds(30));
Console.WriteLine("PASS F21.4.8.8 serial component metadata / lifecycle / exclusive ports");

sealed class EmptySource : IBarcodeFrameSource
{
    public ValueTask<BarcodeFrame?> CaptureAsync(CancellationToken cancellationToken) => ValueTask.FromResult<BarcodeFrame?>(null);
}
