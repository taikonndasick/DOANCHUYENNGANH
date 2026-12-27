"""Local HTTP verification. Provider key is generated in memory, never saved or printed."""
from pathlib import Path
import tempfile
import check_residence
import concurrent.futures, datetime, hashlib, hmac, html, http.cookiejar, json, os, re, secrets, subprocess, time, urllib.request, urllib.parse, urllib.error

root=Path(__file__).resolve().parents[2]
base='http://localhost:5303'
report_prefix = "Prorata" if os.environ.get("SEPAY_CHECK_REPORT_VARIANT") == "Prorata" else "Acceptance34"
report=json.loads((root / "docs" / "verification" / f"{report_prefix}_SePay.json").read_text(encoding='utf-8'))
invoice=int(os.environ.get('SEPAY_CHECK_INVOICE',report['demoInvoiceId']))
assembly=Path(os.environ.get('SEPAY_CHECK_BUILD',str(root/'bin'/'Release'/'net8.0')))/'QuanLyKTX.dll'
key=secrets.token_hex(32)
auth_mode=os.environ.get('SEPAY_CHECK_AUTH_MODE','Hmac')
env=os.environ.copy()
env.update({'ConnectionStrings__DefaultConnection':r'Server=TAIKONN\SQLEXPRESS;Database=QuanLyKTX_SePayTest_Acceptance34;Trusted_Connection=True;TrustServerCertificate=True',
 'ASPNETCORE_ENVIRONMENT':'Development','SePay__Enabled':'true','SePay__Mode':'Test','SePay__LiveConfirmed':'false',
 'SePay__AllowedDatabase':'QuanLyKTX_SePayTest_Acceptance34','SePay__BankCode':'TPB','SePay__Gateway':'TPBank',
 'SePay__AccountNumber':'000000123456','SePay__AccountName':'KTX TEST ONLY','SePay__WebhookKey':key,'SePay__AuthenticationMode':auth_mode,
 'Gemini__Enabled':'false','Logging__LogLevel__Default':'Warning','Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command':'Warning'})
results=[]
def check(name,condition):
    if not condition: raise AssertionError(name)
    results.append({'name':name,'passed':True});print('PASS '+name,flush=True)
