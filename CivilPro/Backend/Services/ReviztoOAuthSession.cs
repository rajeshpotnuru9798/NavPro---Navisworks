using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace CivilPro.Revizto
{
    public sealed class ReviztoConnectionSettings
    {
        public static readonly string[] Regions={"sydney","canada","shanghai","ireland","tokyo","ksa","virginia","saopaulo","singapore","zurich","frankfurt","london"};
        public const string RegisteredRedirect="http://127.0.0.1/civilpro/revizto/callback";
        public string Region { get; set; }
        public string ClientId { get; set; }
        // Optional confidential-client credential. Never persisted or put in a URL.
        public string ClientSecret { get; set; }
        public Uri Origin
        {
            get { if(Array.IndexOf(Regions,Region)<0)throw new ArgumentException("Select the account's Revizto hosting region.");return new Uri("https://api."+Region+".revizto.com/"); }
        }
        public void Validate() { var origin=Origin;if(string.IsNullOrWhiteSpace(ClientId)||ClientId.Length>256)throw new ArgumentException("Enter the approved OAuth app's client ID."); }
    }
    public sealed class ReviztoOAuthSession : IDisposable
    {
        private readonly ReviztoConnectionSettings settings;
        private readonly HttpClient http;
        private readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        private Uri tokenEndpoint;
        private string accessToken,refreshToken;
        private DateTime expires;
        public ReviztoOAuthSession(ReviztoConnectionSettings settings,HttpClient http) { settings.Validate();this.settings=settings;this.http=http; }
        public static string Base64Url(byte[] bytes)=>Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
        public static string RandomValue() { var bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);return Base64Url(bytes); }
        public static string Challenge(string verifier) { using(var sha=SHA256.Create())return Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier))); }
        public static bool SameState(string expected,string actual)
        {
            if(expected==null||actual==null||expected.Length!=actual.Length)return false;int diff=0;for(int i=0;i<expected.Length;i++)diff|=expected[i]^actual[i];return diff==0;
        }
        public static Uri TrustedEndpoint(Uri origin,string text)
        {
            Uri uri;if(!Uri.TryCreate(text,UriKind.Absolute,out uri)||uri.Scheme!="https"||uri.Host!=origin.Host||!uri.IsDefaultPort||!string.IsNullOrEmpty(uri.UserInfo)||!string.IsNullOrEmpty(uri.Fragment))throw new InvalidOperationException("Revizto discovery returned an unexpected endpoint; connection stopped.");return uri;
        }
        public async Task SignInAsync(CancellationToken cancellation)
        {
            using(var response=await http.GetAsync(new Uri(settings.Origin,".well-known/oauth-authorization-server"),cancellation).ConfigureAwait(false))
            {
                if(!response.IsSuccessStatusCode)throw new IOException("Revizto OAuth discovery failed (HTTP "+(int)response.StatusCode+"). Check the region and network.");
                var metadata=ReviztoJson.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                var authorize=TrustedEndpoint(settings.Origin,ReviztoJson.Text(metadata,"authorization_endpoint"));
                tokenEndpoint=TrustedEndpoint(settings.Origin,ReviztoJson.Text(metadata,"token_endpoint"));
                string state=RandomValue(),verifier=RandomValue();
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                {
                    timeout.CancelAfter(TimeSpan.FromMinutes(5));
                    var listener=new TcpListener(IPAddress.Loopback,0);listener.Start(4);
                    try
                    {
                        int port=((IPEndPoint)listener.LocalEndpoint).Port;
                        string redirect="http://127.0.0.1:"+port+"/civilpro/revizto/callback";
                        string url=authorize.AbsoluteUri+"?response_type=code&client_id="+Uri.EscapeDataString(settings.ClientId)+"&redirect_uri="+Uri.EscapeDataString(redirect)+"&state="+Uri.EscapeDataString(state)+"&code_challenge="+Challenge(verifier)+"&code_challenge_method=S256";
                        Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
                        string code=await ReceiveCode(listener,port,state,timeout.Token).ConfigureAwait(false);
                        await ExchangeAsync(new Dictionary<string,string>{{"grant_type","authorization_code"},{"code",code},{"redirect_uri",redirect},{"code_verifier",verifier}},timeout.Token).ConfigureAwait(false);
                    }
                    finally { listener.Stop(); }
                }
            }
        }
        private static async Task<string> ReceiveCode(TcpListener listener,int port,string state,CancellationToken cancellation)
        {
            using(cancellation.Register(()=>listener.Stop()))
            {
                while(true)
                {
                    cancellation.ThrowIfCancellationRequested();TcpClient client;
                    try{client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);}catch(Exception)when(cancellation.IsCancellationRequested){throw new OperationCanceledException(cancellation);}
                    using(client)
                    using(cancellation.Register(()=>client.Close()))
                    using(var stream=client.GetStream())
                    {
                        var bytes=new byte[8192];int length=0;
                        while(length<bytes.Length)
                        {
                            int read=await stream.ReadAsync(bytes,length,bytes.Length-length,cancellation).ConfigureAwait(false);if(read==0)break;length+=read;
                            if(Encoding.ASCII.GetString(bytes,0,length).Contains("\r\n\r\n"))break;
                        }
                        string first=Encoding.ASCII.GetString(bytes,0,length).Split(new[]{"\r\n"},StringSplitOptions.None)[0];var parts=first.Split(' ');
                        Uri uri;bool valid=parts.Length==3&&parts[0]=="GET"&&Uri.TryCreate("http://127.0.0.1:"+port+parts[1],UriKind.Absolute,out uri);
                        uri=valid?new Uri("http://127.0.0.1:"+port+parts[1]):null;
                        valid=valid&&uri.Host=="127.0.0.1"&&uri.Port==port&&uri.AbsolutePath=="/civilpro/revizto/callback";
                        var query=valid?HttpUtility.ParseQueryString(uri.Query):null;
                        valid=valid&&SameState(state,query["state"]);
                        string body=valid?"Revizto authorization received. Return to CivilPro.":"Invalid authorization callback. Return to CivilPro and retry.";
                        byte[] payload=Encoding.UTF8.GetBytes(body);
                        var header=Encoding.ASCII.GetBytes("HTTP/1.1 "+(valid?"200 OK":"400 Bad Request")+"\r\nContent-Type: text/plain; charset=utf-8\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: "+payload.Length+"\r\n\r\n");
                        await stream.WriteAsync(header,0,header.Length,cancellation).ConfigureAwait(false);await stream.WriteAsync(payload,0,payload.Length,cancellation).ConfigureAwait(false);
                        if(!valid)continue;
                        if(!string.IsNullOrEmpty(query["error"]))throw new InvalidOperationException("Revizto sign-in was declined or could not be authorized. Check the active app, redirect and account permissions.");
                        if(string.IsNullOrEmpty(query["code"]))throw new InvalidOperationException("Revizto did not return an authorization code.");return query["code"];
                    }
                }
            }
        }
        private async Task ExchangeAsync(Dictionary<string,string> form,CancellationToken cancellation)
        {
            form["client_id"]=settings.ClientId;if(!string.IsNullOrEmpty(settings.ClientSecret))form["client_secret"]=settings.ClientSecret;
            using(var response=await http.PostAsync(tokenEndpoint,new FormUrlEncodedContent(form),cancellation).ConfigureAwait(false))
            {
                if(!response.IsSuccessStatusCode)throw new InvalidOperationException("Revizto token exchange failed (HTTP "+(int)response.StatusCode+"). Check app registration, client credentials and callback. No passwords are handled by CivilPro.");
                var token=ReviztoJson.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                string access=ReviztoJson.Text(token,"access_token"),refresh=ReviztoJson.Text(token,"refresh_token");
                int seconds=ReviztoJson.Int(token,"expires_in");if(string.IsNullOrEmpty(access)||string.IsNullOrEmpty(refresh)||seconds<=0||seconds>31536000)throw new FormatException("Revizto returned an incomplete token response.");
                accessToken=access;refreshToken=refresh;expires=DateTime.UtcNow.AddSeconds(seconds);
            }
        }
        public async Task<string> TokenAsync(bool forceRefresh,CancellationToken cancellation)
        {
            await gate.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                if(string.IsNullOrEmpty(accessToken))throw new InvalidOperationException("Sign in to Revizto first.");
                if(forceRefresh||DateTime.UtcNow>=expires.AddSeconds(-60))await ExchangeAsync(new Dictionary<string,string>{{"grant_type","refresh_token"},{"refresh_token",refreshToken}},cancellation).ConfigureAwait(false);
                return accessToken;
            }
            finally{gate.Release();}
        }
        public void Dispose(){accessToken=null;refreshToken=null;settings.ClientSecret=null;}
    }
}
