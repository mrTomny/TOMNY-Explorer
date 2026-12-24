using System;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Input;using System.Windows.Media;using System.Windows.Controls;using System.Windows.Markup;using System.Windows.Automation;
namespace Razmer{partial class Scene{
public Border Overlay;List<Button> menuButtons=new List<Button>();int menuIndex;static readonly string buttonX="<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border Name='edge' Padding='12,7' Background='#102032' BorderBrush='#183647' BorderThickness='1' CornerRadius='5'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Left'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='edge' Property='Background' Value='#183E50'/><Setter TargetName='edge' Property='BorderBrush' Value='#4DDCED'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='#BE86ED'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
public void CloseMenu(){if(Overlay==null)return;var m=Overlay;Overlay=null;Host.Children.Remove(m);menuButtons.Clear();Focus();}
public bool MenuKey(Key k){if(Overlay==null)return false;if(k==Key.Escape){CloseMenu();return true;}int d=k==Key.Up?-1:k==Key.Down||k==Key.Tab?1:0;if(d!=0&&menuButtons.Count>0){menuIndex=(menuButtons.Count+menuIndex+d)%menuButtons.Count;menuButtons[menuIndex].Focus();return true;}return false;}
void ShowMenu(string title,List<KeyValuePair<string,Action>> items,Point? position=null){if(Host==null)return;CloseMenu();var stack=new StackPanel();stack.Children.Add(new TextBlock{Text=title,Foreground=S("#91E4FF"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(10,4,0,9),FontSize=15});Overlay=new Border{Child=stack,Padding=new Thickness(8),CornerRadius=new CornerRadius(10),BorderBrush=L(18,"#BC80E3","#354D73","#29CBD6"),BorderThickness=new Thickness(1.3),Background=L(58,"#172338","#071521","#112738"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,Math.Max(28,192*sh),Math.Max(8,origin+14*sw),0),Width=Math.Min(365,Math.Max(264,328*sw)),MaxHeight=Math.Max(230,ActualHeight*.66)};var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Overlay.Child=null;scroll.Content=stack;Overlay.Child=scroll;var tpl=(ControlTemplate)XamlReader.Parse(buttonX);foreach(var item in items){var n=item;var btn=new Button{Content=n.Key,Template=tpl,Foreground=S("#EDF5FF"),FontSize=14,Margin=new Thickness(0,1,0,1),HorizontalContentAlignment=HorizontalAlignment.Left};AutomationProperties.SetName(btn,n.Key);btn.Click+=(o,e)=>{CloseMenu();n.Value();};btn.GotKeyboardFocus+=(o,e)=>{menuIndex=menuButtons.IndexOf(btn);};stack.Children.Add(btn);menuButtons.Add(btn);}if(position.HasValue){double height=Math.Min(Overlay.MaxHeight,56+items.Count*38),left=Math.Max(8,Math.Min(ActualWidth-Overlay.Width-8,position.Value.X)),top=Math.Max(8,Math.Min(ActualHeight-height-8,position.Value.Y));Overlay.HorizontalAlignment=HorizontalAlignment.Left;Overlay.Margin=new Thickness(left,top,0,0);}Host.Children.Add(Overlay);menuIndex=0;if(menuButtons.Count>0)menuButtons[0].Focus();}
public void CheckWithResult(Entry e){
if(e==null||e.Folder||e.Link||e.Unknown){Check(e);return;}
ShowMenu("Занятость файла",new List<KeyValuePair<string,Action>>{new KeyValuePair<string,Action>("Закрыть",()=>{})});
if(Overlay==null){Check(e);return;}var card=Overlay;var stack=(StackPanel)((ScrollViewer)card.Child).Content;
card.Width=Math.Min(470,Math.Max(290,ActualWidth*.55));
var file=new TextBlock{Text=e.Path,TextWrapping=TextWrapping.Wrap,Foreground=S("#B5CBDA"),FontSize=14,Margin=new Thickness(10,4,10,8)};
var status=new TextBlock{Text="Проверяется…",TextWrapping=TextWrapping.Wrap,Foreground=S("#91E4FF"),FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(10,4,10,8)};
var details=new TextBlock{Text="Проверяю доступ и сведения Windows о процессах.",TextWrapping=TextWrapping.Wrap,Foreground=S("#EDF5FF"),FontSize=14,Margin=new Thickness(10,2,10,10)};
stack.Children.Insert(1,file);stack.Children.Insert(2,status);stack.Children.Insert(3,details);
Check(e,r=>{if(Overlay!=card)return;if(r==null){status.Text="Не удалось проверить";details.Text="Результат не установлен.";return;}
switch(r.ReadStatus){
case ReadStatus.Readable:status.Text="Чтение доступно при проверке";status.Foreground=S("#80E7C3");break;
case ReadStatus.SharingConflict:status.Text="Занят: конфликт доступа";status.Foreground=S("#FFB27D");break;
case ReadStatus.Denied:status.Text="Доступ запрещён";status.Foreground=S("#FFB27D");break;
case ReadStatus.Missing:status.Text="Файл не найден";break;
case ReadStatus.Link:status.Text="Ссылка не проверялась";break;
default:status.Text="Не удалось проверить";break;}
if(r.Owners.Count>0)details.Text="Windows сообщил о процессах:\n"+String.Join("\n",r.Owners.Select(o=>(String.IsNullOrWhiteSpace(o.Name)?"Имя не установлено":o.Name)+"  ·  PID "+o.Pid));
else if(r.ReadStatus==ReadStatus.SharingConflict||r.RestartManagerError!=0)details.Text="Владельца установить не удалось.";
else if(r.ReadStatus==ReadStatus.Readable)details.Text="Windows не сообщил о процессах. Это состояние на момент проверки.";
else details.Text="Сведения о процессах не установлены.";
});
}
void RowMenu(Entry entry,double x,double y){
var v=new List<KeyValuePair<string,Action>>();Action<string,Action> add=(s,a)=>v.Add(new KeyValuePair<string,Action>(s,a));
if(entry!=null){string path=entry.Path;var drive=PC?drives.FirstOrDefault(d=>Same(d.Name,path)):null;
bool canOpen=!entry.Link&&!entry.Unknown&&(!PC||drive!=null&&drive.Ready);
Action select=()=>{Select(entry);};
if(canOpen){add("Открыть",()=>{select();OpenActive();});if(entry.Folder)add("Открыть в новой вкладке",()=>NewTab(path));}
add("Копировать путь",()=>{select();Copy();});add("Свойства",()=>{select();Properties();});
if(!PC&&!entry.Folder&&!entry.Link&&!entry.Unknown)add("Проверить занятость / PID",()=>CheckWithResult(entry));
}else{add(PC?"Обновить диски":"Обновить",()=>{if(PC)RefreshVolumes();else Open(Folder,false);});if(!PC)add(AnalyticsOpen?"Скрыть аналитику":"Показать аналитику",ToggleAnalytics);}
ShowMenu(entry==null?"Папка":entry.Name,v,new Point(origin+x*sw,y*sh));}
void CommandMenu(){var v=new List<KeyValuePair<string,Action>>();Action<string,Action> add=(s,a)=>v.Add(new KeyValuePair<string,Action>(s,a));add("Новая вкладка     Ctrl+T",()=>NewTab(Folder));if(Tabs.Count>1)add("Закрыть вкладку     Ctrl+W",CloseTab);add("Ввести адрес     Ctrl+L",()=>Input(true));add("Этот компьютер",()=>Open(Computer));add("Избранное",FavMenu);add("Свойства     Alt+Enter",Properties);if(Scanning)add("Остановить расчёт",Stop);if(!PC){add(FullOverview?"Вернуть компактный список":"Подробный обзор",()=>{FullOverview=!FullOverview;InvalidateVisual();});add(AnalyticsOpen?"Скрыть аналитику":"Показать аналитику",ToggleAnalytics);}if(Active()!=null&&!Active().Folder)add("Проверить занятость     Ctrl+I",()=>CheckWithResult(Active()));add("Изменить плотность",()=>{Compact=!Compact;InvalidateVisual();});ShowMenu("Команды проводника",v);}
void FavMenu(){var v=new List<KeyValuePair<string,Action>>();v.Add(new KeyValuePair<string,Action>(Fav.Any(f=>Same(f,Folder))?"Убрать текущую папку":"Добавить текущую папку",Favorite));foreach(string f in Fav){string dest=f;v.Add(new KeyValuePair<string,Action>(dest,()=>Open(dest)));}ShowMenu("Избранное",v);}
public void RenderHost(string file){var d=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Host.ActualWidth,(int)Host.ActualHeight,96,96,PixelFormats.Pbgra32);Host.UpdateLayout();d.Render(Host);var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(d));using(var o=System.IO.File.Create(file))enc.Save(o);}
}}
