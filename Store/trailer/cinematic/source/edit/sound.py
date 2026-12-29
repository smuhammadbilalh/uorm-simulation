# Makes the campus sounds, lays them and the music on the beat grid, writes mix.wav and mix-nomusic.wav
import numpy as np,subprocess,os,json
SR=48000;B=60/129.96;TOTAL=154;N=int(TOTAL*B*SR);rng=np.random.default_rng(7);FF=os.environ['LOCALAPPDATA']+'/Microsoft/WinGet/Links/ffmpeg.exe'
def load(f):return np.frombuffer(subprocess.run([FF,'-v','error','-i','audio/'+f,'-f','f32le','-ac','2','-ar',str(SR),'-'],capture_output=True).stdout,'<f4').reshape(-1,2).astype('f8')
t_=lambda s:np.arange(int(s*SR))/SR
def band(x,lo,hi):
    X=np.fft.rfft(x);f=np.fft.rfftfreq(len(x),1/SR);X*=1/(1+(lo/np.maximum(f,1))**4)/(1+(f/hi)**4);return np.fft.irfft(X,len(x))
def noise(s,lo,hi):y=band(rng.standard_normal(int(s*SR)),lo,hi);return y/np.abs(y).max()
def sweep(x,f):                                   # low pass whose edge moves, in blocks
    out=np.zeros(len(x));a=0.;b=0.;c=1-np.exp(-2*np.pi*np.broadcast_to(f,len(x))/SR)
    x=x.tolist();c=c.tolist();o=[0.]*len(x)
    for i in range(len(x)):a+=c[i]*(x[i]-a);b+=c[i]*(a-b);o[i]=b
    return np.array(o)
def env(t,a,d):return np.minimum(1,t/a)*np.exp(-np.maximum(0,t-a)/d)
def room(x,s=1.6,wet=.35):                          # simple stereo hall
    n=int(s*SR);h=rng.standard_normal((n,2))*np.exp(-np.arange(n)/SR/(s/5))[:,None];h[:200]=0
    x=x if x.ndim==2 else np.stack([x,x],1);L=len(x)+n;m=1<<int(np.ceil(np.log2(L)));y=np.stack([np.fft.irfft(np.fft.rfft(x[:,k],m)*np.fft.rfft(band(h[:,k],120,6000),m),m)[:L] for k in (0,1)],1)
    y*=np.abs(x).max()/max(1e-9,np.abs(y).max());o=np.zeros((L,2));o[:len(x)]=x;return o*(1-wet)+y*wet
buses={'fx':np.zeros((N,2)),'mu':np.zeros((N,2))}
def put(x,beat,gain,bus='fx',lead=0,pan=0):
    x=x if x.ndim==2 else np.stack([x,x],1);x=x/max(1e-9,np.abs(x).max())*gain;x=x*np.array([min(1,1-pan),min(1,1+pan)]);i=int((beat*B-lead)*SR);j=max(0,-i);i=max(0,i);n=min(len(x)-j,N-i)
    if n>0:buses[bus][i:i+n]+=x[j:j+n]
def boom(s=2.6,f0=95,f1=34):t=t_(s);f=f1+(f0-f1)*np.exp(-t/.09);x=np.sin(2*np.pi*np.cumsum(f)/SR)*env(t,.003,.75);x+=.5*noise(s,40,900)*env(t,.002,.12);return room(np.tanh(2.2*x),2.4,.3)
def riser(s):
    t=t_(s);u=t/s;x=noise(s,300,9000)*u**2.4;x=sweep(x,300+7500*u**2)*2;f=110*2**(2*u**1.5);x+=.35*np.sin(2*np.pi*np.cumsum(f)/SR)*u**2+.25*np.sin(2*np.pi*np.cumsum(f*1.503)/SR)*u**2;return room(x,1.0,.25)
