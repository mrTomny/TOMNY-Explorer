using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Collections.Specialized;using System.Runtime.InteropServices;using System.Threading;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Interop;
namespace Razmer{
enum FileVerb { Copy, Move, Rename, NewFolder, Recycle }
sealed class FileOperationResult {public bool Completed,Aborted;public string Error;}
static class ShellFileOps{
[ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IFileOperation{
[PreserveSig]int Advise(IntPtr s,out uint cookie);[PreserveSig]int Unadvise(uint cookie);[PreserveSig]int SetOperationFlags(uint flags);
[PreserveSig]int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)]string s);[PreserveSig]int SetProgressDialog(IntPtr p);[PreserveSig]int SetProperties(IntPtr p);[PreserveSig]int SetOwnerWindow(IntPtr hwnd);
[PreserveSig]int ApplyPropertiesToItem(IntPtr item);[PreserveSig]int ApplyPropertiesToItems(IntPtr items);
[PreserveSig]int RenameItem(IntPtr item,[MarshalAs(UnmanagedType.LPWStr)]string n,IntPtr sink);[PreserveSig]int RenameItems(IntPtr items,[MarshalAs(UnmanagedType.LPWStr)]string n);
[PreserveSig]int MoveItem(IntPtr item,IntPtr dest,[MarshalAs(UnmanagedType.LPWStr)]string n,IntPtr sink);[PreserveSig]int MoveItems(IntPtr items,IntPtr dest);
[PreserveSig]int CopyItem(IntPtr item,IntPtr dest,[MarshalAs(UnmanagedType.LPWStr)]string n,IntPtr sink);[PreserveSig]int CopyItems(IntPtr items,IntPtr dest);
[PreserveSig]int DeleteItem(IntPtr item,IntPtr sink);[PreserveSig]int DeleteItems(IntPtr items);
[PreserveSig]int NewItem(IntPtr folder,uint attrs,[MarshalAs(UnmanagedType.LPWStr)]string n,[MarshalAs(UnmanagedType.LPWStr)]string template,IntPtr sink);
[PreserveSig]int PerformOperations();[PreserveSig]int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
}
[DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]static extern int SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid iid,out IntPtr item);
[StructLayout(LayoutKind.Sequential)]struct RecycleInfo{public uint cbSize;public long size,count;}
[DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]static extern int SHQueryRecycleBin(string root,ref RecycleInfo info);
static void Hr(int r){if(r<0)Marshal.ThrowExceptionForHR(r);}
static IntPtr Item(string path,List<IntPtr> allocated){Guid iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");IntPtr obj;int hr=SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out obj);
if(hr<0&&path.Length>=248){if(obj!=IntPtr.Zero)Marshal.Release(obj);hr=SHCreateItemFromParsingName(Fs.NativePath(path),IntPtr.Zero,ref iid,out obj);}Hr(hr);if(obj==IntPtr.Zero)throw new IOException("Windows не открыл объект.");allocated.Add(obj);return obj;}
static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
public static bool Descendant(string child,string parent){return child.StartsWith(parent.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
public static bool ValidName(string name){if(String.IsNullOrWhiteSpace(name)||name=="."||name==".."||name.EndsWith(".")||name.EndsWith(" ")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return false;string stem=name.Split('.')[0].ToUpperInvariant();return stem!="CON"&&stem!="PRN"&&stem!="AUX"&&stem!="NUL"&&!(stem.Length==4&&(stem.StartsWith("COM")||stem.StartsWith("LPT"))&&stem[3]>='1'&&stem[3]<='9');}
static FileAttributes SafeAttributes(string p){var at=File.GetAttributes(p);if((at&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка или reparse: операция не выполнена.");return at;}
public static long RecycleCount(string path){var root=Path.GetPathRoot(path);var info=new RecycleInfo{cbSize=(uint)Marshal.SizeOf(typeof(RecycleInfo))};return SHQueryRecycleBin(root,ref info)>=0?info.count:-1;}
static void ValidateRecycle(string path){var root=Path.GetPathRoot(path);if(String.IsNullOrEmpty(root)||new DriveInfo(root).DriveType!=DriveType.Fixed)throw new IOException("Корзина недоступна на этом типе диска. Безвозвратное удаление не выполняется.");var i=new RecycleInfo{cbSize=(uint)Marshal.SizeOf(typeof(RecycleInfo))};if(SHQueryRecycleBin(root,ref i)<0)throw new IOException("Не удалось подтвердить доступность корзины. Безвозвратное удаление не выполняется.");}
public static FileOperationResult Execute(FileVerb verb,IEnumerable<string> paths,string dest,string name,IntPtr owner,bool testing=false){
IFileOperation op=null;var allocated=new List<IntPtr>();try{
var sources=(paths??Enumerable.Empty<string>()).Select(Fs.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
if(verb==FileVerb.NewFolder||verb==FileVerb.Rename){if(!ValidName(name))throw new IOException("Недопустимое имя файла или папки.");}
if(verb==FileVerb.NewFolder||verb==FileVerb.Copy||verb==FileVerb.Move){dest=Fs.Normalize(dest);if((SafeAttributes(dest)&FileAttributes.Directory)==0)throw new IOException("Место назначения не является папкой.");}
if(verb!=FileVerb.NewFolder&&sources.Count==0)throw new IOException("Нет выбранных объектов.");
if(verb==FileVerb.Rename&&sources.Count!=1)throw new IOException("Для переименования выберите один объект.");
foreach(var p in sources){if(Same(p,Path.GetPathRoot(p)))throw new IOException("Операция над корнем тома не допускается.");var at=SafeAttributes(p);
if(verb==FileVerb.Copy||verb==FileVerb.Move){if((at&FileAttributes.Directory)!=0&&(Same(dest,p)||Descendant(dest,p)))throw new IOException("Нельзя поместить папку в неё саму.");}
if(verb==FileVerb.Recycle)ValidateRecycle(p);}
if(verb==FileVerb.NewFolder){var target=Path.Combine(dest,name);if(File.Exists(target)||Directory.Exists(target))throw new IOException("Такое имя уже существует.");}
if(verb==FileVerb.Rename){var target=Path.Combine(Path.GetDirectoryName(sources[0]),name);if(!Same(target,sources[0])&&(File.Exists(target)||Directory.Exists(target)))throw new IOException("Такое имя уже существует.");}
op=(IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
uint flags=0x20000040; // shell undo record; no silent affirmative overwrite
if(verb==FileVerb.Recycle)flags|=0x00080000|0x4000; // recycle, warn if permanent
if(testing){flags|=0x4|0x400|0x100000;if(verb==FileVerb.Recycle)flags|=0x10;} // only synthetic tests; fail early without dialogs
Hr(op.SetOperationFlags(flags));if(owner!=IntPtr.Zero)Hr(op.SetOwnerWindow(owner));IntPtr dst=IntPtr.Zero;
if(verb==FileVerb.NewFolder||verb==FileVerb.Copy||verb==FileVerb.Move)dst=Item(dest,allocated);
if(verb==FileVerb.NewFolder)Hr(op.NewItem(dst,0x10,name,null,IntPtr.Zero));
foreach(var p in sources){IntPtr src=Item(p,allocated);switch(verb){case FileVerb.Copy:Hr(op.CopyItem(src,dst,null,IntPtr.Zero));break;case FileVerb.Move:Hr(op.MoveItem(src,dst,null,IntPtr.Zero));break;case FileVerb.Rename:Hr(op.RenameItem(src,name,IntPtr.Zero));break;case FileVerb.Recycle:Hr(op.DeleteItem(src,IntPtr.Zero));break;}}
Hr(op.PerformOperations());bool aborted;Hr(op.GetAnyOperationsAborted(out aborted));return new FileOperationResult{Completed=!aborted,Aborted=aborted};
}catch(Exception ex){return new FileOperationResult{Error=ex.Message};}finally{foreach(var p in allocated)Marshal.Release(p);if(op!=null)Marshal.ReleaseComObject(op);}
}
}
static class FileTransfer {
const string Drop="Preferred DropEffect";
public static DataObject Make(IEnumerable<string> paths,bool cut){var data=new DataObject();var list=new StringCollection();list.AddRange(paths.ToArray());data.SetFileDropList(list);data.SetData(Drop,new MemoryStream(BitConverter.GetBytes(cut?2:1)));return data;}
public static bool Read(IDataObject data,out string[] paths,out bool cut){paths=new string[0];cut=false;if(data==null||!data.GetDataPresent(DataFormats.FileDrop))return false;
var files=data.GetData(DataFormats.FileDrop) as string[];if(files==null||files.Length==0)return false;paths=files;
var effect=data.GetData(Drop);var stream=effect as MemoryStream;var bytes=effect as byte[]??(stream!=null?stream.ToArray():null);cut=bytes!=null&&bytes.Length>=4&&(BitConverter.ToInt32(bytes,0)&2)!=0;return true;}
}
partial class Scene{
readonly HashSet<string> MultiSelection=new HashSet<string>(StringComparer.OrdinalIgnoreCase);string selectionAnchor="";bool fileBusy;string FileOperationNotice="";
public bool IsRowSelected(Entry e){return e!=null&&(MultiSelection.Contains(e.Path)||Same(e.Path,Picked));}
public int SelectionCount{get{return MultiSelection.Count>0?MultiSelection.Count:String.IsNullOrEmpty(Picked)?0:1;}}
public List<Entry> SelectedRows(){return Rows().Where(IsRowSelected).ToList();}
void ResetPickedRows(){MultiSelection.Clear();selectionAnchor="";}
public void PickRows(Entry e,ModifierKeys mods){if(e==null)return;if(PC){Select(e);return;}var rows=Rows();if((mods&ModifierKeys.Shift)!=0){int start=rows.FindIndex(q=>Same(q.Path,selectionAnchor)),end=rows.FindIndex(q=>Same(q.Path,e.Path));if(start<0)start=rows.FindIndex(q=>Same(q.Path,Picked));if(start<0)start=end;if((mods&ModifierKeys.Control)==0)MultiSelection.Clear();if(start>=0&&end>=0)for(int i=Math.Min(start,end);i<=Math.Max(start,end);i++)MultiSelection.Add(rows[i].Path);Select(e,false);}
else if((mods&ModifierKeys.Control)!=0){if(MultiSelection.Count==0&&!String.IsNullOrEmpty(Picked))MultiSelection.Add(Picked);if(!MultiSelection.Add(e.Path)){MultiSelection.Remove(e.Path);if(Same(Picked,e.Path)){var next=rows.FirstOrDefault(q=>MultiSelection.Contains(q.Path));if(next!=null)Select(next,false);else{Picked="";detail.Cancel();Children.Clear();}}}else Select(e,false);selectionAnchor=e.Path;}
else Select(e);InvalidateVisual();}
void PickAll(){if(PC)return;var rows=Rows();MultiSelection.Clear();foreach(var e in rows)MultiSelection.Add(e.Path);if(rows.Count>0){selectionAnchor=rows[0].Path;Select(rows[0],false);}InvalidateVisual();}
bool CanWriteFolder(){return !PC&&!String.IsNullOrWhiteSpace(Folder)&&!fileBusy;}
bool CanOperateSelection(){var rows=SelectedRows();return CanWriteFolder()&&rows.Count>0&&rows.All(e=>!e.Unknown&&!e.Link);}
void CopySelection(bool cut){if(!CanOperateSelection())return;try{Clipboard.SetDataObject(FileTransfer.Make(SelectedRows().Select(e=>e.Path),cut),true);FileOperationNotice=cut?"Подготовлено к перемещению":"Скопировано в буфер обмена";InvalidateVisual();}catch(Exception ex){FileOperationNotice=ex.Message;InvalidateVisual();}}
void PasteSelection(){if(!CanWriteFolder())return;try{string[] paths;bool cut;if(!FileTransfer.Read(Clipboard.GetDataObject(),out paths,out cut)){FileOperationNotice="В буфере обмена нет файлов и папок.";InvalidateVisual();return;}RunShell(cut?FileVerb.Move:FileVerb.Copy,paths,Folder,null);}catch(Exception ex){FileOperationNotice=ex.Message;InvalidateVisual();}}
void RunShell(FileVerb verb,string[] paths,string dest,string name){if(fileBusy)return;fileBusy=true;string view=Folder;var hwnd=win==null?IntPtr.Zero:new WindowInteropHelper(win).Handle;FileOperationNotice="Выполняется файловая операция…";InvalidateVisual();
var worker=new Thread(()=>{var r=ShellFileOps.Execute(verb,paths,dest,name,hwnd);Post(()=>{fileBusy=false;FileOperationNotice=r.Error!=null?"Ошибка: "+r.Error:r.Aborted?"Операция отменена / часть объектов пропущена":"Операция Windows завершена";if(Same(Folder,view))Open(Folder,false);InvalidateVisual();if(r.Error!=null){ShowMenu("Файловая операция",new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>("Закрыть",()=>{})});if(Overlay!=null){var panel=(StackPanel)((ScrollViewer)Overlay.Child).Content;panel.Children.Insert(1,PropertyText(r.Error));}}});});worker.SetApartmentState(ApartmentState.STA);worker.IsBackground=true;worker.Start();}
void NamePrompt(bool folder){if(!CanWriteFolder()||(!folder&&(!CanOperateSelection()||SelectedRows().Count!=1)))return;var row=folder?null:SelectedRows()[0];string here=Folder;TextBox field=null;Action commit=()=>{string text=field.Text;if(!ShellFileOps.ValidName(text)){FileOperationNotice="Недопустимое имя.";InvalidateVisual();return;}RunShell(folder?FileVerb.NewFolder:FileVerb.Rename,row==null?new string[0]:new[]{row.Path},here,text);};
ShowMenu(folder?"Новая папка":"Переименовать",new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>(folder?"Создать":"Сохранить",commit),new KeyValuePair<string,Action>("Отмена",()=>{})});if(Overlay==null)return;field=new TextBox{Text=folder?"Новая папка":row.Name,Background=S("#102032"),Foreground=S("#EDF5FF"),BorderBrush=S("#4DDCED"),FontSize=15,Padding=new Thickness(7),Margin=new Thickness(3,5,3,7)};((StackPanel)((ScrollViewer)Overlay.Child).Content).Children.Insert(1,field);field.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;CloseMenu();commit();}};field.Focus();field.SelectAll();}
void RecycleSelected(){if(!CanOperateSelection())return;var paths=SelectedRows().Select(e=>e.Path).ToArray();ShowMenu("Переместить в корзину?",new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>("В корзину",()=>RunShell(FileVerb.Recycle,paths,null,null)),new KeyValuePair<string,Action>("Отмена",()=>{})});if(Overlay!=null)((StackPanel)((ScrollViewer)Overlay.Child).Content).Children.Insert(1,PropertyText("Выбрано: "+paths.Length+". Безвозвратное удаление не предусмотрено."));}
public bool AllowClose(){if(!fileBusy)return true;var ct=archiveCancel;var choices=new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>("Дождаться",()=>{})};if(ct!=null)choices.Add(new KeyValuePair<string,Action>("Отменить извлечение",()=>ct.Cancel()));ShowMenu("Операция ещё выполняется",choices);
if(Overlay!=null)((StackPanel)((ScrollViewer)Overlay.Child).Content).Children.Insert(1,PropertyText(ct!=null?"Дождитесь завершения или отмените извлечение. Затем окно можно закрыть.":"Дождитесь окончания либо отмените операцию в окне Windows. Затем окно можно закрыть."));return false;}
void AddFileCommands(Action<string,Action> add,bool selection){if(!CanWriteFolder())return;if(selection&&CanOperateSelection()){add("Копировать    Ctrl+C",()=>CopySelection(false));add("Вырезать    Ctrl+X",()=>CopySelection(true));if(SelectedRows().Count==1)add("Переименовать    F2",()=>NamePrompt(false));add("В корзину    Delete",RecycleSelected);}add("Вставить    Ctrl+V",PasteSelection);add("Новая папка",()=>NamePrompt(true));}
}}
