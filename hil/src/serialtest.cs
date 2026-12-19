using System;
class SerialCheck{static void Main(string[] a){
 int n=int.Parse(a[1]);byte[] weights=new byte[32*(n+1)];
 for(int i=0;i<weights.Length;i+=2)Brain.Put(weights,i,(i*127)%1025-512);
 for(int j=0;j<2;j++)using(var r=new Run()){
  r.Start(101+j,n,a[0],true,true,100,false,false);
  Array.Resize(ref weights,32*(n+1)+8);
  for(int i=0;i<6;i++)weights[weights.Length-8+i]=(byte)((i+j*2)%5);
  weights[weights.Length-2]=187;weights[weights.Length-1]=(byte)n;
  r.LoadWeights(weights);weights=r.Export();
  while(!r.Done)r.Tick();
  weights=r.Export();
  Console.WriteLine("OK N="+n+" steps="+r.brain.step+" CRC="+r.brain.hash);
 }
}}
