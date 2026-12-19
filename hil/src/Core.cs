// SPDX-License-Identifier: MIT OR Apache-2.0
using System;
using System.IO;
using System.IO.Ports;
using System.Globalization;
using VeloxEmu;
class Brain {
 public byte[] genes={2,2,2,2,2,2,187,8};
 public int N,step,action,reward,hash;
 public int[,] weights;
 public int[] z;
 uint rng=0x12345678;
 int sleeping; int pt,pd,pe,ph;
 static readonly int[] signs={219,180,146,57,247,221,210,235,132,188,205,129,187,92,89,116};
 public Brain(int n){N=n;genes[7]=(byte)n;z=new int[n];weights=new int[16,n+1];}
 static int Clip(int a,int lo,int hi){return Math.Max(lo,Math.Min(hi,a));}
 static int Product(int w,int x){int a=Math.Abs(x);return Math.Sign(x)*(a>=96?w:a>=48?w/2:a>=24?w/4:a>=8?w/8:0);}
 int Q(int a,int[] f){int q=weights[a,N];for(int i=0;i<N;i++)q+=Product(weights[a,i],f[i]);return Clip(q,-2048,2048);}
 int Best(){int s=(int)((rng>>8)&15),b=s;for(int k=1;k<16;k++){int a=(s+k)&15;if(Q(a,z)>Q(b,z))b=a;}return b;}
 public static int CRC(byte[] p,int len){
  int c=65535;for(int j=0;j<len;j++){c^=p[j]<<8;for(int k=0;k<8;k++)c=((c<<1)^((c&32768)!=0?4129:0))&65535;}return c;
 }
 public static int Get(byte[] a,int i){return a[i]+256*a[i+1];}
 public static void Put(byte[] a,int i,int v){a[i]=(byte)v;a[i+1]=(byte)(v>>8);}
 public byte[] Bytes(){byte[] ar=new byte[32*(N+1)];int k=0;foreach(int w in weights){Put(ar,k,w);k+=2;}return ar;}
 public byte[] Process(byte[] p){
  int t=Get(p,6),d=Get(p,8),e=Get(p,10),h=Get(p,12);
  if(p[2]==1){
   int beacon=d>>10;d&=1023;int[] x={(t-512)/4,step==0?0:Clip((t-pt)*4,-127,127),(d-512)/4,step==0?0:Clip((d-pd)*2,-127,127),(e-32768)/256,(h-32768)/256,(action&3)*64-96,(action>>2)*64-96};
   x[1]=Clip(x[1]*(2+genes[5])/4,-127,127);
   rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;
   int[] old=z;z=new int[N];
   for(int i=0;i<N;i++){int s=0;for(int j=0;j<8;j++)s+=(signs[i]&(1<<j))!=0?x[j]:-x[j];z[i]=Clip(s/4+old[(i+N-1)%N]*genes[2]/4+old[i]*genes[2]/8,-127,127);}
   if(step>0){
    reward=Clip(2+(t>=471&&t<=511?12:0)+Clip((h-ph)/8,-96,24)-Math.Max(0,pe-e)/8-Math.Max(0,154-d)/16-(e==0?128:0),-256,64);
    int err=Clip(reward+(e==0?0:Q(Best(),z))*(12+genes[3])/16-Q(action,old),-256,256);
    int delta=err/(1<<(5-genes[1]));if(delta==0)delta=Math.Sign(err);
    for(int i=0;i<=N;i++)weights[action,i]=Clip(weights[action,i]+(i==N?delta:Product(delta,old[i])),-512,512);
   }
   action=(((rng>>16)&3)*2+((rng>>18)&1))>=genes[0]?Best():(int)(rng&15);int eco=genes[6]%5,risk=(genes[6]/5)%5,wake=(genes[6]-125)/25;
   int hunger=14000+eco*1800-risk*1400-e;
   int diff=t>491?t-491:491-t;
   int rest=(diff<=(sleeping!=0?21+wake*4:19) && hunger<8500)?1:0;
   if(beacon==4 && e<24000 && diff<100)rest=1;
   sleeping=rest;
   if(rest!=0)action=0;
   else if(hunger>0 && beacon>0 && beacon<4){
    if(d<45)action=12;
    else action=beacon==1?3:beacon==2?15:12;
   }
   step++;pt=t;pd=d;pe=e;ph=h;
  }
  byte[] r={90,165,p[2],15,0,0,(byte)(action|(sleeping<<7)|(genes[4]<<4)),(byte)N,0,0,0,0,0,0,0,0};
  Put(r,4,step);Put(r,8,reward);Put(r,10,Math.Max(0,step-1));hash=CRC(Bytes(),32*(N+1));Put(r,12,hash);Put(r,14,CRC(r,14));return r;
 }
}
class Run : IDisposable {
 public RobotWorld w=new RobotWorld();public Battery b=new Battery();public Brain brain;
 public double L,R;public int seed;public bool inert,still;
 SerialPort port;StreamWriter log;public string folder;
 public static byte[] Packet(int i,int t,int d,int e,int h){
  byte[] p=new byte[16];p[0]=165;p[1]=90;p[2]=(byte)(i==0?0:1);p[3]=15;
  Brain.Put(p,4,i);Brain.Put(p,6,t);Brain.Put(p,8,d);Brain.Put(p,10,e);Brain.Put(p,12,h);Brain.Put(p,14,Brain.CRC(p,14));return p;
 }
 public void Start(int id,int n,string com,bool moving,bool inertia,int energy,bool stationary,bool save){
  seed=id;inert=inertia;still=stationary;brain=new Brain(n);
  w.Configure(true,new WorldConfig{RandomStart=true,RandomObstacles=3,TemperatureBase=15,GradientX=18,GradientY=0,Wave=1,Rectangles=new double[0][]},id);
  b=new Battery{Energy=energy,Body=w.Temperature,AmbientBase=15,InitialWave=1,DynamicAmplitude=moving?4:0};
  if(com!=null){
   port=new SerialPort(com,38400,Parity.None,8,StopBits.One);port.ReadTimeout=450;port.WriteTimeout=450;port.Open();port.DiscardInBuffer();
  }
  Query(Packet(0,0,0,0,0));
  if(save){
   folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VeloxHIL","Runs",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
   Directory.CreateDirectory(folder);
   File.WriteAllText(Path.Combine(folder,"run.txt"),"0.15.0  seed="+id+" neurons="+n+" port="+(com??"PC")+" moving="+moving+" inertia="+inertia+" charge="+energy+" still="+still);
   log=new StreamWriter(Path.Combine(folder,"steps.csv"));log.AutoFlush=true;
   log.WriteLine("step,seconds,x_mm,y_mm,air_C,body_C,energy,health,comfort_s,left,right,action,reward,weights_crc16,request_hex,response_hex,sleep,charged_pct");
  }
 }
 public byte[] reply;
 byte[] Block(byte op,int index,byte[] data){
  byte[] p=Packet(index,0,0,0,0);p[2]=op;
  if(op==2||op==4)Array.Copy(data,index*8,p,6,8);
  Brain.Put(p,14,Brain.CRC(p,14));
  for(int attempt=0;attempt<3;attempt++)try{
   port.DiscardInBuffer();port.Write(p,0,16);byte[] q=new byte[16];
   for(int k=0;k<16;)k+=port.Read(q,k,16-k);
   if(q[0]==90&&q[1]==165&&q[2]==op&&q[3]==15&&Brain.Get(q,4)==index&&Brain.Get(q,14)==Brain.CRC(q,14)){
    for(int i=0;i<8;i++)if(q[6+i]!=data[index*8+i])throw new IOException("Weight mismatch, block "+index);
    return q;
   }
  }catch(TimeoutException){}
  throw new IOException("Weight transfer failed. Flash 0.15.0 first. Block "+index);
 }
 public void LoadWeights(byte[] data){
  if(brain.step!=0)throw new IOException("Reset first");
  if(data.Length==32*(brain.N+1)+8){
   int len=data.Length-8;
   if(data[len+6]<125||data[len+6]>249||data[len+7]!=brain.N)throw new IOException("Genome version");
   for(int i=0;i<6;i++)if(data[len+i]>4)throw new IOException("Gene range");
   Array.Copy(data,len,brain.genes,0,8);Array.Resize(ref data,len);
  }else for(int j=0;j<6;j++)brain.genes[j]=2;
  if(brain.step!=0||data.Length!=32*(brain.N+1))throw new IOException("Неверная длина весов для этой сети");
  for(int k=0;k<data.Length;k+=2)if(Math.Abs((int)(short)Brain.Get(data,k))>512)throw new IOException("Weight out of range");
  if(port!=null)Block(4,0,brain.genes);
  if(port!=null)for(int j=0;j<data.Length/8;j++)Block(2,j,data);
  for(int k=0;k<data.Length/2;k++)brain.weights[k/(brain.N+1),k%(brain.N+1)]=(short)Brain.Get(data,2*k);
  brain.hash=Brain.CRC(data,data.Length);
 }
 public byte[] Export(){
  byte[] data=brain.Bytes();
  if(port!=null)for(int j=0;j<data.Length/8;j++)Array.Copy(Block(3,j,data),6,data,j*8,8);
  if(port!=null)Block(5,0,brain.genes);
  Array.Resize(ref data,data.Length+8);Array.Copy(brain.genes,0,data,data.Length-8,8);
  return data;
 }
 public Random randomControl;

