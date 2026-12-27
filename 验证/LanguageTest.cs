using System.IO.Compression;
using System.Net;
using System.Text.Json;

// Run the real loopback server in a temporary folder without discovering or launching a game.
internal static class LanguageTest
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new InvalidDataException("Language test failed: "+message);
    }

    static async Task Serve(Library panel,Func<HttpClient,Task> test)
    {
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var address=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server=PanelHost.Run(panel,launch:false,ready:address.SetResult,shutdown:stop.Token);
        try
        {
            var url=new Uri(await address.Task.WaitAsync(stop.Token));
            using var client=new HttpClient(new HttpClientHandler{UseProxy=false}) {
                BaseAddress=url, Timeout=TimeSpan.FromSeconds(5)
            };
            client.DefaultRequestHeaders.Add("Origin",url.GetLeftPart(UriPartial.Authority));
            client.DefaultRequestHeaders.Add("X-Guns-Panel","language-test");
            await test(client);
        }
        finally
        {
            stop.Cancel();
            await server;
        }
    }

    static async Task<JsonElement> Request(HttpClient client,string path,string? language=null,
        bool english=false,HttpStatusCode expected=HttpStatusCode.OK)
    {
        using var request=new HttpRequestMessage(language==null?HttpMethod.Get:HttpMethod.Post,path);
        if(language!=null) request.Content=JsonContent.Create(new {language});
        if(english) request.Headers.Add("X-Guns-Language","en");
        using var response=await client.SendAsync(request);
        Check(response.StatusCode==expected,$"{request.Method} {path} returned {response.StatusCode}");
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    static void CheckText(JsonElement response,string key,bool english)
    {
        // A filename may still contain Chinese characters in English messages.
        var message=response.GetProperty(key).GetString()?.Replace("枪械配置.json","")??"";
        bool hasChinese=message.Any(c=>c is >= '\u4e00' and <= '\u9fff');
        Check(english ? !hasChinese && message.Any(char.IsAsciiLetter) : hasChinese,key+" translation");
    }

    public static async Task Run(string home)
    {
        var managed=GameFinder.ManagedDir(Path.Combine(home,"game"));
        Directory.CreateDirectory(managed);
        Library Panel()=>new(home,managed,true,()=>false);
        string preference=Panel().LanguageFile;
        // A missing assembly and a bad value produce a game warning and a configuration issue.
        var config=Path.Combine(home,"枪械配置.json");
        var preset=Config.Default();
        var invalid=JsonSerializer.Serialize(preset with {Common=preset.Common with {Speed=2}},Text.Json);
        File.WriteAllText(config,invalid);
        await Serve(Panel(),async client=>{
            var initial=await Request(client,"language");
            Check(initial.GetProperty("language").GetString()==null && !File.Exists(preference),"first-run browser fallback");
            var saved=await Request(client,"language","en");
            Check(saved.GetProperty("language").GetString()=="en","select English");
            foreach(var english in new[]{true,false})
            {
                var state=await Request(client,"state",english:english);
                CheckText(state,"warning",english);
                CheckText(state,"configIssue",english);
                var rejected=await Request(client,"language","fr",english,HttpStatusCode.BadRequest);
                CheckText(rejected,"error",english);
            }
        });
        var reopened=Panel();
        await Serve(reopened,async client=>{
            var saved=await Request(client,"language");
            Check(saved.GetProperty("language").GetString()=="en","retained selection after rejection and restart");
            var changed=await Request(client,"language","zh-CN",english:true);
            Check(changed.GetProperty("language").GetString()=="zh-CN","switch back to Chinese");
        });
        Check(File.ReadAllText(preference).Trim()=="zh-CN","saved Chinese selection");
        Check(File.ReadAllText(config)==invalid,"preset unchanged");
        Check(!Directory.EnumerateFiles(Path.Combine(home,"game"),"*",SearchOption.AllDirectories).Any(),"no game writes");
        using(var zip=ZipFile.OpenRead(reopened.Export(Environment.ProcessPath!,Path.Combine(home,"export.zip"))))
            Check(!zip.Entries.Any(e=>e.Name==Path.GetFileName(preference)),"language remains local on export");
        File.WriteAllText(preference,"unsupported");
        await Serve(Panel(),async client=>{
            var fallback=await Request(client,"language");
            Check(fallback.GetProperty("language").GetString()==null,"invalid preference falls back to browser");
        });
        Console.WriteLine("PASS: language selection, persistence, validation, messages and isolation");
    }
}
