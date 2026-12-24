using System;using System.Linq;using System.Collections.Generic;using System.IO;using System.Windows;using System.Windows.Input;using System.Windows.Media;
namespace Razmer{partial class Scene{
const int DefaultColumnMask=(1<<0)|(1<<1)|(1<<4);
int columnMask=DefaultColumnMask;readonly double[] columnWidths=new double[6];
readonly string[] columnNames={"Имя","Размер","Тип","Изменён","Доля в папке","Состояние"};
readonly double[] columnMinimum={175,135,90,145,145,135};
readonly int[] columnOrder={0,1,4,2,3,5};
sealed class ColumnSlot{public int Id;public double X,W;}
readonly List<ColumnSlot> columnSlots=new List<ColumnSlot>();readonly List<ColumnSlot> resizeSlots=new List<ColumnSlot>();
Rect columnHeader=Rect.Empty,scrollTrack=Rect.Empty;bool scrollDragging;double scrollDragStart,scrollDragOffset,scrollDragSpan;double columnDataLeft,columnDataRight,columnScroll,columnScrollMax,columnDataTotal;int resizing=-1;double resizeStart,resizeWidth;
public bool ColumnVisible(int id){return id==0||(id>=0&&id<6&&(columnMask&(1<<id))!=0);}
public double RequestedColumnWidth(int id){return columnWidths[id];}
public double ColumnHorizontalMaximum{get{return columnScrollMax;}}
public double ColumnHorizontalOffset{get{return columnScroll;}}
public double ColumnBoundary(int id){var slot=resizeSlots.FirstOrDefault(q=>q.Id==id);return slot==null?-1:slot.X+slot.W;}
void ResetColumnGeometry(){columnHeader=Rect.Empty;scrollTrack=Rect.Empty;columnSlots.Clear();resizeSlots.Clear();}
double Preferred(int id,double fallback){return columnWidths[id]>0?columnWidths[id]:Math.Max(columnMinimum[id],fallback);}
void EnsureVisibleSort(){if(!ColumnVisible(Column)){Column=ColumnVisible(1)?1:0;desc=Column==1;}}
void BuildColumns(double x,double right){columnSlots.Clear();resizeSlots.Clear();double w=right-x;columnHeader=new Rect(x,204,w,34);
var dataIds=columnOrder.Skip(1).Where(ColumnVisible).ToArray();double name=Preferred(0,dataIds.Length==0?w-25:Math.Max(205,Math.Min(460,w*.36)));
name=Math.Min(name,Math.Max(columnMinimum[0],w-(dataIds.Length>0?155:24)));columnSlots.Add(new ColumnSlot{Id=0,X=x,W=name});
columnDataLeft=x+name;columnDataRight=right-12;double viewport=Math.Max(1,columnDataRight-columnDataLeft);
double defaultSize=Math.Max(150,Math.Min(215,w*.25));columnDataTotal=0;var widths=new Dictionary<int,double>();
foreach(int id in dataIds){double fallback=id==1?defaultSize:id==4?(dataIds.Length<=2?Math.Min(420,Math.Max(165,viewport-(ColumnVisible(1)?defaultSize:0))):220):id==2?115:id==3?155:165;double width=Preferred(id,fallback);widths[id]=width;columnDataTotal+=width;}
columnScrollMax=Math.Max(0,columnDataTotal-viewport);columnScroll=Math.Max(0,Math.Min(columnScroll,columnScrollMax));double pos=columnDataLeft-columnScroll;
foreach(int id in dataIds){columnSlots.Add(new ColumnSlot{Id=id,X=pos,W=widths[id]});pos+=widths[id];}
SizeColumnX=columnSlots.Any(q=>q.Id==1)?columnSlots.First(q=>q.Id==1).X+8:-1;
ShareColumnX=columnSlots.Any(q=>q.Id==4)?columnSlots.First(q=>q.Id==4).X+8:-1;}
void PaintHeader(ColumnSlot slot,bool sticky){double l=sticky?slot.X:Math.Max(slot.X,columnDataLeft),r=sticky?slot.X+slot.W:Math.Min(slot.X+slot.W,columnDataRight);if(r-l<=0)return;int id=slot.Id;double textX=slot.X+(sticky?16:8);
string label=id==4&&HasPartial?(slot.W>=210?"Доля · предварительно":"Доля ~"):columnNames[id];T(label+(Column==id?(desc?"  ↓":"  ↑"):""),textX,209,Math.Max(1,slot.W-(sticky?27:16)),16,Column==id?cyan:white,true);
hit(l,205,r-l,32,()=>Sort(id));double edge=slot.X+slot.W;if(sticky||edge>columnDataLeft+3&&edge<=columnDataRight+1){line(edge,209,edge,233,S("#47728B"),1);resizeSlots.Add(slot);}}
void PaintColumn(Entry e,ColumnSlot slot,double y,double rh,bool on){double x=slot.X+8,w=Math.Max(1,slot.W-16);if(slot.Id==1)T(SizeCellText(e),x,y+3,w,15,SizeCellColor(e));
else if(slot.Id==2)T(e.Kind,x,y+3,w,15,dim);
else if(slot.Id==3)T(e.Modified.Year<=1601?"—":e.Modified.ToString("dd.MM.yyyy HH:mm"),x,y+3,w,14,dim);
else if(slot.Id==4){double f=Total>0?(e.Bytes??0)/Total:0;if(e.Bytes.HasValue&&(!HasPartial||Total>0)){double bw=Math.Min(330,Math.Max(12,w-73));bar(x,y+rh*.5-4,bw,8,f);T((HasPartial?"~ ":"")+Pct(f),x+bw+7,y+2,Math.Max(1,w-bw-7),14,dim);}else T("—",x,y+2,w,15,dim);}
else if(slot.Id==5)T(DisplayedState(e),x,y+3,w,14,dim);}
string DisplayedState(Entry e){UsageResult usage;return checkedPaths.TryGetValue(e.Path,out usage)?usage.Short+(usage.Owners.Count>0?" · PID "+usage.Owners[0].Pid:""):e.Folder?RowPhase(e):"Не проверено";}
public bool BeginColumnResize(double x,double y){if(columnHeader.IsEmpty||y<columnHeader.Y||y>columnHeader.Bottom)return false;var slot=resizeSlots.FirstOrDefault(q=>Math.Abs(x-q.X-q.W)<=6);if(slot==null)return false;resizing=slot.Id;resizeStart=x;resizeWidth=slot.W;return true;}
public void DragColumnResize(double x){if(resizing<0)return;columnWidths[resizing]=Math.Max(columnMinimum[resizing],Math.Min(900,resizeWidth+x-resizeStart));InvalidateVisual();}
public void EndColumnResize(){resizing=-1;scrollDragging=false;Cursor=null;}
public bool BeginColumnScroll(double x,double y){if(scrollTrack.IsEmpty||!scrollTrack.Contains(new Point(x,y))||columnScrollMax<.5)return false;double v=scrollTrack.Width,thumb=Math.Max(24,v*v/columnDataTotal);scrollDragSpan=Math.Max(1,v-thumb);double left=scrollTrack.X+scrollDragSpan*columnScroll/columnScrollMax;if(x<left||x>left+thumb)SetColumnScroll((x-scrollTrack.X-thumb/2)/scrollDragSpan*columnScrollMax);scrollDragStart=x;scrollDragOffset=columnScroll;scrollDragging=true;return true;}
public void DragColumnScroll(double x){if(scrollDragging)SetColumnScroll(scrollDragOffset+(x-scrollDragStart)/scrollDragSpan*columnScrollMax);}
bool ColumnResizeHover(double x,double y){return !columnHeader.IsEmpty&&y>=columnHeader.Y&&y<=columnHeader.Bottom&&resizeSlots.Any(q=>Math.Abs(x-q.X-q.W)<=6);}
public void SetColumnScroll(double value){columnScroll=Math.Max(0,Math.Min(columnScrollMax,value));InvalidateVisual();}
void SetColumnVisible(int id,bool shown){if(id<=0||id>=6)return;if(shown)columnMask|=1<<id;else columnMask&=~(1<<id);EnsureVisibleSort();columnScroll=0;Offset=0;InvalidateVisual();}
void ResetColumns(){columnMask=DefaultColumnMask;Array.Clear(columnWidths,0,columnWidths.Length);columnScroll=0;EnsureVisibleSort();InvalidateVisual();}
bool ColumnHeaderContext(double x,double y){if(columnHeader.IsEmpty||!columnHeader.Contains(new Point(x,y)))return false;ColumnMenu(x,y);return true;}
void ColumnMenu(double x,double y){var items=new List<KeyValuePair<string,Action>>();items.Add(new KeyValuePair<string,Action>("✓ Имя (обязательно)",()=>{}));foreach(int id in columnOrder.Skip(1)){int c=id;items.Add(new KeyValuePair<string,Action>((ColumnVisible(c)?"✓ ":"    ")+columnNames[c],()=>{SetColumnVisible(c,!ColumnVisible(c));ColumnMenu(x,y);}));}
items.Add(new KeyValuePair<string,Action>("Сбросить столбцы и ширины",()=>{ResetColumns();ColumnMenu(x,y);}));items.Add(new KeyValuePair<string,Action>("Закрыть",()=>{}));ShowMenu("Столбцы списка",items,new Point(origin+x*sw,y*sh));if(menuButtons.Count>0)menuButtons[0].IsEnabled=false;}
void WriteColumnSettings(BinaryWriter w){w.Write((byte)0xC4);w.Write(columnMask);foreach(double width in columnWidths)w.Write(width);}
bool ReadColumnSettings(BinaryReader r){if(r.BaseStream.Length-r.BaseStream.Position!=53||r.ReadByte()!=0xC4)return false;int mask=r.ReadInt32();if((mask&1)==0||(mask&~63)!=0)return false;var sizes=new double[6];for(int i=0;i<6;i++){double w=r.ReadDouble();if(Double.IsNaN(w)||Double.IsInfinity(w)||w!=0&&(w<columnMinimum[i]||w>900))return false;sizes[i]=w;}columnMask=mask;Array.Copy(sizes,columnWidths,6);return true;}
}}