 void Query(byte[] p){
  byte[] expected=brain.Process(p);reply=expected;if(port==null)return;
  for(int retry=0;retry<3;retry++){
   try{
    port.DiscardInBuffer();port.Write(p,0,16);byte[] q=new byte[16];
    for(int k=0;k<16;)k+=port.Read(q,k,16-k);
    if(Brain.CRC(q,14)!=Brain.Get(q,14)||Brain.Get(q,4)!=brain.step)continue;
    if(q[7]!=brain.N)throw new IOException("Прошивка на "+q[7]+" нейронов. Выберите её в меню.");
    if(BitConverter.ToString(q)!=BitConverter.ToString(expected))throw new IOException("Расхождение на шаге "+brain.step+"\nПК  "+BitConverter.ToString(expected)+"\nМК  "+BitConverter.ToString(q));
    reply=q;return;
   }catch(TimeoutException){}
  }
  throw new IOException("Нет ответа v0.15.0. Проверьте прошивку. Проверьте COM, питание, GND и линии TX/RX. Шаг "+brain.step);
 }
 public bool Done {get{return b.Dead||w.Seconds>=299.999999;}}
 public void Tick(){
  if(Done)return;
  byte[] p=Packet(brain.step+1,w.TemperatureCode,w.DistanceCode|(w.Beacon<<10),b.Code,(int)Math.Round(b.Health*65535/100));
  Query(p);int a=still?0:randomControl!=null?randomControl.Next(16):(reply[6]&15);b.Sleep=!still&&randomControl==null&&(reply[6]&128)!=0;double motor=5.0*(2+((reply[6]>>4)&7))/64;
  for(int i=0;i<80&&!Done;i++){
   double dt=Math.Min(.00512,300-w.Seconds);
   double alpha=inert?1-Math.Exp(-dt/.18):1;
   L+=((i<48?0:Math.Min(1,(a&3)*motor))-L)*alpha;
   R+=((i<48?0:Math.Min(1,(a>>2)*motor))-R)*alpha;
   b.Advance(w,dt,L,R);
  }
  if(log!=null)log.WriteLine(String.Format(CultureInfo.InvariantCulture,"{0},{1:F6},{2:F3},{3:F3},{4:F4},{5:F4},{6:F4},{7:F4},{8:F4},{9:F4},{10:F4},{11},{12},{13:X4},{14},{15}",brain.step,w.Seconds,w.X,w.Y,w.Temperature,b.Body,b.Energy,b.Health,b.BodyComfort,L,R,a,brain.reward,brain.hash,BitConverter.ToString(p),BitConverter.ToString(reply)) + (b.Sleep?",1,":",0,")+b.Gain.ToString("F4",CultureInfo.InvariantCulture));
 }
 public void Dispose(){if(port!=null){port.Dispose();port=null;}if(log!=null){log.Dispose();log=null;byte[] raw=brain.Bytes();File.WriteAllBytes(Path.Combine(folder,"weights-pc.bin"),raw);
 Array.Resize(ref raw,raw.Length+8);Array.Copy(brain.genes,0,raw,raw.Length-8,8);
 File.WriteAllBytes(Path.Combine(folder,"final-pc.v15"),raw);}}
}
