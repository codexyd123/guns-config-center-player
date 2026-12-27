using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Reflection;

internal static class PanelHost
{
    static T Parse<T>(byte[] body) where T: class =>
        JsonSerializer.Deserialize<T>(body,Text.Json) ?? throw new InvalidDataException("请检查配置内容。");
    public static async Task Run(Library library,bool launch=true,Func<string?,string?>? pick=null,
        Action<string>? ready=null,CancellationToken shutdown=default)
    {
        var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=[],ContentRootPath=AppContext.BaseDirectory});
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k=>{
            k.AddServerHeader=false;
            k.Limits.MaxRequestBodySize=8192;
            k.Listen(IPAddress.Loopback,0);
        });
        await using var app=builder.Build();
        var resources=new Dictionary<string,(byte[] data,string type)>();
        var assembly=Assembly.GetExecutingAssembly();
        foreach(var name in assembly.GetManifestResourceNames().Where(n=>n.StartsWith("UI.")))
        {
            using var stream=assembly.GetManifestResourceStream(name)!;
            using var bytes=new MemoryStream();
            stream.CopyTo(bytes);
            resources[name[3..]]=(bytes.ToArray(),Path.GetExtension(name) switch {
                ".html"=>"text/html; charset=utf-8", ".js"=>"text/javascript; charset=utf-8", ".css"=>"text/css; charset=utf-8",
                ".svg"=>"image/svg+xml", ".webp"=>"image/webp", _=>"application/octet-stream" });
        }
        string prefix="/"+Convert.ToHexString(RandomNumberGenerator.GetBytes(24))+"/";
        string origin="";
        long last=Environment.TickCount64;
        var clients=new System.Collections.Concurrent.ConcurrentDictionary<string,long>();
        long closeAfter=0;
        app.Run(async ctx=>{
            var request=ctx.Request;
            var response=ctx.Response;
            response.Headers.CacheControl="no-store";
            response.Headers.ContentSecurityPolicy="default-src 'none'; connect-src 'self'; img-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
            response.Headers.XContentTypeOptions="nosniff";
            response.Headers["Referrer-Policy"]="no-referrer";
            response.Headers["Cross-Origin-Resource-Policy"]="same-origin";
            var path=request.Path.Value??"";
            if ("http://"+request.Host!=origin || !path.StartsWith(prefix,StringComparison.Ordinal) ||
                (request.Headers.Origin.Count>0 && request.Headers.Origin.ToString()!=origin))
                {response.StatusCode=403;return;}
            var item=path[prefix.Length..];
            if (request.Method=="GET" && resources.TryGetValue(item==""?"index.html":item,out var asset))
            {
                response.ContentType=asset.type;
                await response.Body.WriteAsync(asset.data);
                return;
            }
            if (item=="leave" && request.Method=="POST" && request.Headers.Origin==origin)
            {
                clients.TryRemove(request.Query["client"].ToString(),out _);
                if(clients.IsEmpty) Interlocked.Exchange(ref closeAfter,Environment.TickCount64+18000);
                response.StatusCode=204;
                return;
            }
            var client=request.Headers["X-Guns-Panel"].ToString();
            if (client.Length<8 || client.Length>64 || (request.Method=="POST" && request.Headers.Origin!=origin))
                { response.StatusCode=403; return; }
            Interlocked.Exchange(ref last,Environment.TickCount64);
            Interlocked.Exchange(ref closeAfter,0);
            clients[client]=last;
            // Keep each tab's responses in its own language, even during simultaneous requests.
            bool english=request.Headers["X-Guns-Language"]=="en";
            Snapshot Localize(Snapshot state)=>english ? PanelLanguage.English(state) : state;
            try
            {
                if(request.Method=="GET" && item=="language")
                    await response.WriteAsJsonAsync(new {language=PanelLanguage.Read(library.LanguageFile)});
                else if(request.Method=="POST" && request.HasJsonContentType() && item=="language")
                {
                    var preference=await request.ReadFromJsonAsync<PanelLanguage>(Text.Json)
                        ?? throw new InvalidDataException(PanelLanguage.Invalid);
                    preference.Save(library.LanguageFile);
                    await response.WriteAsJsonAsync(preference);
                }
                else if(request.Method=="GET" && item=="state")
                    await response.WriteAsJsonAsync(Localize(library.State()));
                else if(request.Method=="POST" && item=="rescan")
                    await response.WriteAsJsonAsync(Localize(await Task.Run(library.Rescan)));
                else if(request.Method=="GET" && item=="ping")
                    response.StatusCode=204;
                else if(request.Method=="POST" && item=="locate")
                {
                    // The path comes from the Windows folder window, never from the request.
                    var folder=await Task.Run(()=>pick!=null ? pick(library.Game) : FolderDialog.Pick(library.Game,english));
                    if(folder!=null) library.UseGame(folder);
                    await response.WriteAsJsonAsync(new {changed=folder!=null,state=Localize(library.State())});
                }
                else if(request.Method=="POST" && item=="export")
                {
                    var file=await Task.Run(()=>library.Export(Environment.ProcessPath!));
                    if(launch) Process.Start("explorer.exe","/select,\""+file+"\"");
                    await response.WriteAsJsonAsync(new {file});
                }
                else if(request.Method=="POST" && request.HasJsonContentType() && item is "save" or "apply")
                {
                    using var body=new MemoryStream();
                    await request.Body.CopyToAsync(body);
                    var changed=true;
                    if(item=="save") library.Save(Parse<Config>(body.ToArray()));
                    else { var req=Parse<ApplyRequest>(body.ToArray()); changed=await Task.Run(()=>library.Apply(req)); }
                    await response.WriteAsJsonAsync(new {changed,state=Localize(library.State())});
                }
                else response.StatusCode=404;
            }
            catch(Exception ex) when (!response.HasStarted)
            {
                var message=ex switch
                {
                    JsonException or BadHttpRequestException when item=="language" => PanelLanguage.Invalid,
                    IOException or UnauthorizedAccessException when item=="language" => "无法保存语言偏好，请检查配置中心目录是否可写。",
                    InvalidDataException => ex.Message,
                    UnauthorizedAccessException => "当前目录不可写，请检查配置和游戏目录权限。",
                    IOException => string.IsNullOrEmpty(ex.Message)||!ex.Message.StartsWith("另一个窗口")?"无法读写文件，请退出游戏，并关闭正在使用切换记录的程序。":ex.Message,
                    JsonException or BadHttpRequestException => "配置数据不完整，请检查参数。",
                    _=>"处理配置时出错，请检查游戏文件是否完整。"
                };
                response.StatusCode=400;
                await response.WriteAsJsonAsync(new{error=english ? PanelLanguage.English(message) : message});
                if(!launch && ready==null) Console.Error.WriteLine(ex);
            }
        });
        await app.StartAsync();
        origin=app.Urls.Single();
        string address=origin+prefix;
        if(launch) Process.Start(new ProcessStartInfo(address){UseShellExecute=true});
        else if(ready!=null) ready(address);
        else Console.WriteLine("URL "+address);
        var lifetime=app.Lifetime;
        _=Task.Run(async ()=>{
            while(!lifetime.ApplicationStopping.IsCancellationRequested)
            {
                await Task.Delay(2500);
                var close=Interlocked.Read(ref closeAfter);
                if ((close>0 && Environment.TickCount64>close) || Environment.TickCount64-Interlocked.Read(ref last)>1800000)
                { lifetime.StopApplication(); return; }
            }
        });
        await app.WaitForShutdownAsync(shutdown);
    }
}
