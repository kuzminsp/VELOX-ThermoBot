// SPDX-License-Identifier: MIT OR Apache-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
class Evolution {
 const int Pop=20;
 static int lineId=1;
 static bool locked;
 static byte[] founder;
 static byte[] Full(byte[] raw){
  byte[] data=new byte[raw.Length+8];Array.Copy(raw,data,raw.Length);
  for(int j=0;j<6;j++)data[raw.Length+j]=2;
  data[raw.Length+6]=187;data[raw.Length+7]=(byte)n;return data;
 }
 static string Extra(byte[] a){int x=a[a.Length-2]-125;return (x%5)+","+(x/5%5)+","+(x/25);}
 static string Traits(byte[] data){return String.Join(",",data.Skip(data.Length-8).Take(6).Select(v=>v.ToString()).ToArray());}
 static string ID(int g,int i){return g==0?(n==8?"Genesis-02":"zero"):"L"+lineId+"-G"+g.ToString("D3")+"-"+i.ToString("D2");}
 static string GeneChanges(byte[] a,byte[] b){
  var changes=new List<string>();string[] names={"explore","learning","memory","discount","motor","thermal"};
  for(int i=0;i<6;i++){int j=a.Length-8+i;if(a[j]!=b[j])changes.Add(names[i]+":"+a[j]+">"+b[j]);}
  if(Extra(a)!=Extra(b))changes.Add("ERW "+Extra(a).Replace(",","")+">"+Extra(b).Replace(",",""));return String.Join(" | ",changes.ToArray());
 }

