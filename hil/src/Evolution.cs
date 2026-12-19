// SPDX-License-Identifier: MIT OR Apache-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
class Evolution {
 const int Pop=20;
 static int n,generations,tests;
 static string device,root;
 static string header="phase,index,member,parent,mutations,seed,charge,dynamic,arm,device,seconds,body_comfort_s,travel_mm,energy,health,end,steps,score,start_crc,end_crc";
 static string[] arms={"evolved","zero","random","still"};
 class Life{public string row;public double score;public int id;public byte[] genome;}
 static byte[] Mutate(byte[] source,int key,out int count){
  var data=(byte[])source.Clone();var rng=new Random(key);count=0;
  for(int i=0;i<data.Length;i+=2)if(rng.Next(100)<5){
    int w=(short)Brain.Get(data,i),d=rng.Next(1,33)*(rng.Next(2)==0?-1:1);
    int v=Math.Max(-512,Math.Min(512,w+d));if(v!=w)count++;Brain.Put(data,i,v);
  }return data;
 }
 static string Hash(byte[] data){return Brain.CRC(data,data.Length).ToString("X4");}
 static Life Play(string phase,int index,int member,int parent,int edits,int seed,int scenario,int arm,byte[] init){
  bool moving=scenario%4>=2;int charge=scenario%2==0?16:100;
  string dev=arm==0&&phase!="select"?device:"PC";
  using(var x=new Run()){
   x.Start(seed,n,dev=="PC"?null:dev,moving,true,charge,arm==3,false);
   if(arm==2)x.randomControl=new Random(seed^0x452817);
   if(arm==0)x.LoadWeights(init);
   while(!x.Done)x.Tick();
   byte[] result=arm==0?x.Export():x.brain.Bytes();
   double score=x.w.Seconds+2*x.b.BodyComfort;
   string row=String.Join(",",new object[]{phase,index,member,parent,edits,seed,charge,moving?1:0,arms[arm],dev,
    x.w.Seconds.ToString("F6"),x.b.BodyComfort.ToString("F6"),x.w.TravelMm.ToString("F2"),x.b.Energy.ToString("F4"),x.b.Health.ToString("F4"),
    x.b.Health<=0?"health":x.b.Energy<=0?"battery":"limit",x.brain.step,score.ToString("R"),arm<2?Hash(init):"-",arm<2?Hash(result):"-"});
   return new Life{row=row,score=score,id=member,genome=result};
  }
 }
 static Life Saved(string dir,string key,Func<Life> play){
  string record=Path.Combine(dir,key+".csv"),bin=Path.Combine(dir,key+".bin");
  if(File.Exists(record)){
   var line=File.ReadAllText(record);var a=line.Split(new char[]{','},StringSplitOptions.None);var b=File.ReadAllBytes(bin);
   if(b.Length!=32*(n+1)||Hash(b)!=a[19])throw new IOException("Bad checkpoint "+bin);
   return new Life{row=line,id=int.Parse(a[2]),score=double.Parse(a[17]),genome=b};
  }
  Life v=play();File.WriteAllBytes(bin,v.genome);File.WriteAllText(record+".tmp",v.row);File.Move(record+".tmp",record);
  return v;
 }
 static void Go(){
  byte[] zero=new byte[32*(n+1)];
  Life[] parents=null;
  using(var train=new StreamWriter(Path.Combine(root,"train.csv")))
  using(var progress=new StreamWriter(Path.Combine(root,"generations.csv"))){
   train.AutoFlush=progress.AutoFlush=true;train.WriteLine(header);
   progress.WriteLine("generation,seed,mean_score,best_score,zero_score,random_score,still_score,parents");
   for(int g=1;g<=generations;g++){
    int seed=410000+g*7919;
    string dir=Path.Combine(root,"G"+g.ToString("D3"));Directory.CreateDirectory(dir);
    var lives=new List<Life>();
    for(int i=0;i<Pop;i++){
     int rank=i%4;int parent=g==1?0:parents[rank].id,edits=0;
     byte[] data=g==1?zero:parents[rank].genome;
     if(g==1||i>=4)data=Mutate(data,123001+g*100+i,out edits);
     int id=i+1;
     Life v=Saved(dir,"life"+id.ToString("D2"),()=>Play("train",g,id,parent,edits,seed,g-1,0,data));
     train.WriteLine(v.row);lives.Add(v);
     Console.WriteLine("G{0:D2}/{1}  {2:D2}/20  world {3}  score {4:F2}  {5}",g,generations,id,seed,v.score,Hash(v.genome));
    }
    parents=lives.OrderByDescending(v=>v.score).ThenBy(v=>v.id).Take(4).ToArray();
    var baseline=new double[4];
    for(int a=1;a<=3;a++){var ctrl=Play("train",g,0,0,0,seed,g-1,a,zero);train.WriteLine(ctrl.row);baseline[a]=ctrl.score;}
    progress.WriteLine("{0},{1},{2:F4},{3:F4},{4:F4},{5:F4},{6:F4},{7}",g,seed,lives.Average(t=>t.score),parents[0].score,baseline[1],baseline[2],baseline[3],String.Join("/",parents.Select(t=>t.id.ToString()).ToArray()));
   }
  }
  int champion=0;double best=-1;
  using(var select=new StreamWriter(Path.Combine(root,"selection.csv"))){
   select.WriteLine(header);
   for(int i=0;i<4;i++){
    double sum=0;
    for(int j=0;j<8;j++){
     Life v=Play("select",j+1,parents[i].id,0,0,2000001+7919*j,j,0,parents[i].genome);sum+=v.score;select.WriteLine(v.row);
    }
    if(sum>best){best=sum;champion=i;}
   }
  }
  Life winner=parents[champion];
  Evaluate(winner);
 }
 static void Evaluate(Life winner){
  byte[] zero=new byte[32*(n+1)];
  File.WriteAllBytes(Path.Combine(root,"champion.bin"),winner.genome);
  string testdir=Path.Combine(root,"holdout");Directory.CreateDirectory(testdir);
  var metrics=new List<string[]>();var lines=new List<string>();
  lines.Add("Final parent "+winner.id+" / CRC "+Hash(winner.genome)+" / "+device+" / test worlds "+tests);
  using(var report=new StreamWriter(Path.Combine(root,"test.csv"))){
   report.AutoFlush=true;report.WriteLine(header);
   for(int j=0;j<tests;j++){
    for(int a=0;a<4;a++){
     Func<Life> play=()=>Play("test",j+1,0,a==0?winner.id:0,0,3000001+7919*j,j,a,a==0?winner.genome:zero);
     Life v=a==0?Saved(testdir,"test"+j.ToString("D3"),play):play();
     report.WriteLine(v.row);metrics.Add(v.row.Split(new char[]{','},StringSplitOptions.None));
    } Console.WriteLine("Test {0}/{1}",j+1,tests);
   }
  }
  foreach(string arm in arms){
   var rows=metrics.Where(x=>x[8]==arm).ToList();
   lines.Add(String.Format("{0}: mean seconds {1:F2}, body comfort {2:F2}, limit {3}/{4}, score {5:F2}",arm,rows.Average(x=>double.Parse(x[10])),rows.Average(x=>double.Parse(x[11])),rows.Count(x=>x[15]=="limit"),tests,rows.Average(x=>double.Parse(x[17]))));
  }
  File.WriteAllLines(Path.Combine(root,"summary.txt"),lines.ToArray());foreach(string line in lines)Console.WriteLine(line);
 }
 static int Main(string[] args){
  Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
  try{
   if(args.Length<1||args.Length>5)throw new Exception("Evolution.exe PC|COM4 [8] [50] [40] [resume-folder]");
   device=args[0].StartsWith("/")?args[0]:args[0].ToUpperInvariant();
   bool demo=args.Length>1&&args[1]=="demo";if(demo)args=new[]{device,"8","50","40"};
   n=args.Length>1?int.Parse(args[1]):8;generations=args.Length>2?int.Parse(args[2]):50;tests=args.Length>3?int.Parse(args[3]):40;
   if((n!=8&&n!=4&&n!=16)||generations<1||generations>500||tests<1||tests>1000)throw new Exception("Invalid size/count");
   string name=(demo?"Demo13-":"Evo13-")+device.Replace('/','_')+"-"+n+"-"+generations+"-"+tests;
   string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VeloxHIL","Evolution");
   root=args.Length==5?Path.GetFullPath(args[4]):Path.Combine(home,name+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
   string cfg=Path.Combine(root,"config.txt");
   if(args.Length==5&&(!File.Exists(cfg)||File.ReadAllText(cfg)!=name))throw new Exception("Resume settings mismatch");
   if(args.Length!=5){Directory.CreateDirectory(root);File.WriteAllText(cfg,name);}
   Console.WriteLine(root);
   using(var mutex=new FileStream(Path.Combine(root,"run.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
    if(File.Exists(Path.Combine(root,"summary.txt")))throw new Exception("Already complete.");
    if(demo){
     byte[] data=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PC_demo","champion.bin"));
     if(data.Length!=288||Hash(data)!="BB92")throw new IOException("Demo genome missing or changed");
     Evaluate(new Life{id=17,genome=data});
    }else Go();
   }Console.WriteLine(root);return 0;
  }catch(Exception e){Console.Error.WriteLine(e.Message);if(root!=null)Console.Error.WriteLine("Folder: "+root);return 1;}
 }
}