def client():return urllib.request.build_opener(urllib.request.ProxyHandler({}),urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
def request(opener,path,data=None,headers=None):
    req=urllib.request.Request(base+path,data=data,headers=headers or {})
    try:
        with opener.open(req,timeout=20) as r:return r.status,r.read().decode('utf-8'),r.url,dict(r.headers)
    except urllib.error.HTTPError as e:return e.code,e.read().decode('utf-8'),e.url,dict(e.headers)
def token(body):
    for tag in re.findall(r'<input\b[^>]+>',body):
        if 'name="__RequestVerificationToken"' in tag:
            return html.unescape(re.search(r'value="([^"]+)"',tag).group(1))
    raise AssertionError('No anti-forgery token in rendered HTML')
def post(opener,path,values):return request(opener,path,urllib.parse.urlencode(values).encode(),{'Content-Type':'application/x-www-form-urlencoded'})
def login(name,password):
    c=client();_,body,_,_=request(c,'/Auth/Login')
    status,body,url,_=post(c,'/Auth/Login',{'Username':name,'Password':password,'__RequestVerificationToken':token(body)})
    check('login '+name,status==200 and '/Auth/Login' not in url)
    return c
anonymous=client()
try:
    with urllib.request.build_opener(urllib.request.ProxyHandler({})).open(base,timeout=1):
        raise RuntimeError('Port 5303 already in use; refusing to test an unidentified server.')
except urllib.error.URLError:pass

log=(root.parent/'sepay-http-check.log').open('w',encoding='utf-8')
isolated_uploads = tempfile.TemporaryDirectory(prefix="ktx-acceptance34-")
env["ASPNETCORE_WEBROOT"] = isolated_uploads.name
process=subprocess.Popen(['dotnet',str(assembly),'--urls',base],cwd=root,env=env,stdout=log,stderr=subprocess.STDOUT,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
try:
    for _ in range(80):
        if process.poll() is not None:raise RuntimeError('Test web exited; see local startup log')
        try:
            status,_,_,_=request(anonymous,'/Auth/Login')
            if status==200:break
        except (OSError,urllib.error.URLError):time.sleep(.5)
    else:raise TimeoutError('Web did not start')
    check('anonymous student endpoint requires sign-in','/Auth/Login' in request(anonymous,'/User/BankPayment/Status/1')[2])
    student=login('sepay.student','Portal@2026!')
    status,body,_,_=request(student,f'/User/Invoice/Details/{invoice}')
    check('invoice renders bank-payment form without card/CVV collection',status==200 and 'BankPayment/Create' in body and 'cardCvv' not in body and 'qr-fake' not in body)
    csrf=token(body)
    check('checkout requires anti-forgery token',post(student,'/User/BankPayment/Create',{'invoiceId':invoice})[0]==400)
    check('legacy mock payment endpoint is disabled',post(student,'/User/Invoice/ProcessPayment',{'invoiceId':invoice,'__RequestVerificationToken':csrf})[0]==410)
    status,body,url,headers=post(student,'/User/BankPayment/Create',{'invoiceId':invoice,'__RequestVerificationToken':csrf})
    check('sandbox checkout renders without usable live QR',status==200 and 'KTXT' in body and 'qr.sepay.vn/img' not in body)
    payment_id=int(re.search(r'/BankPayment(?:/Index)?/(\d+)',url).group(1))
    code=re.search(r'KTXT[A-F0-9]{16}',body).group(0)
    check('checkout response prevents browser/proxy caching','no-store' in headers.get('Cache-Control',''))
    s,b,_,_=request(student,f'/User/BankPayment/Status/{payment_id}')
    check('opening checkout leaves invoice unpaid',s==200 and json.loads(b)['invoiceStatus']=='Unpaid')
    other=login('sepay.other','Portal@2026!')
    check('another student cannot view payer session',request(other,f'/User/BankPayment/Index/{payment_id}')[0]==404)
    check('another student cannot poll payer status',request(other,f'/User/BankPayment/Status/{payment_id}')[0]==404)
    check('another student cannot open private invoice',request(other,f'/User/Invoice/Details/{invoice}')[0]==404)
    other_csrf=token(request(other,'/User/Invoice/Index')[1]) if '__RequestVerificationToken' in request(other,'/User/Invoice/Index')[1] else token(request(other,'/Auth/ChangePassword')[1])
    check('another student cannot create session for private invoice',post(other,'/User/BankPayment/Create',{'invoiceId':invoice,'__RequestVerificationToken':other_csrf})[0]==404)
    staff=login('sepay.staff','Portal@2026!')
    staff_response=request(staff,'/Admin/Payment/Reconciliation')
    check('technician cannot read bank reconciliation',staff_response[0]==403 or '/Auth/AccessDenied' in staff_response[2])
    event_id=int(time.time()*1000000)
    payload={'id':event_id,'gateway':'TPBank','accountNumber':'000000123456','transferType':'in','transferAmount':9999,'content':code,'referenceCode':'LOCAL-HTTP-TEST'}
    def webhook(payload,auth=True,path='/api/payments/sepay/test'):
        headers={'Content-Type':'application/json'}
        body=json.dumps(payload).encode()
        if auth and auth_mode=='Hmac':
            timestamp=str(int(time.time()))
            headers['X-SePay-Timestamp']=timestamp
            headers['X-SePay-Signature']='sha256='+hmac.new(key.encode(),timestamp.encode()+b'.'+body,hashlib.sha256).hexdigest()
        elif auth:headers['Authorization']='Apikey '+key
        return request(client(),path,body,headers)
    check('HTTP webhook rejects missing key',webhook(payload,False)[0]==401)
    if auth_mode=='Hmac':
        original=json.dumps(payload).encode()
        timestamp=str(int(time.time()))
        signed={'Content-Type':'application/json','X-SePay-Timestamp':timestamp,'X-SePay-Signature':'sha256='+hmac.new(key.encode(),timestamp.encode()+b'.'+original,hashlib.sha256).hexdigest()}
        changed=json.dumps(dict(payload,transferAmount=10000)).encode()
        check('HTTP HMAC rejects payload changed after signing',request(client(),'/api/payments/sepay/test',changed,signed)[0]==401)
        timestamp=str(int(time.time())-301)
        signed['X-SePay-Timestamp']=timestamp
        signed['X-SePay-Signature']='sha256='+hmac.new(key.encode(),timestamp.encode()+b'.'+original,hashlib.sha256).hexdigest()
        check('HTTP HMAC rejects correctly signed expired request',request(client(),'/api/payments/sepay/test',original,signed)[0]==401)
    check('HTTP webhook rejects live route on sandbox',webhook(payload,path='/api/payments/sepay/live')[0]==503)
    bad=dict(payload,id=0)
    check('HTTP webhook rejects invalid provider ID',webhook(bad)[0]==400)
    check('HTTP mismatched amount is durably accepted for review',webhook(payload)[0]==201)
    b=json.loads(request(student,f'/User/BankPayment/Status/{payment_id}')[1])
    check('mismatched transfer does not settle invoice',b['invoiceStatus']=='Unpaid' and b['paymentStatus']=='Review')
    correct=dict(payload,id=event_id+1,transferAmount=10000)
    check('HTTP exact transfer accepted',webhook(correct)[0]==201)
    b=json.loads(request(student,f'/User/BankPayment/Status/{payment_id}')[1])
    check('student sees paid after verified webhook',b['invoiceStatus']=='Paid' and b['paymentStatus']=='Success')
    concurrent=list(concurrent.futures.ThreadPoolExecutor(max_workers=6).map(lambda _:webhook(correct)[0],range(6)))
    check('six concurrent HTTP retries all acknowledged',all(s==201 for s in concurrent))
    admin=login('admin','Admin@123')
    status,body,_,_=request(admin,'/Admin/Payment/Reconciliation')
    check('admin reconciliation page renders matched and mismatched receipts',status==200 and code in body and str(event_id) in body and str(event_id+1) in body)
    status,body,_,_=request(admin,'/Admin/Payment/Reconciliation?status=CanDoiSoat')
    check('review filter excludes successful event',status==200 and str(event_id) in body and str(event_id+1) not in body)
    admin_csrf=token(request(admin,f'/Admin/Invoice/Details/{invoice}')[1])
    check('admin cannot confirm paid invoice again',post(admin,'/Admin/Invoice/ConfirmPaid',{'id':invoice,'__RequestVerificationToken':admin_csrf})[0]==409)
    check('payment edit endpoint cannot change financial evidence',post(admin,'/Admin/Payment/Edit',{'id':payment_id,'Id':payment_id,'Status':'Failed','__RequestVerificationToken':admin_csrf})[0]==409)
    check('payment delete endpoint cannot remove financial evidence',post(admin,'/Admin/Payment/Delete',{'id':payment_id,'__RequestVerificationToken':admin_csrf})[0]==409)
    check_residence.run(check, client, request, post, token, login, webhook, admin)
    target = root / "docs" / "verification" / f"{report_prefix}_SePay_HTTP_{auth_mode}.json"
    target.write_text(json.dumps({'database':'QuanLyKTX_SePayTest_Acceptance34','authenticationMode':auth_mode,'executedAt':datetime.datetime.now(datetime.timezone.utc).isoformat(),'passed':len(results),'providerNetworkTested':False,'results':results},ensure_ascii=False,indent=2),encoding='utf-8')
    print(f'Passed {len(results)} HTTP checks. No external provider request was sent.',flush=True)
finally:
    process.terminate()
    try:process.wait(timeout=10)
    except subprocess.TimeoutExpired:process.kill();process.wait()
    log.close()