 static int n,generations,tests;
 static string device,root;
 static string header="phase,index,member,parent,mutations,seed,charge,dynamic,arm,device,seconds,body_comfort_s,travel_mm,energy,health,end,steps,score,start_crc,end_crc,explore,learning,memory,discount,motor,thermal,economy,risk,wake,sleep_s,charged_pct";
 static string[] arms={"evolved","zero","random","still","founder","reset_genes"};
 class Life{public string row;public double score;public int id;public byte[] genome;}
 static byte[] Mutate(byte[] source,int key,out int count){
  var data=(byte[])source.Clone();var rng=new Random(key);count=0;
  for(int i=0;i<data.Length-8;i+=2)if(rng.Next(100)<5){
    int w=(short)Brain.Get(data,i),d=rng.Next(1,33)*(rng.Next(2)==0?-1:1);
    int v=Math.Max(-512,Math.Min(512,w+d));if(v!=w)count++;Brain.Put(data,i,v);
  }
  if(!locked)for(int j=data.Length-8;j<data.Length-2;j++)if(rng.Next(100)<20){
    int v=data[j];data[j]=(byte)(v==0?1:v==4?3:v+(rng.Next(2)==0?-1:1));
  }
  if(!locked)for(int m=1;m<=25;m*=5)if(rng.Next(100)<20){
   int k=data.Length-2,v=(data[k]-125)/m%5;
   data[k]=(byte)(data[k]+m*(v==0?1:v==4?-1:rng.Next(2)==0?-1:1));
  }
  return data;
 }
 static string Hash(byte[] data){return Brain.CRC(data,data.Length).ToString("X4");}
 static Life Play(string phase,int index,int member,int parent,int edits,int seed,int scenario,int arm,byte[] init){
  bool moving=scenario%4>=2;int charge=scenario%2==0?16:100;
  string dev=arm==0&&phase!="select"&&phase!="probe"?device:"PC";
  using(var x=new Run()){
   x.Start(seed,n,dev=="PC"?null:dev,moving,true,charge,arm==3,false);
   if(arm==2)x.randomControl=new Random(seed^0x452817);
   if(arm==0||arm>=4)x.LoadWeights(init);
   while(!x.Done)x.Tick();
   byte[] result=x.Export();
   double score=x.w.Seconds+2*x.b.BodyComfort;
   string row=String.Join(",",new object[]{phase,index,member,parent,edits,seed,charge,moving?1:0,arms[arm],dev,
    x.w.Seconds.ToString("F6"),x.b.BodyComfort.ToString("F6"),x.w.TravelMm.ToString("F2"),x.b.Energy.ToString("F4"),x.b.Health.ToString("F4"),
    x.b.Health<=0?"health":x.b.Energy<=0?"battery":"limit",x.brain.step,score.ToString("R"),arm==2||arm==3?"-":Hash(init),arm==2||arm==3?"-":Hash(result),Traits(init),Extra(init),x.b.Slept.ToString("F3"),x.b.Gain.ToString("F3")});
   return new Life{row=row,score=score,id=member,genome=result};
  }
 }
 static Life Saved(string dir,string key,Func<Life> play){
  string record=Path.Combine(dir,key+".csv"),bin=Path.Combine(dir,key+".bin");
  if(File.Exists(record)){
   var line=File.ReadAllText(record);var a=line.Split(new char[]{','},StringSplitOptions.None);var b=File.ReadAllBytes(bin);
   if(b.Length!=32*(n+1)+8||Hash(b)!=a[19])throw new IOException("Bad checkpoint "+bin);
   return new Life{row=line,id=int.Parse(a[2]),score=double.Parse(a[17]),genome=b};
  }
  Life v=play();File.WriteAllBytes(bin,v.genome);File.WriteAllText(record+".tmp",v.row);File.Move(record+".tmp",record);
  return v;
 }
 static void Go(){
  byte[] zero=Full(new byte[32*(n+1)]);
  Life[] parents=null;
  var tree=new Dictionary<string,string>();var rows=new Dictionary<string,string>();
  string columns="id,parent_id,weight_mutations,gene_changes,explore,learning,memory,discount,motor,thermal,world,score,initial_crc,final_crc,economy,risk,wake";
  using(var lineage=new StreamWriter(Path.Combine(root,"lineage.csv")))
  using(var train=new StreamWriter(Path.Combine(root,"train.csv")))
  using(var progress=new StreamWriter(Path.Combine(root,"generations.csv"))){
   lineage.AutoFlush=true;lineage.WriteLine(columns);
   train.AutoFlush=progress.AutoFlush=true;train.WriteLine(header);
   progress.WriteLine("generation,seed,mean_pair_score,best_pair_score,zero_score,random_score,still_score,parents");
   for(int g=1;g<=generations;g++){
    int seed=1100001+g*3571;
    string dir=Path.Combine(root,"G"+g.ToString("D3"));Directory.CreateDirectory(dir);
    var lives=new List<Life>();
    for(int i=0;i<Pop;i++){
     int rank=i%4;int parent=g==1?0:parents[rank].id,edits=0;
     byte[] data=g==1?founder:parents[rank].genome;
     var ancestor=data;
     if((g==1&&i!=0)||i>=4)data=Mutate(data,123001+lineId*100000+g*100+i,out edits);
     int id=i+1;
     Life v=Saved(dir,"life"+id.ToString("D2"),()=>Play("train",g,id,parent,edits,seed,g-1,0,data));
     string node=ID(g,id);tree[node]=ID(g-1,parent);
     if(v.row.Split(new char[]{','})[18]!=Hash(data))throw new IOException("Lineage mismatch "+node);
     rows[node]=String.Join(",",new object[]{node,tree[node],edits,GeneChanges(ancestor,data),Traits(data),seed,v.score.ToString("R"),Hash(data),Hash(v.genome),Extra(data)});
     lineage.WriteLine(rows[node]);
     train.WriteLine(v.row);lives.Add(v);
     Console.WriteLine("G{0:D2}/{1}  {2:D2}/20  world {3}  score {4:F2}  {5}",g,generations,id,seed,v.score,Hash(v.genome));
    }
    // Evaluate learned weights in a second climate. Discard probe learning.
    foreach(var candidate in lives){
      var probe=Play("probe",g,candidate.id,0,0,3400001+g*3571,(g-1)^3,0,candidate.genome);
      train.WriteLine(probe.row); candidate.score=(candidate.score+probe.score)/2;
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
     Life v=Play("select",j+1,parents[i].id,0,0,2300001+7919*j,j,0,parents[i].genome);sum+=v.score;select.WriteLine(v.row);
    }
    if(sum>best){best=sum;champion=i;}
   }
  }
  Life winner=parents[champion];
  var path=new List<string>();string current=ID(generations,winner.id);
  while(tree.ContainsKey(current)){path.Add(rows[current]);current=tree[current];}
  path.Add(columns);path.Reverse();File.WriteAllLines(Path.Combine(root,"ancestry.csv"),path.ToArray());
  Evaluate(winner);
 }
 static void Evaluate(Life winner){
  byte[] zero=Full(new byte[32*(n+1)]);
  File.WriteAllBytes(Path.Combine(root,"champion.v15"),winner.genome);
  var reset=Full(winner.genome.Take(winner.genome.Length-8).ToArray());
  string testdir=Path.Combine(root,"holdout");Directory.CreateDirectory(testdir);
  var metrics=new List<string[]>();var lines=new List<string>();
  lines.Add("Traits E,L,M,D,V,T: "+Traits(winner.genome)+" / economy,risk,wake "+Extra(winner.genome));
  lines.Add("Final parent "+winner.id+" / CRC "+Hash(winner.genome)+" / "+device+" / test worlds "+tests);
  using(var report=new StreamWriter(Path.Combine(root,"test.csv"))){
   report.AutoFlush=true;report.WriteLine(header);
   for(int j=0;j<tests;j++){
    for(int a=0;a<arms.Length;a++){
     Func<Life> play=()=>Play("test",j+1,0,a==0?winner.id:0,0,5100001+7919*j,j,a,a==0?winner.genome:a==4?founder:a==5?reset:zero);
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
   bool original=args.Length>1&&args[1]=="founder";bool demo=original||args.Length>1&&args[1]=="demo";if(demo)args=new[]{device,"8","50","40"};
   n=args.Length>1?int.Parse(args[1]):8;generations=args.Length>2?int.Parse(args[2]):50;tests=args.Length>3?int.Parse(args[3]):40;
   if((n!=8&&n!=4&&n!=16)||generations<1||generations>500||tests<1||tests>1000)throw new Exception("Invalid size/count");
   string line=Environment.GetEnvironmentVariable("VELOX_LINE");
   if(!String.IsNullOrEmpty(line))lineId=int.Parse(line);
   if(lineId<1||lineId>9999)throw new Exception("Line range 1..9999");
   locked=Environment.GetEnvironmentVariable("VELOX_FIXED")=="1";
   byte[] raw=n==8?File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Genesis-02","56EC.v14")):new byte[32*(n+1)];
   if(n==8&&(raw.Length!=296||Hash(raw)!="56EC"))throw new IOException("Genesis-02 invalid");
   founder=n==8?raw:Full(raw);founder[founder.Length-2]=187;
   string name=(original?"Founder15-":demo?"Demo15-":"Evo15-")+"L"+lineId+(locked?"-fixed-":"-")+device.Replace('/','_')+"-"+n+"-"+generations+"-"+tests;
   string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VeloxHIL","Evolution");
   root=args.Length==5?Path.GetFullPath(args[4]):Path.Combine(home,name+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
   string cfg=Path.Combine(root,"config.txt");
   if(args.Length==5&&(!File.Exists(cfg)||File.ReadAllText(cfg)!=name))throw new Exception("Resume settings mismatch");
   if(args.Length!=5){Directory.CreateDirectory(root);File.WriteAllText(cfg,name);}
   Console.WriteLine(root);
   using(var mutex=new FileStream(Path.Combine(root,"run.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)){
    if(File.Exists(Path.Combine(root,"summary.txt")))throw new Exception("Already complete.");
    if(original)Evaluate(new Life{id=0,genome=founder});else if(demo){
     byte[] data=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PC_demo","champion.v15"));
     if(data.Length!=296||Hash(data)!=File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PC_demo","crc.txt")).Trim())throw new IOException("Demo genome missing or changed");
     Evaluate(new Life{id=int.Parse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PC_demo","member.txt"))),genome=data});
    }else Go();
   }Console.WriteLine(root);return 0;
  }catch(Exception e){Console.Error.WriteLine(e.Message);if(root!=null)Console.Error.WriteLine("Folder: "+root);return 1;}
 }
}
