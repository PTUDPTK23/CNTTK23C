from pathlib import Path
from threading import Thread
import os, subprocess as sp, sys, time, json, base64, http.client, urllib.parse, re
import tkinter as tk
from PIL import ImageGrab

base=Path(__file__).resolve().parent.parent
edu=base/'EventDrivenNotificationSystem'
pub=base/'PubSubDemo'
out=Path(os.getenv('B7_OUTPUT',base/'anh-chay-lai'))
out.mkdir(exist_ok=True,parents=True)
try:
    sha=sp.check_output(['git','rev-parse','--short','HEAD'],cwd=base,text=True,stderr=sp.DEVNULL).strip()
except (OSError,sp.CalledProcessError):
    sha='ZIP'
os.environ.update(DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',NO_PROXY='localhost,127.0.0.1',
                  Logging__LogLevel__Default='Warning',RabbitMQ__HostName='127.0.0.1')
log=[]
procs=[]
class Proc:
    def __init__(self,name,*args,rest=False):
        self.name=name
        self.lines=[]
        cwd=(pub if name.startswith('Event') else edu)/'src'/name
        env=dict(os.environ,EnableRestDemo=str(rest))
        if name.endswith('.Api'):
            env['ASPNETCORE_URLS']='http://localhost:'+('5200' if name=='Submission.Api' else '5300')
        cmd=['dotnet',f'bin/Debug/net10.0/{name}.dll',*args]
        self.cmd=' '.join(cmd)
        self.p=sp.Popen(cmd,stdout=sp.PIPE,stderr=sp.STDOUT,cwd=cwd,env=env,
                        text=True,encoding='utf8',errors='replace',creationflags=sp.CREATE_NO_WINDOW)
        procs.append(self)
        self.t=Thread(target=self.stream,daemon=True)
        self.t.start()
    def stream(self):
        for line in self.p.stdout:
            self.lines.append(line.rstrip())
            log.append(f'[{self.name}] {line.rstrip()}')
    def stop(self):
        if self.p.poll() is None: self.p.terminate()
        self.p.wait(timeout=5)
        self.t.join(timeout=2)
    def wait(self,code=0):
        actual=self.p.wait(timeout=28)
        self.t.join(timeout=2)
        assert actual==code,(actual,self.lines[:6])
        return self
    def ready(self,key='Dang nghe',timeout=12):
        until(lambda:key in '\n'.join(self.lines),timeout)
        return self
    def panel(self,start=0):
        return self.name,'> '+self.cmd+'\n\n'+'\n'.join(self.lines[start:])

def until(fn,timeout=8):
    end=time.monotonic()+timeout
    while time.monotonic()<end:
        try:
            if fn():return
        except (OSError,http.client.HTTPException): pass
        time.sleep(.15)
    raise RuntimeError('Timeout: '+str(log[-8:]))
def request(port,path,method='GET',data=None):
    h=http.client.HTTPConnection('127.0.0.1',port,timeout=4)
    headers={'Content-Type':'application/json'}
    if port==15672:headers['Authorization']='Basic '+base64.b64encode(b'guest:guest').decode()
    h.request(method,path,data,headers)
    r=h.getresponse()
    body=r.read().decode()
    h.close()
    return r.status,body
def mq(path):
    code,body=request(15672,'/api/'+path)
    assert code==200,(path,code)
    return json.loads(body)
