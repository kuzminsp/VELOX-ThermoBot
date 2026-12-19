// SPDX-License-Identifier: MIT OR Apache-2.0
using System;
using System.IO;
using System.IO.Ports;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing.Drawing2D;
class App:Form {
 Run r;Timer clock=new Timer();ComboBox port,n,speed,mode,charge;
 NumericUpDown seed;CheckBox moving,inertia;Button play,next;Panel opts;
 Label status;bool running,failed;long start;double offset;
 Font small=new Font(FontFamily.GenericSansSerif,8),title=new Font("Segoe UI",17,FontStyle.Bold),head=new Font("Segoe UI",11,FontStyle.Bold),body=new Font("Segoe UI",10);
 Color mint=Color.FromArgb(83,226,195),dim=Color.FromArgb(174,192,211),card=Color.FromArgb(27,42,61);
 Button Btn(Control p,string s,int x,int y,int w,Action f){
  var b=new Button{Text=s,Bounds=new Rectangle(x,y,w,34),FlatStyle=FlatStyle.Flat,BackColor=card,ForeColor=Color.White};
  b.FlatAppearance.BorderColor=Color.FromArgb(63,86,108);p.Controls.Add(b);b.Click+=delegate{f();};return b;
 }
 ComboBox Box(int x,int w,params string[] a){
  var c=new ComboBox{Bounds=new Rectangle(x,6,w,28),DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(a);c.SelectedIndex=0;opts.Controls.Add(c);return c;
 }
 void Ports(){port.Items.Clear();port.Items.Add("Без платы");port.Items.AddRange(SerialPort.GetPortNames());port.SelectedIndex=0;}
 string genome;
 public App(){
  Text="VELOX   /   ThermoBot HIL   0.15.0";AutoScaleMode=AutoScaleMode.None;Font=body;ClientSize=new Size(1030,666);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  DoubleBuffered=true;BackColor=Color.FromArgb(13,23,37);ForeColor=Color.White;StartPosition=FormStartPosition.CenterScreen;
  opts=new Panel{Bounds=new Rectangle(18,54,995,42)};Controls.Add(opts);
  mode=Box(0,140,"ПК • TinyBrain","МК • CP2102","Без движения");
  port=Box(148,104,"Без платы");Ports();Btn(opts,"↻",256,2,36,Ports);
  n=Box(300,66,"8","4","16");charge=Box(374,88,"100 %","16 %");
  seed=new NumericUpDown{Bounds=new Rectangle(477,6,101,27),Minimum=1,Maximum=9999999,Value=101};opts.Controls.Add(seed);
  moving=new CheckBox{Text="Климат",Checked=true,Bounds=new Rectangle(594,3,100,30)};opts.Controls.Add(moving);
  inertia=new CheckBox{Text="Инерция",Checked=true,Bounds=new Rectangle(700,3,105,30)};opts.Controls.Add(inertia);
  Btn(opts,"Геном",817,2,133,delegate{
    if(genome!=null){genome=null;status.Text="Нулевые веса. Нажмите «Новый опыт».";return;}
    using(var d=new OpenFileDialog{Filter="TinyBrain|*.bin;*.v15"})if(d.ShowDialog()==DialogResult.OK){
     genome=d.FileName;status.Text="Загрузка при старте: "+genome+"\nПовторное нажатие «Геном» отменит выбор.";
    }
  });
  speed=Box(816,105,"×1","×10","×100","MAX");opts.Controls.Remove(speed);Controls.Add(speed);speed.SetBounds(454,568,95,30);speed.SelectedIndexChanged+=delegate{Sync();};
  Btn(this,"Новый опыт",18,563,142,Init);
  play=Btn(this,"Старт",169,563,146,delegate{if(running)Stop();else{if(failed||r.Done)return;running=true;play.Text="Пауза";next.Enabled=false;Sync();}});
  play.BackColor=mint;play.ForeColor=BackColor;
  next=Btn(this,"Шаг",324,563,114,delegate{Step();Invalidate();});
  Btn(this,"Журналы",565,563,132,delegate{try{Process.Start("explorer.exe",Path.GetDirectoryName(r.folder));}catch(Exception e){MessageBox.Show(e.Message);}});
  Btn(this,"Подключение",705,563,156,delegate{try{Process.Start("notepad.exe",Path.Combine(Application.StartupPath,"README_RU.txt"));}catch(Exception e){MessageBox.Show(e.Message);}});
  Btn(this,"Настроить",870,563,142,delegate{Stop();r.Dispose();opts.Visible=true;failed=true;play.Enabled=next.Enabled=false;status.Text="Измените параметры и нажмите «Новый опыт». Предыдущий журнал сохранён.";});
  status=new Label{Bounds=new Rectangle(20,609,989,48),ForeColor=dim};Controls.Add(status);
  clock.Interval=16;clock.Tick+=delegate{if(!running)return;
    var sw=Stopwatch.StartNew();int mult=new[]{1,10,100,0}[speed.SelectedIndex];
    do{if(mult>0&&r.w.Seconds>offset+(Stopwatch.GetTimestamp()-start)*mult/(double)Stopwatch.Frequency)break;Step();}
    while(running&&sw.ElapsedMilliseconds<11);Invalidate();};
  Shown+=delegate{Init();clock.Start();};FormClosing+=delegate{clock.Stop();if(r!=null)r.Dispose();};
 }
 void Sync(){start=Stopwatch.GetTimestamp();offset=r==null?0:r.w.Seconds;}
 void Stop(){running=false;play.Text="Старт";next.Enabled=!failed;Invalidate();}
 void Error(Exception e){Stop();failed=true;play.Enabled=next.Enabled=false;opts.Visible=true;if(r!=null)r.Dispose();status.Text="Остановлено. "+e.Message;Invalidate();}
 void Init(){
  Stop();if(r!=null)r.Dispose();r=new Run();failed=false;
  try{
   if(mode.SelectedIndex==1&&port.SelectedIndex<1)throw new IOException("Выберите COM-порт CP2102 и нажмите «Новый опыт».");
   r.Start((int)seed.Value,int.Parse(n.Text),mode.SelectedIndex==1?port.Text:null,moving.Checked,inertia.Checked,charge.SelectedIndex==0?100:16,mode.SelectedIndex==2,true);
   if(genome!=null&&!r.still){
    var data=File.ReadAllBytes(genome);r.LoadWeights(data);
    File.WriteAllBytes(Path.Combine(r.folder,data.Length==32*(r.brain.N+1)?"initial.bin":"initial.v15"),data);
   }
   play.Enabled=next.Enabled=true;opts.Visible=false;
   status.Text=(mode.SelectedIndex==1?"Связь установлена. Каждый ответ сверяется с ПК.":"Автономная модель ПК. Для перехода на чип нажмите «Настроить».")+"\nСтарт — непрерывный опыт. Шаг — одно решение. Новый опыт начинается заново.";
   if(genome!=null&&!r.still)status.Text="Геном: "+genome+"\nГены E L M D V T: "+BitConverter.ToString(r.brain.genes,0,6)+"   Экономия / риск / пробуждение   "+(r.brain.genes[6]%5)+" / "+(r.brain.genes[6]/5%5)+" / "+((r.brain.genes[6]-125)/25);
  }catch(Exception e){Error(e);}Invalidate();
 }
 void Step(){
  if(failed||r.Done)return;
  try{r.Tick();if(r.Done){Stop();r.Dispose();play.Enabled=next.Enabled=false;opts.Visible=true;status.Text=(r.b.Health<=0?"Здоровье исчерпано":r.b.Energy<=0?"Батарея разряжена":"Достигнут предел 300 с")+". Журнал сохранён. Выберите параметры и нажмите «Новый опыт».";}}
  catch(Exception e){Error(e);}
 }
 void Txt(Graphics g,string s,int x,int y,Color c,Font f){using(var b=new SolidBrush(c))g.DrawString(s,f,b,x,y);}
 void Bar(Graphics g,int x,int y,int width,double level,Color c){using(var b=new SolidBrush(card))g.FillRectangle(b,x,y,width,8);using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,(int)(width*level),8);}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  Txt(g,"VELOX   /   ThermoBot",18,10,mint,title);Txt(g,"0.15.0     •     HIL",310,19,dim,body);
  if(opts.Visible)Txt(g,"Сеть     Заряд       № мира",316,39,dim,small);
  else Txt(g,mode.Text+"   /   "+(mode.SelectedIndex==1?port.Text+"   /   ":"")+n.Text+" нейр.    •    Батарея "+charge.Text+"    •    Мир "+seed.Value+"    •    "+(moving.Checked?"Переменный климат":"Постоянный климат")+"    •    "+(inertia.Checked?"С инерцией":"Без инерции"),18,60,dim,body);
  Txt(g,failed?"НАСТРОЙКА":running?"ИДЁТ ОПЫТ":"ПАУЗА",856,16,mint,head);
  if(r==null||r.brain==null)return;
  var w=r.w;var b=r.b;var a=r.brain;
  const int ox=20,oy=98;const float k=.44f;
  g.SmoothingMode=SmoothingMode.None;for(int j=0;j<55;j++)for(int i=0;i<55;i++){
   double t=w.FieldAt((8*i+4)/k,(8*j+4)/k);
   float v=(float)Math.Min(1,Math.Abs(t-24)/11);
   Color c=t<23?Color.FromArgb(31,112-(int)(60*v),161-(int)(49*v)):t>25?Color.FromArgb(163+(int)(40*v),111-(int)(56*v),68):Color.FromArgb(32,151,119);
   using(var brush=new SolidBrush(c))g.FillRectangle(brush,ox+8*i,oy+8*j,8,8);
  }
  g.SmoothingMode=SmoothingMode.AntiAlias;foreach(var o in w.Obstacles)g.FillRectangle(Brushes.MidnightBlue,ox+o.X*k,oy+o.Y*k,o.Width*k,o.Height*k);
  using(var ring=new Pen(Color.Gold,3))foreach(var pad in w.Pads){
   float cx=ox+pad.X*k,cy=oy+pad.Y*k;
   g.DrawEllipse(ring,cx-90*k,cy-90*k,180*k,180*k);
   g.DrawLine(ring,cx-8,cy,cx+8,cy);g.DrawLine(ring,cx,cy-8,cx,cy+8);
  }
  using(var pen=new Pen(Color.FromArgb(175,255,255,255),2)){
   for(int i=1;i<w.Trail.Count;i++){var u=w.Trail[i-1];var v=w.Trail[i];g.DrawLine(pen,ox+u.X*k,oy+u.Y*k,ox+v.X*k,oy+v.Y*k);}
  }
  float X=ox+(float)w.X*k,Y=oy+(float)w.Y*k;
  g.FillEllipse(Brushes.White,X-17,Y-17,34,34);
  using(var pen=new Pen(Color.Black,4))g.DrawLine(pen,X,Y,X+17*(float)Math.Cos(w.Heading),Y+17*(float)Math.Sin(w.Heading));
  Txt(g,"Холод                 23–25 °C                  Жара",24,539,dim,body);
  int x=490;
  Txt(g,String.Format("{0:F1} / 300 с",w.Seconds),x,100,Color.White,title);Txt(g,"Шаг "+a.step,844,107,mint,head);
  Txt(g,"Здоровье   "+b.Health.ToString("F1")+" %",x,151,Color.White,head);Bar(g,x,182,237,b.Health/100,mint);
  Txt(g,"Заряд   "+b.Energy.ToString("F1")+" %",759,151,Color.White,head);Bar(g,759,182,237,b.Energy/100,Color.Goldenrod);
  string[] labels={"Воздух","Тело","В комфорте","До преграды","Путь","Награда"};
  double[] vals={w.Temperature,b.Body,b.BodyComfort,w.Distance,w.TravelMm,a.reward};
  string[] units={" °C"," °C"," с"," мм"," мм",""};
  for(int i=0;i<6;i++){int xx=x+i%3*174,yy=213+(i/3)*63;Txt(g,labels[i],xx,yy,dim,body);Txt(g,vals[i].ToString("F1")+units[i],xx,yy+21,Color.White,head);}
  Txt(g,"Левое колесо",x,348,dim,body);Bar(g,x,375,237,r.L,mint);
  Txt(g,"Правое колесо",759,348,dim,body);Bar(g,759,375,237,r.R,mint);
  Txt(g,r.still?"Контроль без движения":"Активации TinyBrain   /   расчёт ПК",x,407,dim,head);
  Txt(g,(b.Sleep?"Сон":"Активен")+"   •   Сон "+b.Slept.ToString("F1")+" с   •   Зарядка +"+b.Gain.ToString("F1")+" п.п."+(w.Docked?"   •   На базе":""),x,493,Color.Gold,body);
  if(!r.still){
   g.DrawLine(Pens.SlateGray,x,462,x+506,462);
   for(int i=0;i<a.N;i++){int h=a.z[i]*27/127;g.FillRectangle(h>0?Brushes.Turquoise:Brushes.Coral,x+i*504/a.N,462-Math.Max(h,0),504/a.N-4,Math.Abs(h));}
   Txt(g,"Действие "+a.action+"     •     CRC весов "+a.hash.ToString("X4")+"     •     "+(mode.SelectedIndex==1?"МК + ПК":"ПК"),x,517,mint,body);
  }
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var form=new App();
  if(args.Length>0&&args[0]=="--smoke")form.Shown+=delegate{form.BeginInvoke((Action)delegate{form.next.PerformClick();if(form.r.brain.step!=1)throw new Exception(form.status.Text);using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,form.ClientRectangle);bmp.Save(Path.Combine(Path.GetTempPath(),"gui.png"));}form.Close();});};
  Application.Run(form);
 }
}
