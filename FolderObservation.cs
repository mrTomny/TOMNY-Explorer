using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Diagnostics;using System.Threading;using System.Threading.Tasks;using System.Windows.Threading;
namespace Razmer{partial class Scene{
FileSystemWatcher folderWatcher;string watchedFolder;int watchEpoch;bool watchCreating,watchSnapshotBusy,listingReady;
readonly object watchGate=new object();readonly HashSet<string> watchDirty=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
bool watchOverflow,watchSignal;long watchLast;DispatcherTimer watchTimer;CancellationTokenSource watchRefreshCancel;
public int WatchRefreshCount;public string WatchStatus="";
readonly Dictionary<string,Entry> FileIndex=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
readonly HashSet<string> staleScanPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase),dirtyMeasurePaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
int partialCount;
static bool Incomplete(Entry e){return e.Unknown||e.Link||e.Partial||!e.Bytes.HasValue;}
static bool MeasuredFolder(Entry e){return e.Folder&&!e.Link&&!e.Unknown&&(e.Bytes.HasValue||e.ScanFailed);}
void IndexListing(){FileIndex.Clear();foreach(var e in Files)FileIndex[e.Path]=e;ScanTotal=Files.Count(e=>e.Folder&&!e.Link&&!e.Unknown);ScanDone=Files.Count(MeasuredFolder);Recompute();}
void ClearListingState(){listingReady=false;FileIndex.Clear();staleScanPaths.Clear();dirtyMeasurePaths.Clear();partialCount=0;if(watchRefreshCancel!=null)watchRefreshCancel.Cancel();if(watchTimer!=null)watchTimer.Stop();lock(watchGate){watchDirty.Clear();watchOverflow=false;watchSignal=false;}}
void StopWatch(){Interlocked.Increment(ref watchEpoch);watchedFolder=null;watchCreating=false;watchSnapshotBusy=false;WatchStatus="";if(watchTimer!=null)watchTimer.Stop();if(watchRefreshCancel!=null)watchRefreshCancel.Cancel();lock(watchGate){watchDirty.Clear();watchOverflow=false;watchSignal=false;}var old=folderWatcher;folderWatcher=null;if(old!=null)Task.Run(()=>old.Dispose());}
void SetWatchFolder(string p){if(p==Computer){StopWatch();return;}if(Same(watchedFolder,p)&&(folderWatcher!=null||watchCreating))return;
StopWatch();watchedFolder=p;int stamp=watchEpoch;watchCreating=true;WatchStatus="Автообновление: подключение…";
Task.Run(()=>{FileSystemWatcher w=null;try{w=new FileSystemWatcher(p){IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.Size|NotifyFilters.LastWrite|NotifyFilters.Attributes,InternalBufferSize=16384};
w.Created+=(o,e)=>RecordWatch(stamp,e.FullPath,false);w.Deleted+=(o,e)=>RecordWatch(stamp,e.FullPath,false);w.Changed+=(o,e)=>RecordWatch(stamp,e.FullPath,false);
w.Renamed+=(o,e)=>{RecordWatch(stamp,e.OldFullPath,false);RecordWatch(stamp,e.FullPath,false);};w.Error+=(o,e)=>RecordWatch(stamp,null,true);
w.EnableRaisingEvents=true;var ready=w;Post(()=>{if(watchEpoch!=stamp||Closed){ready.Dispose();return;}folderWatcher=ready;watchCreating=false;WatchStatus="Автообновление включено";InvalidateVisual();});}
catch(Exception){if(w!=null)w.Dispose();Post(()=>{if(watchEpoch!=stamp)return;watchCreating=false;WatchStatus="Автообновление недоступно · F5";InvalidateVisual();});}});
}
void RecordWatch(int stamp,string path,bool overflow){if(stamp!=Volatile.Read(ref watchEpoch)||Closed)return;bool post=false;lock(watchGate){if(stamp!=watchEpoch)return;watchLast=Stopwatch.GetTimestamp();if(overflow||watchDirty.Count>=1024){watchOverflow=true;watchDirty.Clear();}else if(path!=null&&!watchOverflow)watchDirty.Add(path);if(!watchSignal){watchSignal=true;post=true;}}if(post)Post(()=>{if(stamp!=watchEpoch)return;if(watchTimer==null){watchTimer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(300)};watchTimer.Tick+=(o,e)=>WatchTick();}watchTimer.Start();});}
void WatchTick(){if(Closed||PC||watchedFolder==null){watchTimer.Stop();return;}if(watchSnapshotBusy||!listingReady||fileBusy)return;HashSet<string> changed;bool all;lock(watchGate){if((Stopwatch.GetTimestamp()-watchLast)/(double)Stopwatch.Frequency<.35)return;changed=new HashSet<string>(watchDirty,StringComparer.OrdinalIgnoreCase);all=watchOverflow;watchDirty.Clear();watchOverflow=false;watchSignal=false;}watchTimer.Stop();if(changed.Count==0&&!all)return;
watchSnapshotBusy=true;var p=Folder;int gen=Generation,epoch=watchEpoch;var cancel=new CancellationTokenSource();watchRefreshCancel=cancel;
Task.Run(()=>{DirectoryListing snapshot=null;try{snapshot=Fs.Entries(p,cancel.Token);}catch(OperationCanceledException){}catch(Exception ex){snapshot=new DirectoryListing{Error=ex.Message};}Post(()=>{if(watchEpoch!=epoch||watchRefreshCancel!=cancel){cancel.Dispose();return;}watchRefreshCancel=null;watchSnapshotBusy=false;cancel.Dispose();if(Generation!=gen||!Same(Folder,p)||snapshot==null)return;if(snapshot.Error!=null){WatchStatus="Автообновление: "+snapshot.Error;InvalidateVisual();return;}MergeSnapshot(snapshot.Rows,changed,all);});});}
static void RetainSize(Entry to,Entry from){to.Bytes=from.Bytes;to.Partial=from.Partial;to.ScanFailed=from.ScanFailed;to.RootIssue=from.RootIssue;to.ChildFiles=from.ChildFiles;to.ChildDirectories=from.ChildDirectories;to.SkippedLinks=from.SkippedLinks;to.DeniedObjects=from.DeniedObjects;to.MissingObjects=from.MissingObjects;to.ReadErrors=from.ReadErrors;to.SizeOverflow=from.SizeOverflow;}
void MergeSnapshot(List<Entry> fresh,HashSet<string> changed,bool all){bool activeChanged=false;var previous=FileIndex;
foreach(var e in fresh){Entry old;bool exists=previous.TryGetValue(e.Path,out old);bool dirty=all||changed.Contains(e.Path)||!exists||old.Modified!=e.Modified||old.Attributes!=e.Attributes;
if(e.Folder&&!e.Unknown&&!e.Link){if(!dirty&&old!=null)RetainSize(e,old);else{staleScanPaths.Add(e.Path);if(!all&&!Stopped&&Auto(Folder))dirtyMeasurePaths.Add(e.Path);}}
if(dirty){checkedPaths.Remove(e.Path);if(Same(Picked,e.Path))activeChanged=true;}}
var live=new HashSet<string>(fresh.Select(e=>e.Path),StringComparer.OrdinalIgnoreCase);foreach(var key in checkedPaths.Keys.Where(q=>!live.Contains(q)).ToList())checkedPaths.Remove(key);dirtyMeasurePaths.RemoveWhere(q=>!live.Contains(q));staleScanPaths.RemoveWhere(q=>!live.Contains(q));MultiSelection.RemoveWhere(q=>!live.Contains(q));
Files=fresh;Revision++;IndexListing();var active=Files.FirstOrDefault(e=>Same(e.Path,Picked));if(active==null){var next=Rows().FirstOrDefault(e=>MultiSelection.Contains(e.Path))??Rows().FirstOrDefault();if(next!=null)Select(next,false);else{Picked="";Children.Clear();detail.Cancel();}}
else if(activeChanged)Select(active,false);
WatchRefreshCount++;WatchStatus=all?"Каталог обновлён; размеры требуют проверки":"Автообновление включено";InvalidateVisual();BeginDirtyScan();}
void BeginDirtyScan(){if(Scanning||Stopped||dirtyMeasurePaths.Count==0||!Auto(Folder)||nav.IsCancellationRequested)return;
var paths=dirtyMeasurePaths.Where(p=>FileIndex.ContainsKey(p)).ToList();dirtyMeasurePaths.Clear();if(paths.Count==0)return;foreach(var path in paths)staleScanPaths.Remove(path);Scanning=true;MeasureAllowed=true;Revision++;Notice="Пересчёт изменённых папок…";InvalidateVisual();int stamp=Generation;var ct=nav.Token;
Task.Run(()=>{try{var batch=new List<Tuple<string,FolderSize>>();foreach(var p in paths){ct.ThrowIfCancellationRequested();Post(()=>{if(stamp==Generation){ActiveScan=p;InvalidateVisual();}});var fs=Fs.DirectorySize(p,ct);batch.Add(Tuple.Create(p,fs));if(batch.Count>=24){Publish(stamp,batch);batch=new List<Tuple<string,FolderSize>>();}}Publish(stamp,batch);Post(()=>{if(stamp!=Generation)return;Scanning=false;Revision++;Notice=HasPartial?"Размер предварительный":"";
InvalidateVisual();BeginDirtyScan();});}catch(OperationCanceledException){}catch(Exception ex){Post(()=>{if(stamp==Generation){Scanning=false;ScanError=true;Notice=ex.Message;InvalidateVisual();}});}},ct);}
}}
