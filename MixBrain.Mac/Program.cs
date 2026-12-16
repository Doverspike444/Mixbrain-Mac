using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Microsoft.Data.Sqlite;
using System.Text.RegularExpressions;

namespace MixBrain.Mac;
internal static class Program {
 [STAThread] public static void Main(string[] args) => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
}
public sealed class App : Application {
 public override void OnFrameworkInitializationCompleted() { if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.MainWindow = new MainWindow(); base.OnFrameworkInitializationCompleted(); }
}
public record Track(string Artist,string Title,string Path,double Bpm,string Key,int Plays,string Id);
public sealed class MainWindow : Window {
 readonly List<Track> tracks = new(); readonly Dictionary<string,Dictionary<string,int>> transitions = new();
 readonly TextBox notes = new() { AcceptsReturn=true, TextWrapping=TextWrapping.Wrap, Height=170, Watermark="Artist - Title (one per line)",FontSize=15 };
 readonly StackPanel results = new() { Spacing=5 }; readonly TextBlock status = new() { Text="Choose a Serato master.sqlite or compatible history database. Read-only scan." };
 readonly TextBox search = new() { Watermark="Search artist or song title" }; double zoom=15;
 static readonly IBrush Cyan = new SolidColorBrush(Color.Parse("#00CDEB"));
 public MainWindow() {
  Title="MixBrain | macOS DJ Test Alpha"; Width=960;Height=750; Background=new SolidColorBrush(Color.Parse("#10151D"));Foreground=Brushes.White;
  var root=new StackPanel { Margin=new Thickness(22),Spacing=12 };
  root.Children.Add(new TextBlock { Text="MIXBRAIN  •  MAC TEST ALPHA",FontSize=26,FontWeight=FontWeight.Bold,Foreground=Cyan });
  var row=new StackPanel { Orientation=Orientation.Horizontal,Spacing=8 };
  Button scan=Btn("Open Serato SQLite…",async()=>await OpenDb()); Button auto=Btn("Find default database",async()=>await AutoDb());
  row.Children.Add(scan);row.Children.Add(auto);root.Children.Add(row);root.Children.Add(status);
  root.Children.Add(new TextBlock { Text="Search / recommendations",FontSize=18,Foreground=Cyan });root.Children.Add(search);
  root.Children.Add(Btn("Search",()=>{ ShowMatches(search.Text??"");return Task.CompletedTask; }));
  var nrow=new StackPanel { Orientation=Orientation.Horizontal,Spacing=8 };
  nrow.Children.Add(new TextBlock { Text="NOTEPAD → PLAYLIST",FontSize=18,Foreground=Cyan,VerticalAlignment=VerticalAlignment.Center });
  nrow.Children.Add(Btn("🔍 −",()=>{zoom=Math.Max(10,zoom-1);notes.FontSize=zoom;UpdateResultFonts();return Task.CompletedTask;}));
  nrow.Children.Add(Btn("🔍 +",()=>{zoom=Math.Min(30,zoom+1);notes.FontSize=zoom;UpdateResultFonts();return Task.CompletedTask;}));
  root.Children.Add(nrow);root.Children.Add(notes);
  root.Children.Add(Btn("To Playlist",()=>{ConvertPlaylist();return Task.CompletedTask;}));
  root.Children.Add(new TextBlock { Text="Results (red = missing local audio or unmatched)",Foreground=Cyan });root.Children.Add(results);
  root.Children.Add(new TextBlock { Text="Diagnostic alpha: does not modify Serato. No .mixbrain graph import/export or drag-to-Serato yet.",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Orange });
  Content=new ScrollViewer { Content=root };
 }
 Button Btn(string label,Func<Task> action) { var b=new Button { Content=label };b.Click+=async(_,_)=>{try{await action();}catch(Exception ex){status.Text="Error: "+ex.Message;}};return b; }
 void UpdateResultFonts(){foreach(var t in results.Children.OfType<TextBlock>())t.FontSize=zoom;}
 async Task AutoDb(){var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);string[] paths={System.IO.Path.Combine(home,"Music","_Serato_","Library","master.sqlite"),System.IO.Path.Combine(home,"Music","_Serato_","master.sqlite")};var p=paths.FirstOrDefault(File.Exists);if(p is null){status.Text="Default master.sqlite not found. Use Open Serato SQLite to select it manually.";return;}await Load(p);}
 async Task OpenDb(){var files=await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title="Select Serato SQLite database",AllowMultiple=false,FileTypeFilter=new[]{new FilePickerFileType("SQLite databases"){Patterns=new[]{"*.sqlite","*.db","*.mixbrain"}}}});if(files.Count==0)return;var p=files[0].TryGetLocalPath();if(p is null)throw new Exception("Select a local file.");await Load(p);}
 async Task Load(string path){status.Text="Reading database (read-only)…";var loaded=await Task.Run(()=>ReadSerato(path));tracks.Clear();tracks.AddRange(loaded.Item1);transitions.Clear();foreach(var (k,v) in loaded.Item2)transitions[k]=v;status.Text=$"Loaded {tracks.Count} tracks, {transitions.Count} transition sources from {System.IO.Path.GetFileName(path)}. Audio paths must exist locally to appear available.";}
 static string Norm(string? s)=>Regex.Replace(Regex.Replace((s??"").ToLowerInvariant(),@"[^\w\s]"," "),@"\s+"," ").Trim();
 static string Id(string a,string t)=>Norm(a)+"||"+Norm(t);
 static (List<Track>,Dictionary<string,Dictionary<string,int>>) ReadSerato(string path){
  var cs=new SqliteConnectionStringBuilder{DataSource=path,Mode=SqliteOpenMode.ReadOnly,Cache=SqliteCacheMode.Private}.ToString();using var db=new SqliteConnection(cs);db.Open();
  var tables=new HashSet<string>(StringComparer.OrdinalIgnoreCase);using(var c=db.CreateCommand()){c.CommandText="SELECT name FROM sqlite_master WHERE type='table'";using var r=c.ExecuteReader();while(r.Read())tables.Add(r.GetString(0));}
  string? asset=tables.Contains("asset")?"asset":tables.Contains("track")?"track":null;if(asset==null)throw new Exception("No asset/track table found. This alpha expects a Serato SQLite database, not a .mixbrain cache.");
  HashSet<string> Cols(string table){var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);using var c=db.CreateCommand();c.CommandText=$"PRAGMA table_info(\"{table}\")";using var r=c.ExecuteReader();while(r.Read())set.Add(r.GetString(1));return set;}
  string Pick(HashSet<string> cols,params string[] names)=>names.FirstOrDefault(cols.Contains)??"";
  string Expr(string name)=>name.Length==0?"''":$"\"{name}\"";
  var ac=Cols(asset);var aId=Pick(ac,"id","asset_id","track_id");var aArt=Pick(ac,"artist","artist_name");var aTitle=Pick(ac,"name","title","song");var aPath=Pick(ac,"portable_id","path","file_path","uri");var aBpm=Pick(ac,"bpm","tempo");var aKey=Pick(ac,"key","musical_key","key_text");
  var dict=new Dictionary<string,Track>();using(var c=db.CreateCommand()){c.CommandText=$"SELECT {Expr(aId)},{Expr(aArt)},{Expr(aTitle)},{Expr(aPath)},{Expr(aBpm)},{Expr(aKey)} FROM \"{asset}\"";using var r=c.ExecuteReader();while(r.Read()){string S(int i)=>r.IsDBNull(i)?"":Convert.ToString(r.GetValue(i))??"";double.TryParse(S(4),System.Globalization.NumberStyles.Any,System.Globalization.CultureInfo.InvariantCulture,out double bpm);string artist=S(1),title=S(2);if(string.IsNullOrWhiteSpace(title))continue;string raw=S(3);string resolved=Resolve(raw);dict[S(0)]=new Track(artist,title,resolved,bpm,S(5),0,Id(artist,title));}}
  var links=new Dictionary<string,Dictionary<string,int>>();if(tables.Contains("history_entry")){var hc=Cols("history_entry");var hAsset=Pick(hc,"asset_id","track_id","media_id");var hSession=Pick(hc,"session_id","history_session_id","session");var hStart=Pick(hc,"start_time","started_at","start","played_at","timestamp","created_at","id");var hPlayed=Pick(hc,"played","is_played","counted_as_played");if(hAsset.Length>0){using var c=db.CreateCommand();c.CommandText=$"SELECT {Expr(hAsset)},{(hSession.Length>0?Expr(hSession):"'1'")},{(hPlayed.Length>0?Expr(hPlayed):"'1'")} FROM history_entry ORDER BY 2, {(hStart.Length>0?Expr(hStart):"rowid")}, rowid";using var r=c.ExecuteReader();string prevSession="",prevId="";while(r.Read()){string assetId=r.IsDBNull(0)?"":Convert.ToString(r.GetValue(0))??"";string ses=r.IsDBNull(1)?"":Convert.ToString(r.GetValue(1))??"";string played=r.IsDBNull(2)?"":Convert.ToString(r.GetValue(2))??"";if(played=="0"||played.Equals("false",StringComparison.OrdinalIgnoreCase)||!dict.TryGetValue(assetId,out var t))continue;dict[assetId]=t with{Plays=t.Plays+1};if(ses==prevSession&&prevId!=t.Id&&prevId.Length>0){if(!links.TryGetValue(prevId,out var next))links[prevId]=next=new();next[t.Id]=next.GetValueOrDefault(t.Id)+1;}prevSession=ses;prevId=t.Id;}}}}
  return(dict.Values.GroupBy(t=>t.Id).Select(g=>(g.OrderByDescending(x=>File.Exists(x.Path)).ThenByDescending(x=>x.Plays).First()) with { Plays = g.Sum(x=>x.Plays) }).ToList(),links);
 }
 static string Resolve(string raw){if(raw.StartsWith("file://",StringComparison.OrdinalIgnoreCase)&&Uri.TryCreate(raw,UriKind.Absolute,out var u))raw=u.LocalPath;raw=raw.Replace('\\','/');return raw.StartsWith('/')?raw:"";}
 List<Track> Match(string line){string q=Norm(line);if(q.Length==0)return new();var bits=Regex.Split(line,@"\s+[-–—]\s+",RegexOptions.None);string a=bits.Length>1?Norm(bits[0]):"",t=bits.Length>1?Norm(string.Join(" - ",bits.Skip(1))):"";
 return tracks.Select(x=>{string xa=Norm(x.Artist),xt=Norm(x.Title);int score=(a.Length>0&&xa==a&&xt==t)?100:(xt==q||xa+" "+xt==q)?95:(a.Length>0&&xa.Contains(a)&&xt.Contains(t))?85:(xa+" "+xt).Contains(q)?65:0;return(x,score);}).Where(v=>v.score>0).OrderByDescending(v=>v.score).ThenByDescending(v=>File.Exists(v.x.Path)).ThenByDescending(v=>v.x.Plays).Take(8).Select(v=>v.x).ToList();}
 void AddLine(string s,bool missing){results.Children.Add(new TextBlock{Text=s,FontSize=zoom,TextWrapping=TextWrapping.Wrap,Foreground=missing?Brushes.IndianRed:Brushes.White});}
 void ConvertPlaylist(){results.Children.Clear();var lines=(notes.Text??"").Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);foreach(var line in lines){var matches=Match(line);var valid=matches.FirstOrDefault(t=>File.Exists(t.Path));var pick=valid??matches.FirstOrDefault();AddLine(pick==null?$"✗ {line}  [not found]":$"{(valid==null?"✗":"✓")} {pick.Artist} - {pick.Title}"+(valid==null?"  [audio file missing]":""),valid==null);}status.Text=$"Playlist: {lines.Length} lines, {results.Children.OfType<TextBlock>().Count(x=>x.Foreground==Brushes.IndianRed)} missing/unmatched.";}
 void ShowMatches(string query){results.Children.Clear();var found=Match(query);foreach(var t in found){AddLine($"{t.Artist} - {t.Title}  | {t.Bpm:0.#} BPM | {t.Key} | {t.Plays} plays"+(File.Exists(t.Path)?"":" [missing audio]"),!File.Exists(t.Path));if(transitions.TryGetValue(t.Id,out var next)){foreach(var suggestion in next.OrderByDescending(x=>x.Value).Take(5)){var n=tracks.FirstOrDefault(x=>x.Id==suggestion.Key);if(n!=null)AddLine($"   ↳ {n.Artist} - {n.Title} ({suggestion.Value} transitions)",!File.Exists(n.Path));}}}status.Text=$"{found.Count} matching tracks.";}
}
