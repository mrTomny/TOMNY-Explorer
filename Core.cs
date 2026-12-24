using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Razmer {
static class SizeText {
    static readonly CultureInfo Ru=CultureInfo.GetCultureInfo("ru-RU");
    static readonly string[] Units={"Кб","Мб","Гб","Тб"};
    public static string Format(long bytes) {
        if(bytes==0)return "0 Кб";
        if(bytes>0&&bytes<1024)return "< 1 Кб";
        decimal q=(decimal)bytes/1024; int u=0;
        while(u<Units.Length-1 && Math.Round(q,2,MidpointRounding.AwayFromZero)>=1024){q/=1024;u++;}
        return q.ToString("0.##",Ru)+" "+Units[u];
    }
    public static string Exact(long bytes){return bytes.ToString("N0",Ru)+" байт";}
}
sealed class Entry {
    public string Name,Path;
    public bool Folder,Link,Unknown,Partial,ScanFailed;
    public DateTime Modified;
    public long? Bytes;
    public string UsageText="";public long? ChildFiles,ChildDirectories;public FileAttributes Attributes;
    public string Kind {
        get {
            if(Unknown)return "Недоступно";
            if(Link)return Folder?"Ссылка на папку":"Ссылка / облачный файл";
            if(Folder)return "Папка";
            string e=System.IO.Path.GetExtension(Name);
            return string.IsNullOrEmpty(e)?"Файл":e.TrimStart('.').ToUpperInvariant();
        }
    }
}
sealed class DirectoryListing {
    public readonly List<Entry> Rows=new List<Entry>();
    public string Error;
}
struct FolderSize {
    public long Bytes;public long Files,Directories;public bool RootError;
    public bool Partial;
}
static class Fs {
    public static string Normalize(string s){
        s=s.Trim().Trim('"');
        if(s.Length==0)throw new ArgumentException("Введите путь.");
        if(s.Length==2&&s[1]==':')s+="\\";
        s=Path.GetFullPath(s);
        var root=Path.GetPathRoot(s);
        return s.Length==root.Length ? s : s.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
    }
    public static string Parent(string s) {
        var p=Directory.GetParent(s);
        return p==null?null:p.FullName;
    }
    static bool Expected(Exception ex){return ex is IOException||ex is UnauthorizedAccessException||ex is System.Security.SecurityException||ex is NotSupportedException||ex is ArgumentException;}
    public static DirectoryListing Entries(string path,CancellationToken cancel){
        var result=new DirectoryListing();
        try {
            foreach(var p in Directory.EnumerateFileSystemEntries(path)){
                cancel.ThrowIfCancellationRequested();
                var row=new Entry{Path=p,Name=Path.GetFileName(p)};
                try {
                    var attrs=File.GetAttributes(p);
                    row.Attributes=attrs;row.Folder=(attrs&FileAttributes.Directory)!=0;
                    row.Link=(attrs&FileAttributes.ReparsePoint)!=0;
                    if(!row.Link){
                        row.Modified=File.GetLastWriteTime(p);
                        if(!row.Folder)row.Bytes=new FileInfo(p).Length;
                    }
                } catch(Exception ex){if(!Expected(ex))throw;row.Unknown=true;}
                result.Rows.Add(row);
            }
        } catch(Exception ex){if(!Expected(ex))throw;result.Error=ex.Message;}
        return result;
    }
    public static FolderSize DirectorySize(string path,CancellationToken cancel,Action<long,long> progress=null){var clock=System.Diagnostics.Stopwatch.StartNew();if(progress!=null)progress(0,0);
        var output=new FolderSize();
        var remaining=new Stack<string>(); remaining.Push(path);
        while(remaining.Count>0){
            cancel.ThrowIfCancellationRequested(); string directory=remaining.Pop();
            try {
                if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0){output.Partial=true;continue;}
                foreach(var f in Directory.EnumerateFileSystemEntries(directory)){
                    cancel.ThrowIfCancellationRequested();
                    try {
                        if(progress!=null&&clock.ElapsedMilliseconds>180){progress(output.Files,output.Directories);clock.Restart();}var attrs=File.GetAttributes(f);
                        if((attrs&FileAttributes.ReparsePoint)!=0){output.Partial=true;continue;}
                        if((attrs&FileAttributes.Directory)!=0){output.Directories++;remaining.Push(f);continue;}
                        long len=new FileInfo(f).Length;output.Files++;
                        if(long.MaxValue-output.Bytes<len){output.Bytes=long.MaxValue;output.Partial=true;}
                        else output.Bytes+=len;
                    } catch(Exception ex){if(!Expected(ex))throw;output.Partial=true;}
                }
            } catch(Exception ex){if(!Expected(ex))throw;output.Partial=true;if(directory==path&&output.Files==0&&output.Directories==0)output.RootError=true;}
        }
        return output;
    }
}
enum ReadStatus { Readable, SharingConflict, Denied, Missing, Unavailable, Link }
sealed class Owner {
    public int Pid; public string Name;
}
sealed class UsageResult {
    public ReadStatus ReadStatus;
    public int ProbeError;
    public int RestartManagerError;
    public readonly List<Owner> Owners=new List<Owner>();
    public string Short {
        get {
            switch(ReadStatus){
                case ReadStatus.Readable:return Owners.Count>0?"Используется":"Чтение доступно";
                case ReadStatus.SharingConflict:return "Конфликт доступа";
                case ReadStatus.Denied:return "Доступ запрещён";
                case ReadStatus.Missing:return "Не найден";
                case ReadStatus.Link:return "Ссылка не проверялась";
                default:return "Не удалось проверить";
            }
        }
    }
}
static class Usage {
    const int MORE_DATA=234;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    static extern SafeFileHandle CreateFileW(string file,uint access,uint share,IntPtr security,uint disp,uint flags,IntPtr template);
    [StructLayout(LayoutKind.Sequential)] struct UniqueProcess {
        public int Pid;
        public System.Runtime.InteropServices.ComTypes.FILETIME Start;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct ProcessInfo {
        public UniqueProcess Process;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string Service;
        public uint Type,Status,Session;
        [MarshalAs(UnmanagedType.Bool)] public bool Restartable;
    }
    [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode)] static extern int RmStartSession(out uint session,int flags,StringBuilder key);
    [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode)] static extern int RmRegisterResources(uint session,uint fileCount,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)] string[] names,uint pCount,IntPtr p,uint svcCount,IntPtr svc);
    [DllImport("rstrtmgr.dll")] static extern int RmGetList(uint session,out uint needed,ref uint count,[In,Out] ProcessInfo[] apps,ref uint reboot);
    [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint session);
    public static UsageResult Inspect(string path){
        var r=new UsageResult();
        try {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0){r.ReadStatus=ReadStatus.Link;return r;}
        } catch(FileNotFoundException){r.ReadStatus=ReadStatus.Missing;return r;}
          catch(DirectoryNotFoundException){r.ReadStatus=ReadStatus.Missing;return r;}
          catch(UnauthorizedAccessException){r.ReadStatus=ReadStatus.Denied;}
          catch(IOException){}
        using(var file=CreateFileW(path,0x80000000u,7,IntPtr.Zero,3,0,IntPtr.Zero)) {
            if(!file.IsInvalid)r.ReadStatus=ReadStatus.Readable;
            else {
                int e=Marshal.GetLastWin32Error();
                r.ProbeError=e;
                r.ReadStatus=e==32||e==33?ReadStatus.SharingConflict:e==5?ReadStatus.Denied:e==2||e==3?ReadStatus.Missing:ReadStatus.Unavailable;
            }
        }
        if(r.ReadStatus==ReadStatus.Missing||r.ReadStatus==ReadStatus.Denied||r.ReadStatus==ReadStatus.Unavailable)return r;
        uint session;
        r.RestartManagerError=RmStartSession(out session,0,new StringBuilder(33));
        if(r.RestartManagerError!=0)return r;
        try {
            r.RestartManagerError=RmRegisterResources(session,1,new[]{path},0,IntPtr.Zero,0,IntPtr.Zero);
            if(r.RestartManagerError!=0)return r;
            uint needed=0,count=0,reboot=0;
            r.RestartManagerError=RmGetList(session,out needed,ref count,null,ref reboot);
            for(int attempt=0;r.RestartManagerError==MORE_DATA&&attempt<3&&needed>0&&needed<16384;attempt++){
                count=needed;
                var data=new ProcessInfo[count];
                r.RestartManagerError=RmGetList(session,out needed,ref count,data,ref reboot);
                if(r.RestartManagerError==0){
                    for(int i=0;i<count&&i<data.Length;i++){
                        var a=data[i];
                        r.Owners.Add(new Owner{Pid=a.Process.Pid,Name=string.IsNullOrWhiteSpace(a.Name)?a.Service:a.Name});
                    }
                }
            }
        } finally { RmEndSession(session); }
        return r;
    }
}
}

