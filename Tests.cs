using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Globalization;

using System.Collections.Generic;

namespace Razmer {
static class Tests {
    static readonly List<string> report=new List<string>();
    static int fails;
    static void Check(bool value,string label) { report.Add((value?"PASS ":"FAIL ")+label); if(!value)fails++; }
    public static int Hold(string file,string ready,string release) {
        using (var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None)) {
            File.WriteAllText(ready,"ready");
            var watch=Stopwatch.StartNew();
            while(!File.Exists(release)&&watch.ElapsedMilliseconds<18000)Thread.Sleep(30);
        }
        return 0;
    }
    public static int Run(string result) {
        string root=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(result)),"fixture-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try {
            Check(SizeText.Format(0)=="0 Кб","0 Кб");
            Check(SizeText.Format(1)=="< 1 Кб","Отображение малого файла");
            Check(SizeText.Format(1024)=="1 Кб","1024 bytes to Кб");
            Check(SizeText.Format(1536)=="1,5 Кб","Fraction uses Russian comma");
            Check(SizeText.Format(1048576)=="1 Мб","1 Мб");
            Check(SizeText.Format(1073741824)=="1 Гб","1 Гб");
            Check(SizeText.Format(1099511627776)=="1 Тб","1 Тб");
            Check(SizeText.Format(1073741823)=="1 Гб","Rounding does not show 1024 Мб");
            string a=Path.Combine(root,"Альфа"); string b=Path.Combine(a,"Вложенная");
            Directory.CreateDirectory(b);
            string locked=Path.Combine(root,"занят.tmp");
            File.WriteAllBytes(Path.Combine(a,"one.txt"),new byte[1200]);
            File.WriteAllBytes(Path.Combine(b,"two.bin"),new byte[3000]);
            File.WriteAllText(locked,"fixture");
            Check(Fs.Normalize(root)==root,"Normalize absolute path");
            Check(Fs.Entries(root,CancellationToken.None).Rows.Count==2,"Enumeration shows file and directory");
            var bytes=Fs.DirectorySize(a,CancellationToken.None);
            Check(bytes.Bytes==4200 && !bytes.Partial,"Nested size 4200 bytes");
            Check(Fs.DirectorySize(Path.Combine(root,"несуществующая"),CancellationToken.None).Partial,"Missing directory marked incomplete");
            using(var cancel=new CancellationTokenSource()) {
                cancel.Cancel();
                bool cancelled=false;
                try { Fs.DirectorySize(a,cancel.Token); } catch(OperationCanceledException) { cancelled=true; }
                Check(cancelled,"Cancellation stops scanning");
            }
            Check(Usage.Inspect(locked).ReadStatus==ReadStatus.Readable,"Unlocked file readable");
            Check(Usage.Inspect(Path.Combine(root,"missing")).ReadStatus==ReadStatus.Missing,"Missing file is not locked");
            string ready=Path.Combine(root,"ready"),release=Path.Combine(root,"release");
            var info=new ProcessStartInfo(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName,"--hold "+Quote(locked)+" "+Quote(ready)+" "+Quote(release));
            info.UseShellExecute=false; info.CreateNoWindow=true;
            using(var p=Process.Start(info)) {
                try {
                    var clock=Stopwatch.StartNew();
                    while(!File.Exists(ready)&&!p.HasExited&&clock.ElapsedMilliseconds<4000)Thread.Sleep(30);
                    Check(File.Exists(ready),"Child acquired real exclusive Windows handle");
                    if(File.Exists(ready)) {
                        var state=Usage.Inspect(locked);
                        Check(state.ReadStatus==ReadStatus.SharingConflict,"Exclusive handle -> sharing conflict");
                        Check(state.Owners.Any(o=>o.Pid==p.Id),"Restart Manager identified helper PID");
                    }
                } finally { File.WriteAllText(release,"release"); p.WaitForExit(6000); }
            }
            Check(Usage.Inspect(locked).ReadStatus==ReadStatus.Readable,"Readable after helper releases");
            using(var h=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                Check(Usage.Inspect(locked).ReadStatus==ReadStatus.Readable,"Shared handle is not an exclusive lock");
            }
var scene=new Scene(root,Path.Combine(root,"favorites-test.txt"));var host=LensApp.Make(scene,true);host.Show();UiTest.Wait(()=>!scene.Scanning,5000);Check(scene.Files.Count>=2&&scene.HitCount>15,"WPF creates window and real file rows");scene.Open(a);UiTest.Wait(()=>!scene.Scanning,5000);scene.Back();UiTest.Wait(()=>!scene.Scanning,5000);Check(scene.Folder==root&&scene.Files.Any(e=>e.Name=="Альфа"),"WPF window navigates and returns to root");host.Close();
        } catch(Exception ex) { fails++; report.Add("FAIL "+ex); }
        report.Add("Failures: "+fails);
        File.WriteAllLines(result,report,Encoding.UTF8);
        return fails==0?0:1;
    }
    static string Quote(string s){return "\""+s+"\"";}
}
}
