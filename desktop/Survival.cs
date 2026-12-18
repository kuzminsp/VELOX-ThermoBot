// SPDX-License-Identifier: MIT OR Apache-2.0
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace VeloxEmu {
    // Deliberately synthetic battery chemistry. Energy normalized to percent.
    // No control decisions on host. Model operates on measured GPIO duty.
    sealed class Battery {
        public double Energy=100, Health=100, Body, BodyComfort, AmbientBase, InitialWave, DynamicAmplitude;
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
            double dh=HealthRate(Body);
            double alive=Math.Min(dt,Energy/rate);
            if(dh<0)alive=Math.Min(alive,Health/(-dh));
            if(alive<=0)return 0;
            if(dh>0)BodyComfort+=alive;
            Health=Math.Max(0,Math.Min(100,Health+dh*alive));
            if(Health<1e-9)Health=0;
            Body+=(air-Body)*(1-Math.Exp(-alive/6));
            world.Advance(alive,left,right);
            Energy=Math.Max(0,Energy-rate*alive);
            if(Energy<1e-9)Energy=0;
            return alive;
        }
    }
    sealed class SurvivalConfig {
        public string Firmware {get;set;}
        public string Output {get;set;}
        public int Seed {get;set;}
        public int Mode {get;set;}
        public int Instructions {get;set;}
        public int TicksPerSecond {get;set;}
        public WorldConfig World {get;set;}
        public bool Obstacles {get;set;}
        public bool Dynamic {get;set;}
        public double InitialEnergy {get;set;}
    }
    static class SurvivalProgram {
        static GpioMeasurement Read(LiveSession s,string pin) {
            var all=(Dictionary<string,object>)s.State["gpio_stats"];
            return GpioMeasurement.Read((Dictionary<string,object>)all[pin]);
        }
        static void Sensors(LiveSession s,RobotWorld w,Battery b) {
            s.Send(LiveSession.Request("adc","channel",0,"value",w.TemperatureCode));
            s.Send(LiveSession.Request("adc","channel",1,"value",w.DistanceCode));
            // Reserved SRAM mailbox is a virtual sensory port, not a real ADC pin.
            string hex=BitConverter.ToString(BitConverter.GetBytes((uint)b.Code | ((uint)Math.Round(b.Health*65535/100)<<16))).Replace("-","");
            s.Send(LiveSession.Request("write","address",0x200003fcUL,"hex",hex));
        }
        static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
        static void Test(){
            Check(Math.Abs(Battery.Rate(24,0,0)-.04)<1e-12,"idle rate");
            Check(Math.Abs(Battery.Rate(24,1,1)-.2)<1e-12,"motor rate");
            Check(Battery.Rate(10,0,0)>Battery.Rate(24,0,0),"cold rate");
            Check(Battery.Rate(38,0,0)>Battery.Rate(24,0,0),"hot rate");
            Check(Battery.HealthRate(23)==1&&Battery.HealthRate(25)==1&&Battery.HealthRate(9)==-5&&Battery.HealthRate(39)==-5,"health bands");
            var w=new RobotWorld();var b=new Battery();b.Energy=.001;
            double dt=b.Advance(w,1,0,0);
            Check(b.Energy==0&&dt>0&&dt<1&&Math.Abs(w.Seconds-dt)<1e-9,"death boundary");
            b=new Battery{Health=.01,Body=5};
            Check(Math.Abs(b.Advance(w,1,0,0)-.002)<1e-8&&b.Dead&&b.Energy>0,"thermal death");
            b=new Battery{Health=99.99,Body=24};
            b.Advance(w,.02,0,0);Check(b.Health==100,"recovery");
            w.Configure(false,new WorldConfig{TemperatureBase=15,GradientX=18,GradientY=0,Wave=1},0);
            b=new Battery{AmbientBase=15,InitialWave=1,DynamicAmplitude=4,Body=w.Temperature};
            for(int step=0;step<=1200;step++){
                b.Health=100;
                b.Advance(w,.1,0,0);
                Check(w.Wave>=0&&w.Wave<=2,"wave drift");
            }
            Check(Math.Abs(w.Wave-1)<1e-7&&Math.Abs(w.BaseTemperature-15)<1e-7,"climate cycle");
        }
        public static int Main(string[] args){
            try{
                Test();
                if(args.Length==1&&args[0]=="--self-test"){Console.WriteLine("Battery self-test passed");return 0;}
                if(args.Length!=1)throw new ArgumentException("Usage: VELOX-Survival.exe config.json");
                var json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};
                string cfgPath=Path.GetFullPath(args[0]),dir=Path.GetDirectoryName(cfgPath);
                var c=json.Deserialize<SurvivalConfig>(File.ReadAllText(cfgPath));
                Check(c!=null&&c.Instructions>0&&c.Instructions<=30000000&&c.TicksPerSecond==100000&&c.Mode>=0&&c.Mode<=8&&c.InitialEnergy>0&&c.InitialEnergy<=100,"Invalid config");
                var world=new RobotWorld();world.Configure(c.Obstacles,c.World,c.Seed);
                var battery=new Battery{Energy=c.InitialEnergy,Body=world.Temperature,AmbientBase=world.BaseTemperature,InitialWave=world.Wave,DynamicAmplitude=c.Dynamic?4:0};
                string root=Path.GetFullPath(Path.Combine(dir,c.Output));Directory.CreateDirectory(root);
                string image=Path.GetFullPath(Path.Combine(dir,c.Firmware));
                var initial=new {moving_field=c.Dynamic,seed=c.Seed,energy=battery.Energy,width=world.Width,height=world.Height,x=world.X,y=world.Y,heading=world.Heading,temp=world.Temperature,range=world.Distance,temperature_base=world.BaseTemperature,gx=world.GradientX,gy=world.GradientY,wave=world.Wave,rectangles=world.Obstacles.ConvertAll(r=>new double[]{r.X,r.Y,r.Width,r.Height})};
                using(var live=new LiveSession(image,root,false)){
                    Sensors(live,world,battery);
                    var left=Read(live,"PC1");var right=Read(live,"PC4");
                    ulong ticks=LiveSession.U64(live.State,"ticks"),remaining=(ulong)c.Instructions;
                    ulong initialTicks=ticks,initialLeftHigh=left.High,initialRightHigh=right.High;
                    int neurons=c.Mode==5?4:c.Mode==6?16:(c.Mode==2||c.Mode==3||c.Mode==7?8:0);
                    int brainBytes=neurons==0?0:32*(neurons+1)+2*neurons+12;
                    double nextSnapshot=0,nextTrace=0;
                    uint audited=0,priorExpectedL=0,priorExpectedR=0;
                    ulong priorHighL=initialLeftHigh,priorHighR=initialRightHigh;
                    using(var neural=new StreamWriter(Path.Combine(root,"neural.csv")))
                    using(var csv=new StreamWriter(Path.Combine(root,"trajectory.csv"))){
                        neural.WriteLine("seconds,epoch,energy_percent,action,updates,weight_changes,clipped,overruns,active_neurons,weight_l1,weight_nonzero,hidden_states,weights");
                        csv.WriteLine("seconds,energy_percent,temp_c,x_mm,y_mm,left,right,contact,health,body_c");
                        while(remaining>0&&!live.Terminal&&!battery.Dead){
                            ulong before=LiveSession.U64(live.State,"instructions");
                            live.Send(LiveSession.Request("run","count",Math.Min(remaining,1000UL)));
                            ulong executed=LiveSession.U64(live.State,"instructions")-before;
                            Check(executed>0&&executed<=remaining,"Invalid executed count");
                            remaining-=executed;
                            ulong now=LiveSession.U64(live.State,"ticks");
                            var l=Read(live,"PC1");var r=Read(live,"PC4");double dl,dr;
                            if(now>ticks&&RobotWorld.Duty(left,l,out dl)&&RobotWorld.Duty(right,r,out dr)){
                                battery.Advance(world,(double)(now-ticks)/c.TicksPerSecond,dl,dr);
                                if(world.Seconds>=nextTrace||battery.Dead){
                                    csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0:R},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R},{7},{8:R},{9:R}",world.Seconds,battery.Energy,world.Temperature,world.X,world.Y,dl,dr,world.Contact?1:0,battery.Health,battery.Body));nextTrace=world.Seconds+.1;
                                }
                            }
                            if(c.Mode==8){
                                byte[] q=live.Memory(0x200003c0UL,28);
                                if(BitConverter.ToUInt32(q,0)==0x54494d32u){
                                    uint done=BitConverter.ToUInt32(q,16);
                                    if(done>audited){
                                        Check(done==audited+1,"Missed PWM epoch");
                                        uint el=BitConverter.ToUInt32(q,20),er=BitConverter.ToUInt32(q,24);
                                        Check(Math.Abs((double)(l.High-priorHighL)-(el-priorExpectedL))<=512&&Math.Abs((double)(r.High-priorHighR)-(er-priorExpectedR))<=512,"PWM per-epoch error at "+done);
                                        audited=done;priorExpectedL=el;priorExpectedR=er;priorHighL=l.High;priorHighR=r.High;
                                    }
                                }
                            }
                            left=l;right=r;ticks=now;
                            if(neurons>0&&world.Seconds>=nextSnapshot){
                                byte[] nh=live.Memory(0x20000000UL,64);
                                if(BitConverter.ToUInt32(nh,0)==0x53555256u){
                                    byte[] nb=live.Memory(0x20000040UL,brainBytes);
                                    int count=16*(neurons+1),l1=0,nz=0,active=0;
                                    var weights=new string[count];var hidden=new string[neurons];
                                    for(int k=0;k<count;k++){int value=BitConverter.ToInt16(nb,k*2);l1+=Math.Abs(value);if(value!=0)nz++;weights[k]=value.ToString(CultureInfo.InvariantCulture);}
                                    for(int k=0;k<neurons;k++){int value=unchecked((sbyte)nb[count*2+k]);if(value!=0)active++;hidden[k]=value.ToString(CultureInfo.InvariantCulture);}
                                    neural.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0:R},{1},{2:R},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12}",world.Seconds,BitConverter.ToUInt32(nh,8),battery.Energy,BitConverter.ToUInt32(nh,24),BitConverter.ToUInt32(nh,32),BitConverter.ToUInt32(nh,36),BitConverter.ToUInt32(nh,40),BitConverter.ToUInt32(nh,60),active,l1,nz,string.Join(";",hidden),string.Join(";",weights)));
                                }
                                nextSnapshot+=10;
                            }
                            if(battery.Dead)break; // host power cut, no unpowered guest execution
                            Check(!live.Terminal&&live.Reason=="InstructionLimit","Unexpected guest stop "+live.Reason);
                            Sensors(live,world,battery);
                        }
                    }
                    Check(!live.Terminal&&world.Seconds>0,"Unexpected guest terminal");
                    byte[] h=live.Memory(0x20000000UL,64);
                    Check(BitConverter.ToUInt32(h,0)==0x53555256u&&BitConverter.ToUInt32(h,4)==c.Mode,"Survival ABI");
                    byte[] audit=live.Memory(0x200003c0UL,28);
                    Check(BitConverter.ToUInt32(audit,0)==0x54494d32u,"Timing ABI");
                    uint period=BitConverter.ToUInt32(audit,4),compute=BitConverter.ToUInt32(audit,8);
                    uint maxCompute=BitConverter.ToUInt32(audit,12),completed=BitConverter.ToUInt32(audit,16);
                    uint expectedLeft=BitConverter.ToUInt32(audit,20),expectedRight=BitConverter.ToUInt32(audit,24);
                    uint overruns=BitConverter.ToUInt32(h,60);
                    Check(period==40960&&compute==24576&&overruns==0&&maxCompute<compute-128,"Compute window violated: "+maxCompute+" overruns "+overruns);
                    // Snapshot may interrupt completion instrumentation; tolerate one partial epoch.
                    Check(Math.Abs((long)completed-(long)BitConverter.ToUInt32(h,8))<=1,"Epoch audit mismatch");
                    double actualLeft=left.High-initialLeftHigh,actualRight=right.High-initialRightHigh;
                    double errorLeft=Math.Abs(actualLeft-expectedLeft),errorRight=Math.Abs(actualRight-expectedRight);
                    double tolerance=512.0*completed+16384;
                    Check(errorLeft<=tolerance&&errorRight<=tolerance,"PWM cumulative high ticks mismatch: "+errorLeft+"/"+errorRight+" limit "+tolerance);
                    Check(Math.Abs((double)(ticks-initialTicks)-(double)completed*period)<=2*period,"Epoch period mismatch");
                    if(c.Mode==8){
                        Check(completed>=64&&audited==completed,"Insufficient forced PWM cycles");
                        // One complete 16-action sequence: each motor level repeated 4 times.
                        uint full=completed/16,rest=completed%16;
                        ulong idealL=(ulong)full*122880,idealR=idealL;
                        for(uint k=0;k<rest;k++){idealL+=(k&3u)*5120u;idealR+=(k>>2)*5120u;}
                        Check(expectedLeft==idealL&&expectedRight==idealR,"Forced PWM command coverage mismatch");
                    }
                    var summary=new {timing=new {period_ticks=period,compute_ticks=compute,max_compute_ticks=maxCompute,completed=completed,expected_left_high=expectedLeft,expected_right_high=expectedRight,actual_left_high=actualLeft,actual_right_high=actualRight,error_left=errorLeft,error_right=errorRight,tolerance=tolerance},initial=initial,mode=c.Mode,instructions=LiveSession.U64(live.State,"instructions"),lifetime_seconds=world.Seconds,dead=battery.Dead,health=battery.Health,body_comfort=battery.BodyComfort,body_c=battery.Body,remaining_energy=battery.Energy,comfort_seconds=world.ComfortSeconds,comfort_fraction=world.ComfortSeconds/world.Seconds,mean_discomfort=world.DiscomfortDegreeSeconds/world.Seconds,contact_fraction=world.ContactSeconds/world.Seconds,travel_mm=world.TravelMm,epochs=BitConverter.ToUInt32(h,8),updates=BitConverter.ToUInt32(h,32),weight_changes=BitConverter.ToUInt32(h,36),clipped=BitConverter.ToUInt32(h,40),explore=BitConverter.ToUInt32(h,48),exploit=BitConverter.ToUInt32(h,52),overruns=BitConverter.ToUInt32(h,60),neurons=neurons};
                    if(neurons>0){
                        byte[] weights=live.Memory(0x20000040UL,brainBytes);
                        File.WriteAllBytes(Path.Combine(root,"brain.bin"),weights);
                    }
                    string report=json.Serialize(summary);File.WriteAllText(Path.Combine(root,"summary.json"),report);
                    Console.WriteLine(report);
                }
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
