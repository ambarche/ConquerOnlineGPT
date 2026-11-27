using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using ClassicEvolution.Authentication;
using ClassicEvolution.Handoff;
using ClassicEvolution.World;

if (args.Length > 0 && args[0] == "--native-world")
{
    await NativeWorldAcceptance.RunAsync(args);
    return;
}
string version = args.Length == 1 ? args[0] : "0000004";
if (args.Length > 1 || version.Length != 7 || !version.All(Uri.IsHexDigit))
    throw new ArgumentException("Expected seven-digit hexadecimal release version.");
string stale = version == "0000000" ? "0000001" : "0000000";
const string fixture = "synthetic-version-fixture";
const string notice = "Client update required. Restart the Launcher to update.";
var store = new FixtureStore();
var handoff = new HandoffTicketStore();
var auth = new AuthenticationService(store, new FixtureVerifier(), new FixtureAudit(), handoff, fixture);
var tcp = new TcpListener(IPAddress.Loopback, 0);
tcp.Start(); int port = ((IPEndPoint)tcp.LocalEndpoint).Port; tcp.Stop();
await using var host = await BrowserLoginHost.StartAsync(port, auth, handoff, requiredClientVersion: version);
using var http = new HttpClient(new HttpClientHandler { UseProxy=false }) { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout=TimeSpan.FromSeconds(10) };
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
void Require(bool ok, string label) { if (!ok) throw new InvalidOperationException(label); Console.WriteLine(label+" PASS"); }
async Task<HttpResponseMessage> Login(string? v) => await http.PostAsJsonAsync("/api/login",new {login=fixture,password=fixture,clientVersion=v},timeout.Token);
Require((await http.GetStringAsync("/login",timeout.Token)).Contains("const clientVersion = '"+version+"';"),"BROWSER_RELEASE_EMBEDDED");
using(var missing = await Login(null)) Require((int)missing.StatusCode==426,"MISSING_VERSION_LOGIN_DENIED");
using(var old = await Login(stale)) {
    Require((int)old.StatusCode==426 && (await old.Content.ReadAsStringAsync(timeout.Token)).Contains(notice),"OLD_VERSION_LOGIN_DENIED");
}
Require(store.Calls==0&&handoff.OutstandingCount==0,"STALE_DENIED_BEFORE_AUTH");
async Task<string> NewTicket(){
    using var ok=await Login(version);
    Require(ok.StatusCode==HttpStatusCode.OK,"CURRENT_VERSION_AUTH");
    using var json=JsonDocument.Parse(await ok.Content.ReadAsStringAsync(timeout.Token));
    return json.RootElement.GetProperty("handoffToken").GetString()!;
}
async Task<ClientWebSocket> Socket(){
    var ws=new ClientWebSocket();ws.Options.Proxy=null;ws.Options.SetRequestHeader("Origin",$"http://127.0.0.1:{port}");
    await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/session"),timeout.Token);return ws;
}
async Task Send(ClientWebSocket socket,string ticket,string? v){
    byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(new {handoffToken=ticket,clientVersion=v});
    await socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,timeout.Token);
}
async Task Denied(string ticket,string? v,string label){
    using var socket=await Socket();await Send(socket,ticket,v);
    var response=await socket.ReceiveAsync(new ArraySegment<byte>(new byte[1024]),timeout.Token);
    Require(response.MessageType==WebSocketMessageType.Close&&response.CloseStatus==WebSocketCloseStatus.PolicyViolation&&response.CloseStatusDescription==notice,label);
    if(socket.State==WebSocketState.CloseReceived)await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"Test complete",timeout.Token);
}
async Task Connected(string ticket,string label){
    using var socket=await Socket();await Send(socket,ticket,version);
    byte[] bytes=new byte[1024];var result=await socket.ReceiveAsync(new ArraySegment<byte>(bytes),timeout.Token);
    Require(result.MessageType==WebSocketMessageType.Text&&result.EndOfMessage,label+"_FRAME");
    using var json=JsonDocument.Parse(Encoding.UTF8.GetString(bytes,0,result.Count));
    Require(json.RootElement.GetProperty("status").GetString()=="Connected",label);
    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure,"Test complete",timeout.Token);
}
string ticket=await NewTicket();
await Denied(ticket,stale,"STALE_HANDOFF_DENIED");
await Denied(ticket,null,"MISSING_HANDOFF_VERSION_DENIED");
Require(handoff.OutstandingCount==1,"DENIED_HANDOFF_NOT_CONSUMED");
await Connected(ticket,"CURRENT_HANDOFF_ACCEPTED");
Require(handoff.OutstandingCount==0,"ONE_USE_TICKET_CONSUMED");
using(var old=await Login(stale)) Require((int)old.StatusCode==426,"OLD_RECONNECT_DENIED");
await Connected(await NewTicket(),"CURRENT_RECONNECT_ACCEPTED");
Console.WriteLine("VERSION_GATE_ACCEPTANCE PASS");

sealed class FixtureStore : IAccountCredentialStore {
    public int Calls {get;private set;}
    public ValueTask<AccountCredential?> FindByLoginAsync(string login,CancellationToken cancellationToken){
        Calls++;return ValueTask.FromResult<AccountCredential?>(login=="synthetic-version-fixture"?new AccountCredential("fixture-account","synthetic-version-fixture"):null);
    }
}
sealed class FixtureVerifier : IPasswordVerifier {
    public bool Verify(string suppliedPassword,string encodedPasswordHash)=>suppliedPassword==encodedPasswordHash;
}
sealed class FixtureAudit : IAuthenticationAuditSink {
    public ValueTask WriteAsync(AuthenticationAuditEvent auditEvent,CancellationToken cancellationToken)=>ValueTask.CompletedTask;
}
