import os,pty,subprocess as sp,select,tty,sys
for n in ('4','8','16'):
 m,s=pty.openpty()
 tty.setraw(s)
 fw=sp.Popen(['/tmp/test'+n],stdin=sp.PIPE,stdout=sp.PIPE)
 pc=sp.Popen(['mono','/tmp/link.exe',os.ttyname(s),n])
 count=0
 lost=set()
 while pc.poll() is None:
  if not select.select([m],[],[],.9)[0]:continue
  buf=b''
  while len(buf)<16:buf+=os.read(m,16-len(buf))
  fw.stdin.write(buf);fw.stdin.flush()
  if not select.select([fw.stdout],[],[],1)[0]:raise RuntimeError('No firmware response')
  reply=fw.stdout.read(16)
  count+=1
  if buf[2] and buf[2] not in lost:
   lost.add(buf[2]);continue
  os.write(m,reply)
 fw.terminate();os.close(m);os.close(s)
 assert pc.wait(timeout=4)==0 and lost=={1,2,3,4,5}
 print('Frames with retries:',count)