def rumble(s):t=t_(s);u=t/s;return room(np.tanh(3*noise(s,28,170)*np.sin(np.pi*u)**.7+.35*noise(s,300,2600)*np.sin(np.pi*u)*(rng.random(len(t))>.4)),1.8,.3)
def stone():t=t_(.7);x=np.sin(2*np.pi*(52+60*np.exp(-t/.03))*t)*env(t,.002,.14)+.6*noise(.7,150,2400)*env(t,.002,.045);return room(np.tanh(2*x),1.2,.25)
def bird():
    o=np.zeros(int(1.2*SR));p=0;base=rng.uniform(2600,4300)
    for _ in range(rng.integers(2,6)):
        s=rng.uniform(.05,.13);t=t_(s);f=base*(1+rng.uniform(-.12,.12)+rng.uniform(-.25,.25)*t/s+.03*np.sin(2*np.pi*38*t));y=np.sin(2*np.pi*np.cumsum(f)/SR)*np.sin(np.pi*t/s)**1.4;i=int(p*SR);y=y[:max(0,len(o)-i)];o[i:i+len(y)]+=y;p+=s+rng.uniform(.03,.10)
    return room(o,1.8,.45)
def drone(s,speed):                                  # four motors, pitch follows speed
    t=t_(s);v=np.interp(t,[a for a,_ in speed],[b for _,b in speed]);x=0
    for k,d in enumerate((1,1.013,.988,1.021)):
        ph=2*np.pi*np.cumsum((150+150*v)*d)/SR
        x=x+sum(np.sin(ph*h+k)/h**.9 for h in (1,2,3,4,6))
    x=x/6+noise(s,500,5000)*.35*v;l=.5+.5*np.sin(2*np.pi*.33*t);return np.stack([x*(.75+.25*l),x*(1-.25*l)],1)*(.35+.65*v)[:,None]
def car(s):
    t=t_(s);u=t/s;f=58+46*u;ph=2*np.pi*np.cumsum(f)/SR;x=sum(np.sin(ph*h+h)/h for h in (1,2,3,4,5,8))*(.8+.2*np.sin(ph/2));x=np.tanh(x*.8)+.7*noise(s,200,2600)*(.4+.6*u);return x*np.minimum(1,t/.4)*np.minimum(1,(s-t)/.5)
def rain(s):return np.stack([noise(s,500,9000),noise(s,500,9000)],1)*.8+np.stack([(rng.random(int(s*SR))>.9995)*1.]*2,1)*.4
def lights():t=t_(1.8);x=noise(1.8,900,7000)*env(t,.001,.02)+np.sin(2*np.pi*68*t)*env(t,.002,.2);x+=.12*np.sign(np.sin(2*np.pi*100*t))*np.exp(-t/.5);return room(x,2.2,.4)
def shimmer():
    t=t_(3.5);x=sum(np.sin(2*np.pi*f*t+k)*np.exp(-t/(.9+.2*k))*(t>k*.055) for k,f in enumerate((659.3,987.8,1318.5,1975.5,2637)));return room(x,3,.55)