def show(name,title,*panels,cols=2):
    w=tk.Tk()
    w.title('Bài 7 | Kiểm thử tích hợp')
    w.configure(bg='#0c1828')
    w.geometry('1500x'+('810' if len(panels)>2 or cols==1 else '655')+'+0+0')
    def heading(s,f,c,pad):
        tk.Label(w,text=s,bg='#0c1828',fg=c,font=('Segoe UI',-f,'bold'),anchor='w').pack(fill='x',padx=23,pady=pad)
    heading('BÀI 7    /    '+name+'     •     '+title,25,'#f1f6fc',(14,2))
    heading(str(base)+'     |     Git '+sha+'     |     '+time.strftime('%d/%m/%Y   %H:%M:%S'),16,'#8fdad5',(1,10))
    grid=tk.Frame(w,bg='#0c1828')
    grid.pack(expand=True,fill='both',padx=14,pady=(0,12))
    controls=[]
    for i,panel in enumerate(panels):
        a,b=panel.panel() if isinstance(panel,Proc) else panel
        box=tk.Frame(grid,bg='#14273b')
        row,col=divmod(i,cols)
        grid.rowconfigure(row,weight=1,uniform='r')
        grid.columnconfigure(col,weight=1,uniform='c')
        box.grid(row=row,column=col,sticky='nsew',padx=6,pady=6)
        tk.Label(box,text=a,bg='#203b55',fg='#8bf0d9',font=('Segoe UI',-18,'bold'),anchor='w',padx=14,pady=7).pack(fill='x')
        t=tk.Text(box,font=('Consolas',-16),bg='#14273b',fg='#eef4fa',wrap='word',padx=14,pady=11,height=1,width=1,bd=0)
        t.pack(fill='both',expand=True)
        t.insert('end',b)
        t.configure(state='disabled')
        controls.append(t)
    w.update()
    for t in controls:
        for size in range(15,11,-1):
            if t.yview()[1]>=.999:break
            t.configure(font=('Consolas',-size))
            w.update()
        if t.yview()[1]<.999: print('Overflow',name,t.yview(),flush=True)
    w.update()
    image=ImageGrab.grab(window=w.winfo_id())
    assert image.getbbox()
    image.save(out/(name+'.png'))
    w.destroy()
    print('Captured',name,flush=True)

def manage(name,fragment,expect):
    if not os.getenv('B7_BROWSER'):return
    path=Path(__file__).with_name('management.cjs')
    result=sp.run(['node',str(path),name,fragment,expect,str(out/(name+'.png'))],
        capture_output=True,text=True,errors='replace',timeout=35)
    if result.returncode:print('Management',name,result.stderr[:500],flush=True)
    else:print('Captured management',name,flush=True)

def demo():
    overview=mq('overview')
    assert overview['node']=='rabbit@rmq-dtc245200225'
    show('B1a','RabbitMQ trên Windows',('RabbitMQ Management  •  GET /api/overview',json.dumps(
        {k:overview[k] for k in ['node','rabbitmq_version','erlang_version','management_version']},indent=2)),
        ('RabbitMQ Server  •  Windows',Path(os.getenv('B7_LOG')).read_text(encoding='utf-8',errors='replace') if os.getenv('B7_LOG') else str(overview['listeners'])))
    manage('B1','','rabbit@rmq-dtc245200225')
    lost=Proc('EventPublisher','order.created','3').wait()
    def sub(key,*opts):return Proc('EventSubscriber',key,*opts).ready()
    a,b,c=sub('order.*'),sub('user.*'),sub('#')
    p=Proc('EventPublisher').wait()
    time.sleep(.6)
    counts=[sum('Nhan:' in line for line in x.lines) for x in (a,b,c)]
    assert counts==[3,2,5],counts
    print('B2',counts,flush=True)
    show('B2','Phân phối 5 sự kiện theo chủ đề',p,a,b,c)
    bindings=mq('exchanges/%2F/demo.events/bindings/source')
    assert sorted(x['routing_key'] for x in bindings)==['#','order.*','user.*']
    show('B3a','demo.events  /  RabbitMQ Management API',('GET /api/exchanges/%2F/demo.events/bindings/source',
        overview['node']+'\n\n'+'\n\n'.join(json.dumps({k:x[k] for k in ['source','routing_key','destination']},indent=2) for x in bindings)),cols=1)
    manage('B3','exchanges/%2F/demo.events','demo.subscriber.order.star')
    second=Proc('EventSubscriber','order.*')
    second.p.wait(timeout=7)
    second.t.join()
    assert 'RESOURCE_LOCKED' in '\n'.join(second.lines)
    v=Proc('EventPublisher','v2').wait()
    a.ready('v2.0')
    show('CD1','Hợp đồng v2 và hàng đợi exclusive',v,a,('Thử mở trùng order.*',second.cmd+'\n'+'\n'.join(second.lines[:3])),lost)
    for proc in (a,b,c):proc.stop()
    a,d,c=sub('order.*'),sub('order.#'),sub('#')
    p=Proc('EventPublisher','order.created.v2').wait()
    d.ready('order.created.v2')
    c.ready('order.created.v2')
    time.sleep(.8)
    assert 'Nhan:' not in '\n'.join(a.lines)
    show('PT1','Khóa ba cấp  /  order.created.v2',p,a,d,c)
    print(p.lines,flush=True)
    for proc in (a,d,c):proc.stop()
    for case,options in [('PT4a',[]),('PT4b',['--no-dedup'])]:
        a=sub('order.*',*options)
        p=Proc('EventPublisher','dup').wait()
        time.sleep(.6)
        s='\n'.join(a.lines)
        print(case,s,flush=True)
        assert s.count('Nhan:')==(2 if options else 1)
        assert ('Bo qua trung lap' in s)==(not options)
        show(case,'Gửi hai lần cùng EventId',p,a)
        a.stop()

