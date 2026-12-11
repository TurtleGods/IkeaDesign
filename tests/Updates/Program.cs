using Homeform;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Homeform updater tests 中文 " + Guid.NewGuid().ToString("N")));
Directory.CreateDirectory(root);
try
{
    void Assert(bool condition, string reason) { if (!condition) throw new Exception(reason); }
    async Task Reject(Func<Task> action)
    {
        try { await action(); } catch (Exception e) when (e is InvalidDataException or HttpRequestException or OperationCanceledException) { return; }
        throw new Exception("Unsafe input accepted");
    }
    string url = "https://github.com/TurtleGods/IkeaDesign/releases/download/v1.0.0/Homeform-Windows.zip";
    var bytes = Encoding.UTF8.GetBytes("test verified payload");
    string hash = Convert.ToHexString(SHA256.HashData(bytes));
    ReleaseAsset Asset(string name) => new(name, url.Replace("Homeform-Windows.zip", name), bytes.Length, "sha256:" + hash);
    GithubRelease Release(string tag, string name = "Homeform-Windows.zip", bool prerelease = false, bool draft = false)
        => new(tag, tag, "Notes", draft, prerelease, new[] { Asset(name) });
    var releases = new[] { Release("v1.9.0"), Release("v1.10.0"), Release("v99.0.0", prerelease:true),
        Release("v88.0.0", draft:true), Release("models-lounge-v1.9.0", "Lounge.zip"),
        Release("models-lounge-v1.10.0", "Lounge.zip"), Release("materials-starter-v1.1.0", "Materials.zip"),
        Release("v77.0.0", "Homeform-macOS.zip"), Release("random-tag") };
    var installed = new Dictionary<string,string> { ["models:homeform-lounge"] = "1.9.0", ["materials:homeform-surfaces"] = "1.0.0" };
    var selected = ReleaseUpdates.Select(releases, "Windows", installed, "1.8.0");
    Assert(selected.Count == 3 && selected[0].Version == "1.10.0" && selected.Single(u=>u.Kind=="models").Version == "1.10.0", "Release filtering or numeric ordering failed");
    Assert(ReleaseUpdates.Select(releases, "Windows", new Dictionary<string,string> { ["models:homeform-lounge"]="2.0.0", ["materials:homeform-surfaces"]="2.0.0" }, "2.0.0").Count == 0, "Downgrade offered");
    Assert(ReleaseUpdates.Select(new[]{Release("models-air-conditioning-v1.0.0", "AC.zip")}, "Windows", new Dictionary<string,string>(), "1.0.0").Single().Id == "homeform-air-conditioning", "New pack discovery failed");
    var unsafeRelease = Release("v5.0.0") with { Assets = new[]{ Asset("Homeform-Windows.zip") with { Digest=null } } };
    Assert(ReleaseUpdates.Select(new[]{unsafeRelease}, "Windows", installed, "1.0.0").Count == 0, "Unchecked release offered");

    var handler = new FakeHttp(request => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
    using (var client = new ReleaseUpdates(new HttpClient(handler)))
    {
        var update = selected[0];
        var downloaded = await client.DownloadAsync(update, root, null);
        Assert(File.ReadAllBytes(downloaded).SequenceEqual(bytes), "Verified download changed");
        await Reject(() => client.DownloadAsync(update with { Asset = update.Asset with { Digest="sha256:" + new string('0',64) } }, root,null));
        await Reject(() => client.DownloadAsync(update with { Asset = update.Asset with { Url="https://example.com/evil.zip" } },root,null));
        await Reject(() => client.DownloadAsync(update with { Asset = update.Asset with { Size=bytes.Length+1 } },root,null));
        using var canceled = new CancellationTokenSource(); canceled.Cancel();
        await Reject(() => client.DownloadAsync(update,root,null,canceled.Token));
        Assert(Directory.GetFiles(root,"*.zip").Length == 1,"Failed download left partial ZIP");
    }
    using (var client = new ReleaseUpdates(new HttpClient(new FakeHttp(request => new(HttpStatusCode.OK) {
        Content = request.RequestUri!.AbsolutePath.EndsWith(".sha256") ? new StringContent(hash + "  Homeform-Windows.zip\n") : new ByteArrayContent(bytes) }))))
    {
        var update = selected[0] with { Asset = selected[0].Asset with { Digest = null }, Checksum = new("Homeform-Windows.zip.sha256",url+".sha256",100) };
        await client.DownloadAsync(update,root,null);
    }
    int page = 0;
    using (var client = new ReleaseUpdates(new HttpClient(new FakeHttp(request => {
        page++; return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(page == 1
            ? Enumerable.Repeat(Release("v0.0.1"),100).ToArray() : new[]{Release("v1.10.0")})) };
    }))))
        Assert((await client.CheckAsync("Windows",installed,"1.0.0")).Single().Version=="1.10.0" && page==2,"Pagination failed");
    using (var client = new ReleaseUpdates(new HttpClient(new FakeHttp(_ => new(HttpStatusCode.Forbidden)))))
    {
        try { await client.CheckAsync("Windows",installed,"1.0.0"); throw new Exception("Rate limit ignored"); }
        catch (IOException) { }
    }
    Console.WriteLine("PASS: release discovery, pagination, platforms, versions, checksums, cancellation, rate limits");

    string install = Path.Combine(root,"install"); Directory.CreateDirectory(install);
    string executable = Path.Combine(install,"Homeform-Windows.exe");
    string Zip(string name, params string[] paths)
    {
        string file = Path.Combine(root,name+".zip");
        using var archive = ZipFile.Open(file,ZipArchiveMode.Create);
        foreach (var path in paths) { using var writer = new StreamWriter(archive.CreateEntry(path).Open()); writer.Write("payload"); }
        return file;
    }
    string[] valid = { "Homeform-Windows.exe", "Homeform-Windows.pck", "data_Homeform_windows_x86_64/Homeform.dll" };
    var staged = ApplicationUpdater.Stage(Zip("valid",valid),executable,false);
    Assert(File.Exists(Path.Combine(staged.Stage,valid[0])),"Staging missing executable");
    await Reject(() => { ApplicationUpdater.Stage(Zip("traversal",valid.Concat(new[]{"data_Homeform_windows_x86_64/../../escape"}).ToArray()),executable,false); return Task.CompletedTask; });
    await Reject(() => { ApplicationUpdater.Stage(Zip("missing",valid[..2]),executable,false); return Task.CompletedTask; });
    await Reject(() => { ApplicationUpdater.Stage(Zip("extra",valid.Concat(new[]{"project.homeform.json"}).ToArray()),executable,false); return Task.CompletedTask; });
    await Reject(() => { ApplicationUpdater.Stage(Zip("case",valid.Concat(new[]{"HOMEFORM-WINDOWS.EXE"}).ToArray()),executable,false); return Task.CompletedTask; });
    var symlink = Zip("symlink", valid);
    using (var archive = ZipFile.Open(symlink,ZipArchiveMode.Update)) archive.GetEntry(valid[0])!.ExternalAttributes = unchecked((int)0xA1FF0000);
    await Reject(() => { ApplicationUpdater.Stage(symlink,executable,false); return Task.CompletedTask; });
    string mac = Path.Combine(root,"Homeform.app","Contents","MacOS","Homeform"); Directory.CreateDirectory(Path.GetDirectoryName(mac)!);
    var macStage=ApplicationUpdater.Stage(Zip("mac", "Homeform.app/Contents/Info.plist", "Homeform.app/Contents/MacOS/Homeform"),mac,true);
    Assert(macStage.Target.EndsWith("Homeform.app") && File.Exists(Path.Combine(macStage.Stage,"Contents","Info.plist")),"Mac staging failed");
    Console.WriteLine("PASS: Windows/macOS staging, complete payload, traversal, extra files, duplicate paths, symlinks");

    if (OperatingSystem.IsWindows())
    {
        // Exercise the real detached PowerShell updater with a tiny native .NET Framework fixture.
        string csc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Microsoft.NET","Framework64","v4.0.30319","csc.exe");
        async Task<string> Compile(string name,bool ready)
        {
            string source=Path.Combine(root,name+".cs"), binary=Path.Combine(root,name+".exe");
            File.WriteAllText(source, "using System; using System.IO; class App { static void Main(string[] a) { " + (ready
                ? "for(int i=0;i<a.Length-1;i++) if(a[i]==\"--homeform-update-ready\") File.WriteAllText(a[i+1],\"ready\"); System.Threading.Thread.Sleep(1500);"
                : "Environment.Exit(42);") + " } }");
            var info=new ProcessStartInfo(csc) { UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true };
            foreach(var arg in new[]{"/nologo","/target:winexe","/out:"+binary,source}) info.ArgumentList.Add(arg);
            using var process=Process.Start(info)!; await process.WaitForExitAsync(); Assert(process.ExitCode==0,"Fixture compilation failed"); return binary;
        }
        string good=await Compile("good",true), bad=await Compile("bad",false);
        async Task Exercise(bool failure)
        {
            string folder=Path.Combine(root,failure?"rollback 中文":"success 中文"); Directory.CreateDirectory(folder);
            string stage=Path.Combine(folder,"stage"), target=Path.Combine(folder,"target");
            Directory.CreateDirectory(stage); Directory.CreateDirectory(target);
            foreach (var name in ApplicationUpdater.WindowsEntries.Take(2))
            { File.WriteAllText(Path.Combine(target,name),"old"); File.WriteAllText(Path.Combine(stage,name),"new"); }
            Directory.CreateDirectory(Path.Combine(target,ApplicationUpdater.WindowsEntries[2]));
            Directory.CreateDirectory(Path.Combine(stage,ApplicationUpdater.WindowsEntries[2]));
            File.Copy(good,Path.Combine(target,ApplicationUpdater.WindowsEntries[0]),true);
            File.Copy(failure?bad:good,Path.Combine(stage,ApplicationUpdater.WindowsEntries[0]),true);
            File.WriteAllText(Path.Combine(target,"project.homeform.json"),"user project");
            string ready=Path.Combine(folder,"ready"), result=Path.Combine(folder,"result.txt");
            string script=Path.Combine(folder,"update.ps1"),plan=Path.Combine(folder,"plan.json");
            File.WriteAllText(script,ApplicationUpdater.WindowsScript,new UTF8Encoding(true));
            File.WriteAllText(plan,JsonSerializer.Serialize(new{ProcessId=int.MaxValue,Stage=stage,Target=target,
                Entries=ApplicationUpdater.WindowsEntries,Executable=Path.Combine(target,ApplicationUpdater.WindowsEntries[0]),
                Ready=ready,Started=Path.Combine(folder,"started"),Result=result,Project=Path.Combine(target,"project.homeform.json")}));
            var info=new ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var arg in new[]{"-NoProfile","-NonInteractive","-ExecutionPolicy","Bypass","-File",script,plan}) info.ArgumentList.Add(arg);
            using var process=Process.Start(info)!;
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
            try { await process.WaitForExitAsync(timeout.Token); } catch { process.Kill(true); throw; }
            Assert(process.ExitCode==(failure?1:0),"Updater helper failed: "+await process.StandardError.ReadToEndAsync());
            Assert(File.ReadAllText(Path.Combine(target,"Homeform-Windows.pck"))==(failure?"old":"new"),"Replacement/rollback failed");
            Assert(File.ReadAllText(Path.Combine(target,"project.homeform.json"))=="user project","User project changed");
            Assert(Directory.GetDirectories(target,".homeform-backup-*").Length==1 && File.Exists(result),"Backup/result missing");
            await Task.Delay(1800); // Let the acknowledged fixture exit before temp cleanup.
        }
        await Exercise(false); await Exercise(true);
        Console.WriteLine("PASS: actual Windows helper replaces payload, restarts app, verifies readiness, rolls back failed startup, preserves user files");
    }
    else if (OperatingSystem.IsMacOS())
    {
        async Task ExerciseMac(bool failure)
        {
            string folder = Path.Combine(root, failure ? "mac rollback 中文" : "mac success 中文");
            string target = Path.Combine(folder,"Homeform.app"), stage = Path.Combine(folder,"stage.app");
            string binary = Path.Combine(target,"Contents","MacOS","Homeform");
            foreach (string bundle in new[]{target,stage})
            {
                Directory.CreateDirectory(Path.Combine(bundle,"Contents","MacOS"));
                string executablePath = Path.Combine(bundle,"Contents","MacOS","Homeform");
                string source = failure && bundle == stage ? "#!/bin/sh\nexit 42\n" : "#!/bin/sh\nwhile [ $# -gt 1 ]; do if [ \"$1\" = --homeform-update-ready ]; then printf ready > \"$2\"; break; fi; shift; done\nsleep 1\n";
                File.WriteAllText(executablePath,source,new UTF8Encoding(false));
                File.SetUnixFileMode(executablePath,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
                File.WriteAllText(Path.Combine(bundle,"payload"),bundle==target?"old":"new");
            }
            string ready=Path.Combine(folder,"ready"),result=Path.Combine(folder,"result.txt"),script=Path.Combine(folder,"update.sh");
            File.WriteAllText(script,ApplicationUpdater.MacScript,new UTF8Encoding(false));
            var info=new ProcessStartInfo("/bin/sh"){UseShellExecute=false};
            foreach(string arg in new[]{script,int.MaxValue.ToString(),stage,target,ready,Path.Combine(folder,"started"),result,"",Path.Combine(folder,"log"),binary}) info.ArgumentList.Add(arg);
            using var process=Process.Start(info)!;
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
            try { await process.WaitForExitAsync(timeout.Token); } catch { process.Kill(true); throw; }
            Assert(process.ExitCode==(failure?1:0),"Mac helper failed: "+File.ReadAllText(Path.Combine(folder,"log")));
            Assert(File.ReadAllText(Path.Combine(target,"payload"))==(failure?"old":"new"),"Mac swap/rollback failed");
            Assert(Directory.GetDirectories(folder,"*.homeform-backup-*").Length==(failure?0:1) && File.Exists(result),"Mac result/backup missing");
            await Task.Delay(1500);
        }
        await ExerciseMac(false); await ExerciseMac(true);
        Console.WriteLine("PASS: actual macOS helper swaps bundle, restarts app, verifies readiness and restores failed startup");
    }
}
finally { Directory.Delete(root,true); }

sealed class FakeHttp(Func<HttpRequestMessage,HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
    { cancellationToken.ThrowIfCancellationRequested(); return Task.FromResult(respond(request)); }
}
