// SPDX-License-Identifier: MIT OR Apache-2.0
using System;
using System.Collections.Generic;
using System.Drawing;

namespace VeloxEmu
{
    sealed class WorldConfig
    {
        public double? Width {get;set;}
        public double? Height {get;set;}
        public double? StartX {get;set;}
        public double? StartY {get;set;}
        public double? HeadingDegrees {get;set;}
        public double? TemperatureBase {get;set;}
        public double? GradientX {get;set;}
        public double? GradientY {get;set;}
        public double? Wave {get;set;}
        public bool RandomStart {get;set;}
        public bool RandomField {get;set;}
        public int RandomObstacles {get;set;}
        public double[][] Rectangles {get;set;}
    }
    sealed class ThermalPhase
    {
        public string Name {get;set;}
        public int Instructions {get;set;}
        public double TemperatureBase {get;set;}
        public double GradientX {get;set;}
        public double GradientY {get;set;}
        public double Wave {get;set;}
    }
    // Explicit fixed-width PRNG: repeatability independent of .NET Random implementation.
    sealed class WorldRandom
    {
        uint state;
        public WorldRandom(int seed){state=unchecked((uint)seed);if(state==0)state=0x6d2b79f5U;}
        public double Next(){state^=state<<13;state^=state>>17;state^=state<<5;return state/4294967296.0;}
    }
    sealed class RobotWorld
    {
        public const double Side=1000, Radius=40, Track=80, MaxSpeed=200;
        public double Width {get;private set;}
        public double Height {get;private set;}
        public double BaseTemperature {get;private set;}
        public double GradientX {get;private set;}
        public double GradientY {get;private set;}
        public double Wave {get;private set;}
        double startX,startY,startHeading;
        public double X {get;private set;}
        public double Y {get;private set;}
        public double Heading {get;private set;}
        public double Left {get;private set;}
        public double Right {get;private set;}
        public double Seconds {get;private set;}
        public bool Contact {get;private set;}
        public double TravelMm {get;private set;}
        public double ComfortSeconds {get;private set;}
        public double DiscomfortDegreeSeconds {get;private set;}
        public double ContactSeconds {get;private set;}
        public readonly List<RectangleF> Obstacles=new List<RectangleF>();
        public readonly List<PointF> Trail=new List<PointF>();
        public void Configure(bool obstacles){Configure(obstacles,null,0);}
        static double Bound(double value,double min,double max,string name)
        {
            if(double.IsNaN(value)||double.IsInfinity(value)||value<min||value>max)throw new ArgumentException("Invalid world "+name);
            return value;
        }
        public static void ValidateField(double temperatureBase,double gx,double gy,double wave)
        {
            Bound(temperatureBase,0,50,"temperature base");Bound(gx,-50,50,"gradient X");
            Bound(gy,-50,50,"gradient Y");Bound(wave,-20,20,"wave");
            double min=temperatureBase+Math.Min(0,gx)+Math.Min(0,gy)-Math.Abs(wave);
            double max=temperatureBase+Math.Max(0,gx)+Math.Max(0,gy)+Math.Abs(wave);
            if(min<0||max>50)throw new ArgumentException("Temperature field outside ADC range 0..50 C");
        }
        public void SetField(ThermalPhase phase)
        {
            ValidateField(phase.TemperatureBase,phase.GradientX,phase.GradientY,phase.Wave);
            BaseTemperature=phase.TemperatureBase;GradientX=phase.GradientX;GradientY=phase.GradientY;Wave=phase.Wave;
        }
        public void Configure(bool obstacles,WorldConfig cfg,int seed)
        {
            cfg=cfg??new WorldConfig();var rng=new WorldRandom(seed);
            Width=Bound(cfg.Width??Side,200,5000,"width");Height=Bound(cfg.Height??Side,200,5000,"height");
            BaseTemperature=Bound(cfg.TemperatureBase??16,0,50,"temperature base");
            GradientX=Bound(cfg.GradientX??14,-50,50,"gradient X");
            GradientY=Bound(cfg.GradientY??0,-50,50,"gradient Y");
            Wave=Bound(cfg.Wave??2,-20,20,"wave");
            if(cfg.RandomField){double angle=rng.Next()*2*Math.PI;BaseTemperature=24-7*(Math.Cos(angle)+Math.Sin(angle));GradientX=14*Math.Cos(angle);GradientY=14*Math.Sin(angle);Wave=2;}
            ValidateField(BaseTemperature,GradientX,GradientY,Wave);
            Obstacles.Clear();
            if(obstacles&&cfg.Rectangles==null){AddRect(Width*.45,Height*.35,Width*.1,Height*.3);AddRect(Width*.7,Height*.1,Width*.1,Height*.16);}
            if(cfg.Rectangles!=null){if(cfg.Rectangles.Length>64)throw new ArgumentException("Too many rectangles");foreach(var rect in cfg.Rectangles){if(rect==null||rect.Length!=4)throw new ArgumentException("Rectangle requires x,y,width,height");AddRect(rect[0],rect[1],rect[2],rect[3]);}}
            if(cfg.RandomObstacles<0||cfg.RandomObstacles>32||Obstacles.Count+cfg.RandomObstacles>64)throw new ArgumentException("Invalid obstacle count");
            for(int i=0;i<cfg.RandomObstacles;i++){
                bool placed=false;
                for(int attempt=0;attempt<256&&!placed;attempt++){
                    double rw=Width*(.05+.10*rng.Next()),rh=Height*(.05+.10*rng.Next());
                    var rect=new RectangleF((float)(rng.Next()*(Width-rw)),(float)(rng.Next()*(Height-rh)),(float)rw,(float)rh);
                    bool overlap=false;foreach(var old in Obstacles)if(old.IntersectsWith(rect)){overlap=true;break;}
                    if(!overlap){Obstacles.Add(rect);placed=true;}
                }
                if(!placed)throw new ArgumentException("Unable to place random obstacle");
            }
            startX=Bound(cfg.StartX??Width*.2,Radius,Width-Radius,"start X");
            startY=Bound(cfg.StartY??Height*.5,Radius,Height-Radius,"start Y");
            startHeading=Bound(cfg.HeadingDegrees??0,-360,360,"heading")*Math.PI/180;
            if(cfg.RandomStart){bool found=false;for(int attempt=0;attempt<1024;attempt++){
                startX=Radius+rng.Next()*(Width-2*Radius);startY=Radius+rng.Next()*(Height-2*Radius);
                if(!Blocked(startX,startY)){found=true;break;}
            }if(!found)throw new ArgumentException("No free starting position");startHeading=rng.Next()*2*Math.PI-Math.PI;}
            if(Blocked(startX,startY))throw new ArgumentException("Starting position intersects obstacle");
            Pads.Clear();
            foreach(int y in new[]{210,500,790}){
             for(int i=0;i<16;i++){
              int px=500+(i%2==0?1:-1)*((i+1)/2)*50;
              if(!Blocked(px,y)){Pads.Add(new PointF(px,y));break;}
             }
            }
            Reset();
        }
        void AddRect(double x,double y,double width,double height)
        {
            Bound(x,0,Width,"rectangle X");Bound(y,0,Height,"rectangle Y");Bound(width,1,Width-x,"rectangle width");Bound(height,1,Height-y,"rectangle height");
            Obstacles.Add(new RectangleF((float)x,(float)y,(float)width,(float)height));
        }
        bool Blocked(double x,double y){foreach(var r in Obstacles){double dx=x-Math.Max(r.Left,Math.Min(r.Right,x)),dy=y-Math.Max(r.Top,Math.Min(r.Bottom,y));if(dx*dx+dy*dy<Radius*Radius)return true;}return false;}
        static double RayBox(double x,double y,double dx,double dy,RectangleF r){double lo=0,hi=double.PositiveInfinity; if(!Slab(x,dx,r.Left,r.Right,ref lo,ref hi)||!Slab(y,dy,r.Top,r.Bottom,ref lo,ref hi))return double.PositiveInfinity;return lo;}
        static bool Slab(double p,double v,double a,double b,ref double lo,ref double hi){if(Math.Abs(v)<1e-9)return p>=a&&p<=b;double u=(a-p)/v,w=(b-p)/v;lo=Math.Max(lo,Math.Min(u,w));hi=Math.Min(hi,Math.Max(u,w));return hi>=lo;}
        public List<PointF> Pads=new List<PointF>();
        public bool Docked {get{foreach(var p in Pads)if((p.X-X)*(p.X-X)+(p.Y-Y)*(p.Y-Y)<=8100)return true;return false;}}
        public int Beacon {get{
          if(Docked)return 4;
          double best=double.MaxValue,angle=0;
          foreach(var p in Pads){double x=p.X-X,y=p.Y-Y,r=x*x+y*y;if(r<best){best=r;angle=Math.Atan2(y,x)-Heading;}}
          return Pads.Count==0?0:Math.Cos(angle)>.975?2:Math.Sin(angle)>0?3:1;
        }}
        public RobotWorld(){Configure(false);}
        public void Reset(){X=startX;Y=startY;Heading=startHeading;Left=Right=Seconds=TravelMm=ComfortSeconds=DiscomfortDegreeSeconds=ContactSeconds=0;Contact=false;Trail.Clear();Trail.Add(new PointF((float)X,(float)Y));}
        public static double TemperatureAt(double x,double y)
        {return 16+14*x/Side+2*Math.Sin(2*Math.PI*y/Side);}
        public double FieldAt(double x,double y){return BaseTemperature+GradientX*x/Width+GradientY*y/Height+Wave*Math.Sin(2*Math.PI*y/Height);}
        public double Temperature {get{return FieldAt(X,Y);}}
        public double Distance
        {
            get{
                double dx=Math.Cos(Heading),dy=Math.Sin(Heading);
                double a=dx>1e-9?(Width-X)/dx:dx< -1e-9?-X/dx:double.PositiveInfinity;
                double b=dy>1e-9?(Height-Y)/dy:dy< -1e-9?-Y/dy:double.PositiveInfinity;
                double nearest=Math.Min(a,b);foreach(var r in Obstacles)nearest=Math.Min(nearest,RayBox(X,Y,dx,dy,r));return Math.Max(0,Math.Min(1000,nearest-Radius));
            }
        }
        public int TemperatureCode {get{return (int)Math.Round(Temperature*1023/50);}}
        public int DistanceCode {get{return (int)Math.Round(Distance*1023/1000);}}
        public void Advance(double seconds,double left,double right)
        {
            if(seconds<=0||double.IsNaN(seconds)||double.IsInfinity(seconds))return;
            Left=Math.Max(0,Math.Min(1,left));Right=Math.Max(0,Math.Min(1,right));
            double v=MaxSpeed*(Left+Right)/2, w=MaxSpeed*(Right-Left)/Track;
            Contact=false;
            int steps=(int)Math.Max(1,Math.Ceiling(seconds/0.02));
            double dt=seconds/steps;
            for(int i=0;i<steps;i++){
                double turn=w*dt, next=Heading+turn;
                double dx=Math.Abs(w)<1e-9?v*dt*Math.Cos(Heading):v/w*(Math.Sin(next)-Math.Sin(Heading));
                double dy=Math.Abs(w)<1e-9?v*dt*Math.Sin(Heading):v/w*(Math.Cos(Heading)-Math.Cos(next));
                double nx=X+dx,ny=Y+dy;
                bool hit=nx<Radius||nx>Width-Radius||ny<Radius||ny>Height-Radius;
                nx=Math.Max(Radius,Math.Min(Width-Radius,nx));ny=Math.Max(Radius,Math.Min(Height-Radius,ny));
                if(Blocked(nx,ny))hit=true;else{TravelMm+=Math.Sqrt((nx-X)*(nx-X)+(ny-Y)*(ny-Y));X=nx;Y=ny;}
                if(hit){Contact=true;ContactSeconds+=dt;}double temperature=Temperature;if(temperature>=23&&temperature<=25)ComfortSeconds+=dt;
                DiscomfortDegreeSeconds+=Math.Max(0,Math.Max(23-temperature,temperature-25))*dt;
                Heading=Math.Atan2(Math.Sin(next),Math.Cos(next));
            }
            Seconds+=seconds;
            var point=new PointF((float)X,(float)Y);var last=Trail[Trail.Count-1];if(Math.Abs(point.X-last.X)+Math.Abs(point.Y-last.Y)>=2){if(Trail.Count>=4096)Trail.RemoveAt(0);Trail.Add(point);}
        }
    }
}

