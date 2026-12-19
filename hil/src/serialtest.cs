using System;
class SerialCheck{static void Main(string[] a){
 using(var r=new Run()){r.Start(101,8,a[0],true,true,100,false,false);while(!r.Done)r.Tick();Console.WriteLine("OK steps="+r.brain.step+" CRC="+r.brain.hash);}
}}
