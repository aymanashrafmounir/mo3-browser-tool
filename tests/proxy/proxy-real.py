import os, base64, socket, select, shutil, threading, tempfile, subprocess, sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit
import http.client, socketserver, struct

if len(sys.argv)<3: raise SystemExit('Provide Tymra.exe and one or more verified Chromium-family browsers')
ip = socket.gethostbyname(socket.gethostname())
assert not ip.startswith('127.')
hits, tunnels, denied = [], [], []
mode = ''
class Silent(BaseHTTPRequestHandler):
    def handle(self):
        try:
            super().handle()
        except ConnectionError:
            # Chrome may close speculative connections before an error response.
            return

    def log_message(self,*args):
        pass

class Origin(Silent):
    def do_GET(self):
        if self.path not in {f'/{mode}/Test{i}' for i in (1,2)}:
            return self.send_error(404)
        if self.path.endswith(('Test1','Test2')):
            assert not self.headers.get('Proxy-Authorization') and not self.headers.get('Authorization')
            hits.append((self.path,self.headers.get('X-Fixture')))
        self.send_response(200)
        self.send_header('Content-Type','text/html')
        self.end_headers()
        self.wfile.write(('<title>'+self.path.split('/')[-1]+'</title>').encode())

def serve(host,handler):
    server = ThreadingHTTPServer((host,0),handler)
    threading.Thread(target=server.serve_forever,daemon=True).start()
    return server

origin=serve(ip,Origin)
target=f'{ip}:{origin.server_port}'

class Upstream(Silent):
    def valid(self):
        n=self.server.number
        if mode=='anonymous': return not self.headers.get('Proxy-Authorization')
        expected='Basic '+base64.b64encode(f'demo:fake{n}'.encode()).decode()
        if self.headers.get('Proxy-Authorization')!=expected or mode=='reject':
            denied.append(n)
            self.send_response(407)
            self.send_header('Proxy-Authenticate','Basic realm="fixture"')
            self.end_headers()
            return False
        return True

    def do_GET(self):
        if not self.valid(): return
        url=urlsplit(self.path)
        if url.netloc!=target: return self.send_error(403)
        conn=http.client.HTTPConnection(ip,origin.server_port,timeout=5)
        headers={k:v for k,v in self.headers.items() if k.lower()!='proxy-authorization'}
        headers['X-Fixture']=str(self.server.number)
        conn.request('GET',url.path,headers=headers)
        data=conn.getresponse().read()
        self.send_response(200)
        self.send_header('Content-Type','text/html')
        self.end_headers()
        self.wfile.write(data)
        conn.close()

    def do_CONNECT(self):
        if not self.valid(): return
        if self.path!='tymra.aymanashraf.me:443': return self.send_error(403)
        with socket.create_connection(('tymra.aymanashraf.me',443),timeout=10) as remote:
            tunnels.append(self.server.number)
            self.send_response(200)
            self.end_headers()
            while True:
                readable=select.select([remote,self.connection],[],[],12)[0]
                if not readable: return
                for source in readable:
                    try:
                        chunk=source.recv(16384)
                        if not chunk: return
                        (remote if source is self.connection else self.connection).sendall(chunk)
                    except ConnectionError:
                        # Either peer can close immediately after the browser renders the title.
                        return

class Socks(socketserver.StreamRequestHandler):
    def handle(self):
        try:
            self.exchange()
        except (EOFError, ConnectionError):
            # Browsers abandon speculative sockets during startup or shutdown.
            return

    def exchange(self):
        def read(n):
            data=self.rfile.read(n)
            if len(data)!=n: raise EOFError()
            return data
        if read(1)!=b'\x05' or 0 not in read(read(1)[0]): return
        self.wfile.write(bytes([5,0]))
        version,command,_,kind=read(4)
        if version!=5 or command!=1 or kind not in (1,3): return
        host=socket.inet_ntoa(read(4)) if kind==1 else read(read(1)[0]).decode()
        port=struct.unpack('!H',read(2))[0]
        if host!=ip or port!=origin.server_port:
            self.wfile.write(bytes([5,2,0,1,0,0,0,0,0,0]))
            return
        self.wfile.write(bytes([5,0,0,1,0,0,0,0,0,0]))
        line=self.rfile.readline(4096)
        if not line: return
        with socket.create_connection((ip,port),timeout=6) as remote:
            remote.sendall(line+f'X-Fixture: {self.server.number}\r\n'.encode())
            while True:
                header=self.rfile.readline(4096)
                if not header:return
                remote.sendall(header)
                if header==b'\r\n':break
            while True:
                data=remote.recv(8192)
                if not data:break
                self.wfile.write(data)

socks=[serve('127.0.0.1',Socks) for _ in range(2)]
for i,s in enumerate(socks,1): s.number=i
servers=[serve('127.0.0.1',Upstream) for _ in range(2)]
for i,s in enumerate(servers,1): s.number=i
for browser in sys.argv[2:]:
    root=Path(tempfile.mkdtemp(prefix='TymraRoute-',dir=os.environ.get('RUNNER_TEMP')))
    binary=root/'Tymra.exe'
    shutil.copyfile(sys.argv[1],binary)
    (root/'portable.flag').touch()
    for mode in ['initial','restart','tls','check','reject','anonymous','socks','direct']:
        hits.clear()
        denied.clear()
        tunnels.clear()
        result=subprocess.run(['powershell','-NoProfile','-STA','-File','tests/proxy/ProxyLaunch.ps1',
            str(binary),browser,mode,'http://'+target,*[str(s.server_port) for s in (socks if mode=='socks' else servers)]])
        print(Path(browser).name,mode,hits,set(tunnels),set(denied),flush=True)
        result.check_returncode()
        if mode=='reject': assert not hits and set(denied)=={1,2}
        elif mode in ('tls','check'): assert set(tunnels)=={1,2}
        else: assert set(hits)=={(f'/{mode}/Test{i}',None if mode=='direct' else str(i)) for i in (1,2)}