def system_test():
    script=(edu/'requests.http').read_text(encoding='utf-8')
    sections=script.split('### ')[1:]
    responses=[]
    def send(number,id=22501):
        section=sections[number-1]
        s=section.replace('{{api}}','http://localhost:5200').replace('{{noti}}','http://localhost:5300').replace('{{id}}',str(id))
        method,url=re.search(r'^(GET|POST) (.+)$',s,re.M).groups()
        path=urllib.parse.urlsplit(url)
        data=s.partition('\n\n')[2].strip() or None
        code,body=request(path.port,path.path+('?'+path.query if path.query else ''),method,data)
        expected=int(re.search(r'# Mong đợi: (\d+)',s).group(1))
        print(number,code,body[:190] if number!=9 else 'negotiate',flush=True)
        assert code==expected,(number,code,body[:200])
        responses.append((number,code))
        return body
    q='queues/%2F/edusubmit.notifications.submission-graded'
    def noti(rest=False):
        proc=Proc('Notification.Api',rest=rest).ready()
        until(lambda:request(5300,'/')[0]==200)
        return proc
    api=Proc('Submission.Api')
    until(lambda:request(5200,'/')[0]==200,15)
    n=noti()
    worker=Proc('Grading.Worker').ready('dang nghe')
    analytics=Proc('Analytics.Worker').ready('dang nghe')
    client=Proc('Submission.RealtimeClient').wait()
    print('B4',client.lines,flush=True)
    assert 'SignalR: submission 22501 da cham xong, score=8' in '\n'.join(client.lines)
    show('B4','Nộp bài và nhận điểm qua SignalR',api,n,worker,client)
    analytics.ready('da nhan 1 bai, da cham 1 bai')
    show('B7','Analytics.Worker  /  hai loại sự kiện',analytics,client)
    conns=mq('connections')
    conntext='\n\n'.join(x['client_properties'].get('connection_name','')+'    '+x['state'] for x in conns)
    assert all(name+'-dtc245200225' in conntext for name in ['Grading.Worker','Notification.Api','Analytics.Worker'])
    show('B5a','Kết nối RabbitMQ',('GET /api/connections',mq('overview')['node']+'\n\n'+conntext),cols=1)
    manage('B5','connections','Grading.Worker-dtc245200225')
    send(1)
    owner=send(2)
    assert json.loads(owner)['student']=='dtc245200225'
    accepted=send(3)
    id=json.loads(accepted)['submissionId']
    assert id==22502 and json.loads(accepted)['status']=='Processing'
    time.sleep(3)
    status=send(4,id)
    result=send(5,id)
    assert json.loads(status)=={'submissionId':id,'status':'Processing'}
    assert json.loads(result)['submissionId']==id and json.loads(result)['studentId']=='dtc245200225'
    assert json.loads(result)['status']=='Graded' and json.loads(result)['score']==8
    send(6);send(7);send(8)
    hub=json.loads(send(9))
    assert hub['connectionId'] and hub['availableTransports']
    show('B6','requests.http  /  đối chiếu hai API',('requests.http · ca 4 và 5','@id = '+str(id)+'\n\n'+'\n'.join(sections[3:5])+'\n\n'+'\n'.join('Ca %d   HTTP %d'%x for x in responses)),('HTTP 200  /  GET :5300/ và các ca 4, 5',owner+'\n\nGET :5200/api/submissions/'+str(id)+'\n'+status+'\n\nGET :5300/api/submissions/'+str(id)+'/notifications\n'+json.dumps(json.loads(result),indent=2)))

    n.stop()
    until(lambda:mq(q)['consumers']==0)
    ids=[json.loads(send(3))['submissionId'] for i in range(2)]
    until(lambda:mq(q)['messages_ready']==2 and mq(q)['consumers']==0,14)
    queue=mq(q)
    fields={k:queue[k] for k in ['name','node','durable','messages_ready','messages_unacknowledged','consumers']}
    print('PT2',ids,fields,flush=True)
    show('PT2a','Tạm dừng Notification.Api',worker,('GET /api/'+q,json.dumps(fields,indent=2)))
    manage('PT2-Queues','queues/%2F/edusubmit.notifications.submission-graded','Ready')
    n=noti()
    for num in ids:n.ready(f'submission {num} score=')
    until(lambda:mq(q)['messages_ready']==0 and mq(q)['consumers']==1,10)
    show('PT2b','Mở lại Notification.Api',n,('GET /api/'+q,json.dumps({k:mq(q)[k] for k in fields},indent=2)))
    worker.stop()
    bad=Proc('Grading.Worker','--wrong-key').ready('dang nghe')
    client=Proc('Submission.RealtimeClient').wait(2)
    assert any('Da phat event submission.grade.' in row for row in bad.lines)
    assert request(5300,'/api/submissions/22505/notifications')[0]==404
    assert 'Qua thoi gian' in '\n'.join(client.lines)
    print('PT3',bad.lines,client.lines,flush=True)
    source=(edu/'src/Grading.Worker/Program.cs').read_text(encoding='utf8')
    show('PT3','Routing key thiếu chữ d',bad,client,('Grading.Worker / Program.cs','\n'.join(
        line for line in source.splitlines() if '--wrong-key' in line or 'BasicPublishAsync' in line)),n)
    bad.stop()
    n.stop()
    rest=Proc('Grading.Worker','--rest').ready('dang nghe')
    n=noti(True)
    client=Proc('Submission.RealtimeClient').wait()
    rest.ready('POST /notify -> 200')
    n.stop()
    last=json.loads(send(3))['submissionId']
    rest.ready('POST /notify loi',15)
    show('BT4','Gọi trực tiếp khi API hoạt động và khi tắt',rest,client)
    print('BT4',rest.lines,flush=True)
    path=edu/'src/Notification.Api/notifications.jsonl'
    lines=path.read_text(encoding='utf8').splitlines()
    events=[json.loads(x) for x in lines]
    assert [x['SubmissionId'] for x in events[-5:]]==[22501,22502,*ids,last-1]
    show('BT3','Nhật ký thông báo',('Notification.Api / notifications.jsonl  •  5 dòng cuối','\n\n'.join(lines[-5:])),cols=1)
    print('OK: 9 HTTP, SignalR, Analytics, PT2, PT3, BT3, BT4',flush=True)

if __name__=='__main__':
    try:
        if 'demo' in sys.argv:demo()
        if 'edu' in sys.argv:system_test()
    finally:
        for proc in procs:proc.stop()
