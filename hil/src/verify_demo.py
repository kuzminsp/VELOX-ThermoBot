# Run after check.sh, with Mono and a POSIX pseudo-terminal.
import os,pty,subprocess as sp,select,tty,pathlib,csv
P=pathlib.Path
m,s=pty.openpty()
tty.setraw(s)
fw=sp.Popen(['/tmp/test8'],stdin=sp.PIPE,stdout=sp.PIPE)
pc=sp.Popen(['mono','Evolution.exe',os.ttyname(s),'demo'],stdout=sp.PIPE,text=True)
count=0
lost=set()
try:
 while pc.poll() is None:
  if not select.select([m],[],[],.5)[0]:continue
  buf=b''
  while len(buf)<16:buf+=os.read(m,16-len(buf))
  fw.stdin.write(buf);fw.stdin.flush()
  if not select.select([fw.stdout],[],[],2)[0]:raise RuntimeError('No firmware response')
  reply=fw.stdout.read(16)
  count+=1
  if buf[2] and buf[2] not in lost:
   lost.add(buf[2]);continue
  os.write(m,reply)
 assert pc.wait()==0 and lost=={1,2,3,4,5}
 root=P(pc.stdout.readline().strip())
 def rows(path):
  return [{k:v for k,v in row.items() if k!='device'} for row in csv.DictReader(path.open())]
 assert rows(root/'test.csv')==rows(P('PC_demo/test.csv'))
 print(count,'frames OK',root)
finally:
 fw.terminate();pc.terminate();os.close(m);os.close(s)
