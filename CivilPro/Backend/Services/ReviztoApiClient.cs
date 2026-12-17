using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace CivilPro.Revizto
{
    public sealed class ReviztoApiClient : IDisposable
    {
        private readonly ReviztoConnectionSettings settings;
        private readonly HttpClient http;
        private readonly ReviztoOAuthSession auth;
        public ReviztoApiClient(ReviztoConnectionSettings settings)
        {
            settings.Validate();this.settings=settings;
            http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(60)};
            auth=new ReviztoOAuthSession(settings,http);
        }
        public Task SignInAsync(CancellationToken cancellation)=>auth.SignInAsync(cancellation);
        public async Task<List<ReviztoChoice>> AccountsAsync(CancellationToken cancellation)
        {
            var data=await DataAsync("v5/user/accounts",cancellation).ConfigureAwait(false);
            var result=ReviztoJson.Rows(data,"entities").Select(r=>Choice(r,"title")).ToList();
            if(result.Count!=ReviztoJson.Int(data,"count"))throw new FormatException("Revizto account list was incomplete.");return result;
        }
        public async Task<List<ReviztoChoice>> ProjectsAsync(string account,CancellationToken cancellation,IProgress<ReviztoProgress> progress=null)
        {
            var result=new List<ReviztoChoice>();int page=0,pages=1;var watch=Stopwatch.StartNew();
            while(page<pages)
            {
                var data=await DataAsync("v5/accounts/"+ClashMatchPolicy.GuidKey(account)+"/projects?type=default&limit=100&page="+page,cancellation).ConfigureAwait(false);
                pages=ReviztoJson.Int(data,"pages");if(pages>200)throw new InvalidOperationException("More than 20,000 projects; narrow the account scope.");
                result.AddRange(ReviztoJson.Rows(data,"data").Select(r=>Choice(r,"title")));page++;
                progress?.Report(new ReviztoProgress{Stage="Loading projects",Completed=page,Total=pages,Elapsed=watch.Elapsed});
            }
            if(result.Select(r=>r.Uuid).Distinct().Count()!=result.Count)throw new FormatException("Duplicate projects across pages; refresh before selecting a project.");return result;
        }
        public async Task<List<ReviztoChoice>> TestsAsync(string project,CancellationToken cancellation,IProgress<ReviztoProgress> progress=null)
        {
            var rows=await PagedAsync("v5/project/"+ClashMatchPolicy.GuidKey(project)+"/clash-test/export","",cancellation,progress,"Loading clash tests").ConfigureAwait(false);
            return rows.Select(r=>Choice(r,"testName")).ToList();
        }
        public async Task<List<ReviztoClash>> ClashesAsync(string project,string test,CancellationToken cancellation,IProgress<ReviztoProgress> progress=null)
        {
            test=ClashMatchPolicy.GuidKey(test);
            var rows=await PagedAsync("v5/project/"+ClashMatchPolicy.GuidKey(project)+"/clash-items/export","&testUuid="+test,cancellation,progress,"Loading clashes").ConfigureAwait(false);
            return rows.Select(r=>ReviztoJson.Clash(r,test)).ToList();
        }
        private static ReviztoChoice Choice(Dictionary<string,object> row,string caption) => new ReviztoChoice{Uuid=ClashMatchPolicy.GuidKey(ReviztoJson.Text(row,"uuid")),Title=ReviztoJson.Text(row,caption),Revision=ReviztoJson.Text(row,"revision")};
        private async Task<List<Dictionary<string,object>>> PagedAsync(string path,string filter,CancellationToken cancellation,IProgress<ReviztoProgress> progress,string stage)
        {
            var result=new List<Dictionary<string,object>>();int page=1,count=int.MaxValue;var watch=Stopwatch.StartNew();
            while(result.Count<count)
            {
                var data=await DataAsync(path+"?limit=2000&page="+page+filter,cancellation).ConfigureAwait(false);
                count=ReviztoJson.Int(data,"count");if(count<0||count>100000)throw new InvalidOperationException("Selected scope exceeds 100,000 records; choose a smaller clash set.");
                var rows=ReviztoJson.Rows(data,"entities").ToList();
                if(rows.Count==0 && result.Count<count)throw new FormatException("Revizto pagination stopped early; refresh rather than use an incomplete clash list.");
                result.AddRange(rows);if(result.Count>count)throw new FormatException("Clash results changed during paging. Refresh the selected set.");
                progress?.Report(new ReviztoProgress{Stage=stage,Completed=result.Count,Total=count,Elapsed=watch.Elapsed});page++;
            }
            return result;
        }
        private async Task<Dictionary<string,object>> DataAsync(string path,CancellationToken cancellation)
        {
            bool refreshNext=false;
            for(int attempt=0;attempt<4;attempt++)
            {
                using(var request=new HttpRequestMessage(HttpMethod.Get,new Uri(settings.Origin,path)))
                {
                    request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",await auth.TokenAsync(refreshNext,cancellation).ConfigureAwait(false));refreshNext=false;
                    using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancellation).ConfigureAwait(false))
                    {
                        if((int)response.StatusCode==429 && attempt<3)
                        {
                            double delay=response.Headers.RetryAfter?.Delta?.TotalSeconds??Math.Pow(2,attempt+1);
                            await Task.Delay(TimeSpan.FromSeconds(Math.Min(30,Math.Max(1,delay))),cancellation).ConfigureAwait(false);continue;
                        }
                        if(response.StatusCode==HttpStatusCode.Unauthorized && attempt==0){refreshNext=true;continue;}
                        if(!response.IsSuccessStatusCode)throw new IOException("Revizto read failed (HTTP "+(int)response.StatusCode+"). Check account API access, project rights, region and network.");
                        string json=await BoundedBody(response,cancellation).ConfigureAwait(false);
                        var envelope=ReviztoJson.Parse(json);int result=ReviztoJson.Int(envelope,"result");
                        if((result==-21||result==-22||result==-206)&&attempt==0){refreshNext=true;continue;}
                        if(result!=0)throw new InvalidOperationException("Revizto API returned "+result+". "+ErrorHelp(result));
                        return ReviztoJson.Object(ReviztoJson.Get(envelope,"data"));
                    }
                }
            }
            throw new IOException("Revizto rate limit or authorization could not be resolved. Wait and refresh, or sign in again.");
        }
        private static string ErrorHelp(int result)
        {
            switch(result){case -204:return "Ask the account owner/admin to enable API access for this account/app.";case -205:return "The token belongs to a different hosting region. Sign in to the correct region.";case -21:case -22:case -206:return "Sign in again; the token is invalid or expired.";case -20:return "Access denied. Check the active OAuth app and your account/project permissions.";default:return "Check the selected project/test, account permissions and current API availability.";}
        }
        private static async Task<string> BoundedBody(HttpResponseMessage response,CancellationToken cancellation)
        {
            const int max=32*1024*1024;
            using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using(var memory=new MemoryStream())
            {
                var buffer=new byte[8192];int read;
                while((read=await stream.ReadAsync(buffer,0,buffer.Length,cancellation).ConfigureAwait(false))>0)
                {if(memory.Length+read>max)throw new IOException("Revizto response exceeds 32 MB. Choose a smaller scope.");memory.Write(buffer,0,read);}
                return System.Text.Encoding.UTF8.GetString(memory.ToArray());
            }
        }
        public void Dispose(){auth.Dispose();http.Dispose();}
    }
}
