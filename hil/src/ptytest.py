import os,pty,subprocess as sp,select,tty
m,s=pty.openpty()
tty.setraw(s)
fw=sp.Popen(['/tmp/test8'],stdin=sp.PIPE,stdout=sp.PIPE)
pc=sp.Popen(['mono','/tmp/link.exe',os.ttyname(s)])
count=0
while pc.poll() is None:
 if not select.select([m],[],[],2)[0]:break
 buf=b''
 while len(buf)<16:buf+=os.read(m,16-len(buf))
 fw.stdin.write(buf);fw.stdin.flush()
 reply=fw.stdout.read(16)
 count+=1
 if count==3:continue
 os.write(m,reply)
fw.terminate()
assert pc.wait(timeout=4)==0 and count>5
print('Frames, including lost reply and retry:',count)