def pad(s,notes):t=t_(s);x=sum(np.sin(2*np.pi*f*d*t+k)*(1+.2*np.sin(2*np.pi*.2*t+k)) for k,(f,d) in enumerate([(f,d) for f in notes for d in (.997,1,1.004)]));return room(x*np.sin(np.pi*np.minimum(1,t/s))**.8,3,.6)
sfx={n:load(n+'.mp3') for n in ('click-camera','transition-soft','transition-snap','swoosh-quick','whoosh-fast','impact-cine')}
def hit(n,beat,g):x=sfx[n];e=np.abs(x).sum(1);e=np.convolve(e,np.ones(480)/480,'same');put(x,beat,g,lead=np.argmax(e)/SR)
if __name__=='__main__':
    # dawn at the gate: wind, birds, one deep note in E minor under the music
    s=17*B;w=np.stack([noise(s,120,900),noise(s,120,900)],1)*(np.sin(np.pi*t_(s)/s)**.6)[:,None];put(w,0,.05)
    for b,p in ((.8,-.5),(2.3,.6),(3.1,-.2),(5.2,.4),(7.6,-.6),(9.4,.2),(11.5,-.3)):put(bird(),b,rng.uniform(.05,.09),pan=p)
    put(pad(16*B,(82.4,123.5,164.8,246.9)),0,.13);put(boom(3.4,60,30),4,.34);hit('whoosh-fast',14,.22)
    put(noise(5*B,2500,9000)*(.5+.5*np.sign(np.sin(2*np.pi*9*t_(5*B))))*np.sin(np.pi*t_(5*B)/(5*B)),14.6,.028)      # pencil on paper
    put(rumble(13*B),22,.42)
    for b in (24.3,25.2,26,27.1,28,29.2,30.4,31.6):put(stone(),b,rng.uniform(.16,.26),pan=rng.uniform(-.5,.5))
    for k in range(4):put(stone(),36+(.15+.23*k+.45)/B,.42,pan=-.4+.27*k)
    for k in range(5):put(stone(),45+(.1+.16*k+.45)/B,.42,pan=-.4+.2*k)
    put(car(9*B+.3),45,.17);hit('swoosh-quick',45,.2);hit('swoosh-quick',36,.2)
    put(drone(6*B,((0,.35),(1.7,.75),(6*B,1))),54,.12);hit('whoosh-fast',54+2.55/B,.42)
    for b in (60,61.5,63,64.5):hit('transition-snap',b,.24);put(boom(1.1,80,45),b,.26)
    r=riser(8*B);put(r[:int(8*B*SR)],58.05,.4)
    # the drop: everything stops, then lands
    put(boom(4,130,30),68,.85);hit('impact-cine',68,.5)
    put(drone(32*B,((0,.8),(1.5,1),(3.4,1),(5.3,.72),(7.1,.9),(8.8,.85),(11,.6),(13,.4),(32*B,.3))),68,.10)
    hit('whoosh-fast',68+1.9/B,.5);hit('whoosh-fast',68+5.3/B,.2);hit('whoosh-fast',68+7.9/B,.32);hit('transition-soft',68+11/B,.2)
    hit('swoosh-quick',100,.25);x=noise(16*B,6000,12000)*(np.sin(2*np.pi*4/B*t_(16*B)/2)>.93);put(x,100,.02)
    s=8.6*B;x=rain(s);u=t_(s);x*=(np.minimum(1,u/.15)*np.minimum(1,(s-u)/.4))[:,None];put(x,116,.16);put(room(np.tanh(3*noise(3.2,30,220)*env(t_(3.2),.05,.9)),3,.4),116,.46)     # rain and thunder
    for b in (124,128):hit('transition-snap',b,.26)
    put(pad(6*B,(82.4,123.5,164.8)),131.5,.12);put(riser(2*B)[:int(2*B*SR)],134,.16)
    for k in range(5):put(lights(),136+k*.06/B,.24,pan=-.4+.2*k)
    put(boom(4.4,110,29),136,.75);hit('impact-cine',136,.36);put(shimmer(),142.2,.13);hit('transition-soft',141.6,.16)
    # music: the quiet part, the build, the drop played twice, the real ending
    m=load('cat-walk.mp3');st=lambda b:int((.0432+b*B-.015)*SR);X=int(.012*SR)
    def seg(a,b,at,gain):
        x=m[st(a)-X:st(b)+X].copy();f=np.linspace(0,1,2*X)[:,None];x[:2*X]*=f;x[-2*X:]*=f[::-1];i=int(at*B*SR)-X;n=min(len(x),N-i);buses['mu'][i:i+n]+=x[:n]*gain
    seg(128,192,4,1);seg(192,224,68,1);seg(192,246,100,1)
    g=np.interp(np.arange(N)/SR/B,[0,4,8,65.4,66.2,67.8,67.97,131.8,132.4,135.7,135.98,146,154],[0,0,1.15,1.15,.22,.10,.9,.9,.55,.4,.9,.9,0]);g[int(68*B*SR)-int(.02*SR):int(66*B*SR)]=g[int(68*B*SR)-int(.02*SR):int(66*B*SR)]
    mu=buses['mu']*g[:,None];end=np.interp(np.arange(N)/SR/B,[0,150,153.8],[1,1,0])[:,None]
    import wave
    for name,x in (('mix-nomusic',buses['fx']),('mix',buses['fx']*.92+mu*.62)):
        x=x*end;x=np.tanh(x*1.05);w=wave.open('audio/'+name+'.wav','wb');w.setparams((2,2,SR,0,'NONE',''));w.writeframes((np.clip(x*.89,-1,1)*32767).astype('<i2').tobytes());w.close();print(name,'peak %.2f rms %.3f'%(np.abs(x).max(),np.sqrt((x**2).mean())))
        e=[np.sqrt((x[int(b*B*SR):int((b+2)*B*SR)]**2).mean()) for b in range(0,TOTAL,2)];print(' '.join('%d:%.2f'%(i*2,v) for i,v in enumerate(e)))
