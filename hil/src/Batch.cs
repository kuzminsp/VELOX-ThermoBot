using System;
using System.IO;
using System.Globalization;
class Batch {
 static int Main(string[] args){
  try{
   if(args.Length<1||args.Length>4)throw new Exception("Series.exe PC|COM3 [8] [20] [101]");
   int n=args.Length>1?int.Parse(args[1]):8,count=args.Length>2?int.Parse(args[2]):20,id=args.Length>3?int.Parse(args[3]):101;
   if((n!=4&&n!=8&&n!=16)||count<1||count>1000||id<1||id>9999999)throw new Exception("Invalid arguments");
   string com=args[0].ToUpperInvariant()=="PC"?null:args[0];
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VeloxHIL","Runs");
   Directory.CreateDirectory(root);string path=Path.Combine(root,"series-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".csv");
   Console.WriteLine(path);
   using(var f=new StreamWriter(path)){
    f.WriteLine("seed,mode,neurons,initial_energy,dynamic,seconds,comfort_body_s,travel_mm,energy,health,end,steps,weight_crc");
    for(int i=0;i<count;i++)for(int arm=0;arm<2;arm++)using(var x=new Run()){
     int energy=i%2==0?16:100;bool moving=i%4>=2;
     x.Start(id+i,n,arm==0?com:null,moving,true,energy,arm==1,false);
     while(!x.Done)x.Tick();
     string row=String.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5:F4},{6:F4},{7:F2},{8:F3},{9:F3},{10},{11},{12:X4}",x.seed,arm==0?(com??"PC"):"still",n,energy,moving,x.w.Seconds,x.b.BodyComfort,x.w.TravelMm,x.b.Energy,x.b.Health,x.b.Health==0?"health":x.b.Energy==0?"battery":"limit",x.brain.step,arm==1?0:x.brain.hash);
     Console.WriteLine(row);f.WriteLine(row);f.Flush();
    }
   }
   return 0;
  }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
 }
}
