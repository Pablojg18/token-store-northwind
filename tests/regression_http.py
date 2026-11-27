"""Regresión HTTP. Ejecutar SOLO contra una BD desechable: crea cuentas y ventas.
TEST_BASE_URL, TEST_ADMIN_EMAIL y TEST_ADMIN_PASSWORD se leen del entorno.
TLS se valida por defecto. --insecure-local solo permite localhost.
"""
import concurrent.futures, http.cookiejar, json, os, re, ssl, sys, time, urllib.error, urllib.parse, urllib.request, uuid
BASE=os.environ.get('TEST_BASE_URL','https://localhost:7443').rstrip('/')
if '--insecure-local' in sys.argv:
    assert urllib.parse.urlparse(BASE).hostname in ('localhost','127.0.0.1'), 'Solo TLS local'
    TLS=ssl._create_unverified_context()
else: TLS=ssl.create_default_context()
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args,**kwargs): return None
class Client:
    def __init__(self):
        self.jar=http.cookiejar.CookieJar(); self.token=None
        self.http=urllib.request.build_opener(NoRedirect,urllib.request.HTTPCookieProcessor(self.jar),urllib.request.HTTPSHandler(context=TLS))
    def req(self,path,method='GET',body=None,bearer=True,extra=None):
        headers=dict(extra or {})
        if bearer and self.token: headers['Authorization']='Bearer '+self.token
        if path == '/api/auth/registro' and body is not None:
            body = {**dict(contacto='Audit',direccion='Calle prueba',ciudad='Morelia',pais='Mexico',telefono='5555555555'), **body}
        if body is not None: headers['Content-Type']='application/json'
        req=urllib.request.Request(BASE+path,data=None if body is None else json.dumps(body).encode(),headers=headers,method=method)
        try: response=self.http.open(req,timeout=30)
        except urllib.error.HTTPError as e: response=e
        raw=response.read().decode('utf-8'); content=raw
        try: content=json.loads(raw)
        except ValueError: pass
        return response.status,content,dict(response.headers)
    def captcha(self):
        status,data,_=self.req('/api/auth/captcha'); assert status==200,(status,data)
        nums=re.findall(r'\d+',data['pregunta'])
        return {'captchaId':data['captchaId'],'captchaRespuesta':str(sum(map(int,nums)))}
    def login(self,email,password):
        result=self.req('/api/auth/login','POST',dict(email=email,password=password,**self.captcha()))
        if result[0]==200: self.token=result[1]['token']
        return result
checks=[]
def expect(label,result,status):
    assert result[0]==status, (label,'expected',status,'got',result[0],result[1])
    checks.append(label); print('PASS',label,flush=True); return result[1]
