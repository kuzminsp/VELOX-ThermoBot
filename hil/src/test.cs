using System;
using System.IO;
class Test {
 static void Main(string[] a){
 int n=int.Parse(a[0]);using(var f=File.Create("/tmp/in"+n))using(var g=File.Create("/tmp/out"+n)){
 var b=new Brain(n);var r=new Random(712);for(int i=0;i<=2000;i++){var p=Run.Packet(i,r.Next(1024),r.Next(1024),r.Next(65536),r.Next(65536));var q=b.Process(p);
 f.Write(p,0,16);g.Write(q,0,16);if(i%10==1){f.Write(p,0,16);g.Write(q,0,16);p[9]^=2;f.Write(p,0,16);}
 }}
 for(int j=0;j<12;j++)using(var x=new Run()){x.Start(101+j,n,null,j%2>0,j%3>0,j%4==0?16:100,j>=10,false);while(!x.Done)x.Tick();if(x.brain.step>733||x.w.Seconds<=0||x.b.Health<0||x.b.Energy<0||(j>=10&&x.w.TravelMm!=0))throw new Exception();}
 Console.WriteLine("OK "+n);
 }}