namespace VeloxEmu {

    // Deliberately synthetic battery chemistry. Energy normalized to percent.
    // No control decisions on host. Model operates on commanded duty.
    sealed class Battery {
        public bool Sleep; public double Gain,Slept; public double Energy=100, Health=100, Body, BodyComfort, AmbientBase, InitialWave, DynamicAmplitude;
        public bool Dead {get{return Energy<=0||Health<=0;}}
        public static double HealthRate(double t){
            double d=Math.Abs(t-24);
            return d<=1?1:d<=4?-.1:d<=8?-.5:d<=14?-2:-5;
        }
        readonly ThermalPhase field=new ThermalPhase();
        public const double BaseRate=0.04, MotorRate=0.16, ThermalFactor=0.025;
        public static double Rate(double temperature,double left,double right) {
            double deficit=Math.Max(0,Math.Max(23-temperature,temperature-25));
            return (BaseRate+MotorRate*(left+right)/2)*(1+ThermalFactor*deficit*deficit);
        }
        public int Code {get{return Energy<=0?0:Math.Max(1,Math.Min(65535,(int)Math.Round(Energy*65535/100)));}}
        public double Advance(RobotWorld world,double dt,double left,double right) {
            if(Dead)return 0;
            if(DynamicAmplitude!=0){
                double phase=2*Math.PI*world.Seconds/120;
                field.TemperatureBase=AmbientBase+DynamicAmplitude*Math.Sin(phase);
                field.GradientX=world.GradientX;field.GradientY=world.GradientY;
                field.Wave=InitialWave+Math.Sin(phase*2);
                world.SetField(field);
            }
            double air=world.Temperature;
            double rate=Rate(air,left,right);
            if(Sleep)rate=rate*.2+.8*MotorRate*(left+right)/2;
            if(left+right<.05&&world.Docked)rate-=.65;
            double dh=HealthRate(Body);
            double alive=rate>0?Math.Min(dt,Energy/rate):dt;
            if(dh<0)alive=Math.Min(alive,Health/(-dh));
            if(alive<=0)return 0;
            if(dh>0)BodyComfort+=alive;
            Health=Math.Max(0,Math.Min(100,Health+dh*alive));
            if(Health<1e-9)Health=0;
            Body+=(air-Body)*(1-Math.Exp(-alive/6));
            world.Advance(alive,left,right);
            if(Sleep)Slept+=alive;if(rate<0)Gain+=Math.Min(100-Energy,-rate*alive);Energy=Math.Min(100,Math.Max(0,Energy-rate*alive));
            if(Energy<1e-9)Energy=0;
            return alive;
        }
    }
    
}