def run():
    anon=Client(); admin=Client(); a=Client(); b=Client(); employee=Client()
    unique=uuid.uuid4().hex[:9]; password='AuditPass123!'; emaila=f'a{unique}@audit.invalid'; emailb=f'b{unique}@audit.invalid'
    home=anon.req('/'); expect('portada publica',home,200)
    assert home[2].get('X-Frame-Options')=='DENY' and "frame-ancestors 'none'" in home[2].get('Content-Security-Policy','')
    checks.append('cabeceras anti iframe y CSP')
    expect('URL administrativa anonima',anon.req('/index.html'),302)
    expect('API administrativa anonima',anon.req('/api/products'),401)
    expect('proveedores privados',anon.req('/api/suppliers'),401)
    expect('catalogo publico',anon.req('/api/products/buscar'),200)
    expect('captcha incorrecto',anon.req('/api/auth/login','POST',dict(email=emaila,password=password,captchaId='falso',captchaRespuesta='1')),400)
    cap=anon.captcha(); expect('captcha valido consumido',anon.req('/api/auth/login','POST',dict(email=emaila,password=password,**cap)),401)
    expect('captcha no reutilizable',anon.req('/api/auth/login','POST',dict(email=emaila,password=password,**cap)),400)
    expect('rechazo XSS',anon.req('/api/auth/registro','POST',dict(empresa='<script>x</script>',email=emaila,password=password,**anon.captcha())),400)
    ca=expect('autorregistro cliente',a.req('/api/auth/registro','POST',dict(empresa='A'+unique,email=emaila,password=password,rol='Admin',**a.captcha())),201)['customerId']
    cb=expect('segundo cliente',b.req('/api/auth/registro','POST',dict(empresa='B'+unique,email=emailb,password=password,**b.captcha())),201)['customerId']
    expect('correo duplicado',anon.req('/api/auth/registro','POST',dict(empresa='Dup',email=emaila.upper(),password=password,**anon.captcha())),409)
    datos=expect('login cliente',a.login(emaila,password),200); assert datos['rol']=='Cliente'; checks.append('rol publico no manipulable')
    expect('login segundo cliente',b.login(emailb,password),200)
    expect('cliente no abre administracion',a.req('/index.html',bearer=False),403)
    expect('cliente no lista clientes',a.req('/api/clientes'),403)
    expect('cliente no edita catalogo',a.req('/api/products','POST',{}),403)
    personal=dict(email=f'e{unique}@audit.invalid',password=password,nombre='Audit',apellido='Empleado')
    expect('cliente no crea empleado',a.req('/api/auth/registro-empleado','POST',personal),403)
    expect('login administrador',admin.login(os.environ['TEST_ADMIN_EMAIL'],os.environ['TEST_ADMIN_PASSWORD']),200)
    expect('URL administrativa con cookie segura',admin.req('/index.html',bearer=False),200)
    cookies=list(admin.jar); assert any(c.name=='__Host-tokenstore' and c.secure and any(k.lower()=='httponly' for k in c._rest) for c in cookies); checks.append('cookie Secure HttpOnly')
    ep=expect('admin crea empleado',admin.req('/api/auth/registro-empleado','POST',personal),201)['employeeId']
    expect('login empleado',employee.login(personal['email'],password),200)
    expect('empleado no crea admin',employee.req('/api/auth/registro-admin','POST',dict(personal,email=f'n{unique}@audit.invalid')),403)
    expect('admin crea otro admin',admin.req('/api/auth/registro-admin','POST',dict(personal,email=f'n{unique}@audit.invalid')),201)
    employees=expect('empleados vinculados',admin.req('/api/empleados'),200); assert any(x['employeeId']==ep and x['rol']=='Empleado' for x in employees)
    stock=expect('productos de prueba',admin.req('/api/products'),200)
    active=next(x for x in stock if not x['discontinued'] and x['unitsInStock']>=2)
    retired=next(x for x in stock if x['discontinued'])
    pid=active['productId']; price=active['unitPrice']
    sale=expect('compra ignora precio y cliente adulterados',a.req('/api/ventas','POST',dict(clienteId=cb,items=[dict(productId=pid,cantidad=1,unitPrice=0,precioUnitario=0)],total=0)),201)['venta']
    assert sale['clienteId']==ca and sale['total']==price and sale['items'][0]['precioUnitario']==price
    vid=sale['ventaId']; expect('dueño ve venta',a.req(f'/api/ventas/{vid}'),200)
    expect('IDOR otra venta',b.req(f'/api/ventas/{vid}'),404)
    expect('IDOR otro cliente',b.req('/api/clientes/'+ca),403)
    expect('mis compras',a.req('/api/ventas/mias'),200)
    for qty in [0,-1,51]: expect('cantidad invalida '+str(qty),a.req('/api/ventas','POST',dict(items=[dict(productId=pid,cantidad=qty)])),400)
    expect('items duplicados',a.req('/api/ventas','POST',dict(items=[dict(productId=pid,cantidad=1)]*2)),400)
    expect('descontinuado no se vende',a.req('/api/ventas','POST',dict(items=[dict(productId=retired['productId'],cantidad=1)])),409)
    expect('stock insuficiente',a.req('/api/ventas','POST',dict(items=[dict(productId=pid,cantidad=50)])),409)
    before=a.req('/api/products/'+str(pid))[1]['unitsInStock']
    expect('venta invalida sin cambios parciales',a.req('/api/ventas','POST',dict(items=[dict(productId=pid,cantidad=1),dict(productId=retired['productId'],cantidad=1)])),409)
    assert a.req('/api/products/'+str(pid))[1]['unitsInStock']==before; checks.append('rollback conserva stock')
    item=dict(productName='Unique '+unique,unitPrice=10,unitsInStock=1,discontinued=False)
    last=expect('alta producto',admin.req('/api/products','POST',item),201)['productId']
    expect('producto duplicado',admin.req('/api/products','POST',item),409)
    expect('precio nulo rechazado',admin.req('/api/products','POST',dict(item,productName='Null '+unique,unitPrice=None)),400)
    def buy(client): return client.req('/api/ventas','POST',dict(items=[dict(productId=last,cantidad=1)]))
    with concurrent.futures.ThreadPoolExecutor() as pool: results=list(pool.map(buy,[a,b]))
    assert sorted(x[0] for x in results)==[201,409],results; checks.append('dos compras simultaneas no sobrevendan'); print('PASS concurrencia stock',flush=True)
    assert a.req('/api/products/'+str(last))[1]['unitsInStock']==0
    # Se induce un error de FK que maneja el middleware global y debe conservar cabeceras.
    error=admin.req('/api/products','POST',dict(item,productName='BadFK '+unique,categoryId=2147483647))
    expect('mensaje FK invalida',error,409); assert error[2].get('X-Frame-Options')=='DENY'; checks.append('cabeceras en errores')
    expect('baja producto',admin.req('/api/products/'+str(last),'DELETE'),200)
    expect('producto conservado descontinuado',admin.req('/api/products/'+str(last)),200)
    expect('item nulo rechazado',a.req('/api/ventas','POST',dict(items=[None])),400)
    expect('precio cero rechazado',admin.req('/api/products','POST',dict(item,productName='Zero '+unique,unitPrice=0)),400)
    # Dos altas simultáneas: la restricción de BD también evita la carrera.
    def duplicate(_): return admin.req('/api/products','POST',dict(item,productName='Race '+unique))
    with concurrent.futures.ThreadPoolExecutor() as pool: duplicates=list(pool.map(duplicate,range(2)))
    assert sorted(x[0] for x in duplicates)==[201,409],duplicates
    checks.append('duplicados concurrentes rechazados')
    old=a.token
    expect('baja logica cliente',admin.req('/api/clientes/'+ca,'DELETE'),200)
    expect('token revocado inmediatamente',a.req('/api/ventas/mias'),401)
    expect('URL tras baja',a.req('/perfil.html',bearer=False),302)
    expect('cuenta inactiva no revelada con clave incorrecta',a.login(emaila,'ClaveIncorrecta123!'),401)
    expect('cliente inactivo no login',a.login(emaila,password),403)
    expect('reactivar cliente',admin.req('/api/clientes/'+ca+'/reactivar','PATCH'),200)
    a.token=old; expect('reactivar no restaura token viejo',a.req('/api/ventas/mias'),401)
    expect('nuevo login reactivado',a.login(emaila,password),200)
    expect('ventas conservadas tras baja',a.req(f'/api/ventas/{vid}'),200)
    expect('reset de password cliente',admin.req('/api/clientes/'+ca+'/password','PATCH',dict(password='NewAudit123!')),200)
    expect('reset revoca token',a.req('/api/ventas/mias'),401)
    expect('login nueva password',a.login(emaila,'NewAudit123!'),200)
    expect('cambio password requiere actual',a.req('/api/auth/perfil/password','POST',dict(passwordActual='wrong',password='OtherAudit123!')),400)
    expect('cambio password propio',a.req('/api/auth/perfil/password','POST',dict(passwordActual='NewAudit123!',password='OtherAudit123!')),200)
    expect('cambio propio revoca token',a.req('/api/auth/perfil'),401)
    expect('login para logout',a.login(emaila,'OtherAudit123!'),200)
    expect('logout',a.req('/api/auth/logout','POST',{}),200)
    expect('logout revoca bearer',a.req('/api/auth/perfil'),401)
    expect('logout bloquea URL',a.req('/perfil.html',bearer=False),302)
    expect('reset empleado',admin.req(f'/api/auth/empleados/{ep}/password','PATCH',dict(password='NewAudit123!')),200)
    expect('reset empleado revoca token',employee.req('/api/products'),401)
    for n,status in [(1,401),(2,401),(3,423)]: expect('intento fallido '+str(n),employee.login(personal['email'],'wrong'),status)
    expect('cuenta bloqueada aun con clave correcta',employee.login(personal['email'],'NewAudit123!'),423)
    forged=Client(); forged.token=b.token[:-5]+'xxxxx'; expect('firma JWT adulterada',forged.req('/api/auth/perfil'),401)
    expect('JWT adulterado no abre HTML',forged.req('/index.html'),302)
    if '--test-proxy' in sys.argv:
        statuses=[anon.req('/api/auth/captcha',extra={'X-Forwarded-For':'198.51.100.21'}) for _ in range(61)]
        expect('rate limit devuelve JSON',statuses[-1],429)
        assert statuses[-1][1]['mensaje'] and statuses[-1][2].get('Retry-After')
        expect('otro IP conserva acceso',anon.req('/api/auth/captcha',extra={'X-Forwarded-For':'198.51.100.22'}),200)

if __name__=='__main__':
    try:
        run(); print(json.dumps({'passed':len(checks),'tests':checks},ensure_ascii=False))
    except Exception as e:
        print('FAILED',repr(e),file=sys.stderr); sys.exit(1)
