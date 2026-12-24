using System;using System.IO;using System.IO.Compression;using System.Collections.Generic;using System.Linq;using System.Threading;using System.Diagnostics;using System.Windows;using System.Windows.Controls;
namespace Razmer{
enum ArchiveConflict{Stop,Skip,KeepBoth}
sealed class ArchiveProgress{public long Bytes,TotalBytes;public int Done,Total;}
sealed class ArchiveResult{public int Extracted,Skipped;public bool Cancelled;public string Error;}
interface IArchiveExtractor{ArchiveResult Extract(string source,string destination,ArchiveConflict conflict,CancellationToken cancel,Action<ArchiveProgress> progress);}
sealed class ZipExtractor:IArchiveExtractor{
sealed class PlanItem{public ZipArchiveEntry Entry;public string Path;public bool Directory,Skip;}
static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
static bool TryAttributes(string path,out FileAttributes at){try{at=File.GetAttributes(path);return true;}catch(FileNotFoundException){at=0;return false;}catch(DirectoryNotFoundException){at=0;return false;}}
static void RejectLink(string path,FileAttributes at){if((at&FileAttributes.ReparsePoint)!=0)throw new IOException("Извлечение через ссылку или reparse запрещено: "+Path.GetFileName(path));}
static void CheckParents(string directory){var path=Fs.Normalize(directory);var root=Path.GetPathRoot(path);if(String.IsNullOrEmpty(root))throw new IOException("Недопустимый путь назначения.");string current=root;FileAttributes at;if(TryAttributes(current,out at))RejectLink(current,at);foreach(string part in path.Substring(root.Length).Split(new[]{'\\','/'},StringSplitOptions.RemoveEmptyEntries)){current=Path.Combine(current,part);if(!TryAttributes(current,out at))continue;RejectLink(current,at);if((at&FileAttributes.Directory)==0)throw new IOException("На месте каталога найден файл: "+part);}}
public static string ValidateDestination(string path){path=Fs.Normalize(path);CheckParents(path);FileAttributes at;if(!TryAttributes(path,out at)||(at&FileAttributes.Directory)==0)throw new IOException("Выберите существующий каталог назначения.");return path;}
static string CheckedEntry(string root,ZipArchiveEntry e,out bool directory){
string raw=e.FullName;if(String.IsNullOrEmpty(raw))throw new IOException("Архив содержит пустое имя.");string name=raw.Replace('\\','/');directory=name.EndsWith("/");
if(name.StartsWith("/")||name.IndexOf(':')>=0)throw new IOException("Абсолютный путь или поток NTFS в архиве запрещён.");
uint attr=unchecked((uint)e.ExternalAttributes),kind=(attr>>16)&0xf000;
if((attr&0x400)!=0||kind==0xa000||(kind!=0&&kind!=0x4000&&kind!=0x8000))throw new IOException("Архив содержит ссылку или специальный объект.");
if(kind==0x4000)directory=true;if(directory&&e.Length!=0)throw new IOException("Некорректная запись каталога.");
name=name.TrimEnd('/');var parts=name.Split('/');if(parts.Length==0||parts.Any(q=>!ShellFileOps.ValidName(q)))throw new IOException("Архив содержит недопустимое имя или выход из каталога.");
string path=root;foreach(string part in parts)path=Path.Combine(path,part);path=Fs.Normalize(path);
if(Same(path,root)||!ShellFileOps.Descendant(path,root))throw new IOException("Запись выходит за пределы назначения.");return path;}
static void Register(Dictionary<string,bool> kinds,string path,bool dir){bool existing;if(kinds.TryGetValue(path,out existing)&&existing!=dir)throw new IOException("Конфликт файла и каталога внутри ZIP.");kinds[path]=dir;}
static string Alternate(string target,HashSet<string> reserved){var parent=Path.GetDirectoryName(target);string ext=Path.GetExtension(target),name=Path.GetFileNameWithoutExtension(target);for(int i=1;i<10000;i++){string p=Path.Combine(parent,name+" ("+i+")"+ext);FileAttributes at;if(!reserved.Contains(p)&&!TryAttributes(p,out at))return p;}throw new IOException("Не удалось подобрать свободное имя.");}
public ArchiveResult Extract(string source,string destination,ArchiveConflict conflict,CancellationToken cancel,Action<ArchiveProgress> progress){
var result=new ArchiveResult();string temporary=null;bool tempOwned=false;long processed=0,total=0;int done=0;try{
cancel.ThrowIfCancellationRequested();source=Fs.Normalize(source);destination=Fs.Normalize(destination);FileAttributes at;
if(!TryAttributes(source,out at)||(at&FileAttributes.Directory)!=0)throw new IOException("ZIP не найден.");RejectLink(source,at);
CheckParents(destination);if(!TryAttributes(destination,out at)||(at&FileAttributes.Directory)==0)throw new IOException("Выберите существующий каталог назначения.");
using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
using(var zip=new ZipArchive(input,ZipArchiveMode.Read,false)){
var kinds=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);var explicitNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var plan=new List<PlanItem>();
if(zip.Entries.Count>100000)throw new IOException("Слишком много записей ZIP (предел 100 000).");
foreach(var e in zip.Entries){cancel.ThrowIfCancellationRequested();bool directory;string path=CheckedEntry(destination,e,out directory);
if(!explicitNames.Add(path))throw new IOException("Повторное имя в архиве (регистронезависимое).");Register(kinds,path,directory);
for(string parent=Path.GetDirectoryName(path);!Same(parent,destination);parent=Path.GetDirectoryName(parent)){if(String.IsNullOrEmpty(parent)||!ShellFileOps.Descendant(parent,destination))throw new IOException("Некорректная структура.");Register(kinds,parent,true);}
plan.Add(new PlanItem{Entry=e,Path=path,Directory=directory});if(!directory){if(e.Length<0||long.MaxValue-total<e.Length)throw new IOException("Некорректная сумма размеров.");total+=e.Length;}}
var reserved=new HashSet<string>(kinds.Keys,StringComparer.OrdinalIgnoreCase);
foreach(var dir in kinds.Where(q=>q.Value)){cancel.ThrowIfCancellationRequested();CheckParents(dir.Key);}
foreach(var item in plan.Where(q=>!q.Directory)){cancel.ThrowIfCancellationRequested();CheckParents(Path.GetDirectoryName(item.Path));
if(TryAttributes(item.Path,out at)){RejectLink(item.Path,at);if(conflict==ArchiveConflict.Stop)throw new IOException("Файл уже существует: "+Path.GetFileName(item.Path));
if(conflict==ArchiveConflict.Skip){item.Skip=true;total-=item.Entry.Length;}else{item.Path=Alternate(item.Path,reserved);reserved.Add(item.Path);}}}
try{var drive=new DriveInfo(Path.GetPathRoot(destination));if(drive.IsReady&&total>drive.AvailableFreeSpace)throw new IOException("Недостаточно свободного места для ZIP.");}catch(ArgumentException){}catch(NotSupportedException){}
if(progress!=null)progress(new ArchiveProgress{Bytes=0,TotalBytes=total,Done=0,Total=plan.Count});var buffer=new byte[128*1024];
foreach(var item in plan){cancel.ThrowIfCancellationRequested();if(item.Directory){CheckParents(item.Path);Directory.CreateDirectory(item.Path);CheckParents(item.Path);done++;}else if(item.Skip){result.Skipped++;done++;}else{
string parent=Path.GetDirectoryName(item.Path);CheckParents(parent);Directory.CreateDirectory(parent);CheckParents(parent);
temporary=Path.Combine(parent,".tomny-extract-"+Guid.NewGuid().ToString("N")+".tmp");long entryBytes=0;
using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){tempOwned=true;using(var data=item.Entry.Open()){for(;;){cancel.ThrowIfCancellationRequested();int n=data.Read(buffer,0,buffer.Length);if(n==0)break;if(n>item.Entry.Length-entryBytes||n>total-processed)throw new IOException("Распакованный размер не совпадает с объявленным.");output.Write(buffer,0,n);entryBytes+=n;processed+=n;if(progress!=null)progress(new ArchiveProgress{Bytes=processed,TotalBytes=total,Done=done,Total=plan.Count});}}output.Flush(true);}
if(entryBytes!=item.Entry.Length)throw new IOException("Неполная запись ZIP.");cancel.ThrowIfCancellationRequested();CheckParents(parent);if(TryAttributes(item.Path,out at))throw new IOException("Назначение изменилось во время распаковки; файл не заменён.");
File.Move(temporary,item.Path);tempOwned=false;temporary=null;result.Extracted++;done++;
}if(progress!=null)progress(new ArchiveProgress{Bytes=processed,TotalBytes=total,Done=done,Total=plan.Count});}}
}catch(OperationCanceledException){result.Cancelled=true;}catch(Exception ex){result.Error=ex.Message;}finally{if(tempOwned&&temporary!=null){try{CheckParents(Path.GetDirectoryName(temporary));File.Delete(temporary);}catch(Exception){result.Error=(result.Error??"")+" Временный файл не удалось убрать.";}}}return result;
}
}
partial class Scene{
CancellationTokenSource archiveCancel;
bool SelectedZip(out Entry e){e=Active();return CanOperateSelection()&&SelectedRows().Count==1&&e!=null&&!e.Folder&&String.Equals(Path.GetExtension(e.Name),".zip",StringComparison.OrdinalIgnoreCase);}
void AddArchiveCommands(Action<string,Action> add){Entry e;if(!SelectedZip(out e))return;string src=e.Path;add("Извлечь сюда",()=>ArchivePrompt(src,Folder));add("Извлечь в…",()=>ChooseArchiveFolder(src));}
void ChooseArchiveFolder(string source){var dlg=new FolderPicker(win,Folder);dlg.ShowDialog();if(dlg.ChosenPath!=null)ArchivePrompt(source,dlg.ChosenPath);}
void ArchivePrompt(string source,string dest){if(!CanWriteFolder())return;var list=new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>("Остановить, если файл существует",()=>RunArchive(source,dest,ArchiveConflict.Stop)),new KeyValuePair<string,Action>("Пропускать существующие",()=>RunArchive(source,dest,ArchiveConflict.Skip)),new KeyValuePair<string,Action>("Сохранять оба файла",()=>RunArchive(source,dest,ArchiveConflict.KeepBoth)),new KeyValuePair<string,Action>("Отмена",()=>{})};
ShowMenu("Извлечение ZIP",list);if(Overlay!=null)((StackPanel)((ScrollViewer)Overlay.Child).Content).Children.Insert(1,PropertyText(Path.GetFileName(source)+"\nКуда: "+dest+"\nВыберите действие при совпадении имён. Существующие файлы не перезаписываются."));}
void RunArchive(string source,string dest,ArchiveConflict conflict){if(fileBusy)return;fileBusy=true;string view=Folder;archiveCancel=new CancellationTokenSource();var ct=archiveCancel;FileOperationNotice="Подготовка ZIP…";ShowMenu("Извлечение ZIP",new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>("Отменить извлечение",()=>ct.Cancel())});
var card=Overlay;TextBlock status=null;ProgressBar progressBar=null;if(card!=null){var panel=(StackPanel)((ScrollViewer)card.Child).Content;status=PropertyText("Проверяю структуру ZIP…");progressBar=new ProgressBar{Template=(System.Windows.Controls.ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ProgressBar""><Grid><Border x:Name=""PART_Track"" Background=""#183244"" CornerRadius=""4""/><Border x:Name=""PART_Indicator"" Background=""#4DDCED"" CornerRadius=""4"" HorizontalAlignment=""Left""/></Grid></ControlTemplate>"),Minimum=0,Maximum=100,Height=12,Margin=new Thickness(10,4,10,9),Foreground=S("#4DDCED"),Background=S("#183244"),BorderBrush=S("#354D73")};panel.Children.Insert(1,status);panel.Children.Insert(2,progressBar);}
var clock=Stopwatch.StartNew();System.Threading.Tasks.Task.Run(()=>{IArchiveExtractor extractor=new ZipExtractor();var r=extractor.Extract(source,dest,conflict,ct.Token,p=>{if(clock.ElapsedMilliseconds<120&&p.Done<p.Total)return;clock.Restart();Post(()=>{if(archiveCancel!=ct)return;FileOperationNotice="ZIP: "+p.Done+"/"+p.Total;if(Overlay==card&&status!=null){status.Text=SizeText.Format(p.Bytes)+" / "+SizeText.Format(p.TotalBytes)+" · "+p.Done+"/"+p.Total;progressBar.Value=p.TotalBytes>0?Math.Min(100,100.0*p.Bytes/p.TotalBytes):p.Total>0?100.0*p.Done/p.Total:100; }InvalidateVisual();});});Post(()=>{if(archiveCancel!=ct)return;archiveCancel=null;fileBusy=false;ct.Dispose();if(Overlay==card)CloseMenu();if(Same(Folder,view))Open(Folder,false);FileOperationNotice=(r.Cancelled?"Отменено":r.Error!=null?"Ошибка ZIP: "+r.Error:"ZIP завершён")+" · извлечено "+r.Extracted+", пропущено "+r.Skipped;InvalidateVisual();ShowMenu("Извлечение ZIP",new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>("Закрыть",()=>{})});if(Overlay!=null)((StackPanel)((ScrollViewer)Overlay.Child).Content).Children.Insert(1,PropertyText(FileOperationNotice+(r.Cancelled||r.Error!=null?"\nУже завершённые файлы сохранены.":"")));});});}
}}
