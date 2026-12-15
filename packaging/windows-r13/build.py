from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import hashlib,subprocess,json,shutil,urllib.request,sys,os
base=Path(__file__).resolve().parent
os.chdir(base)
src=base/'src'
inputs=base/'inputs'
inputs.mkdir(exist_ok=True)
for name,entry in json.loads((base/'inputs.json').read_text()).items():
 f=inputs/name
 if not f.exists(): urllib.request.urlretrieve(entry['url'],f)
 if hashlib.sha256(f.read_bytes()).hexdigest()!=entry['sha256']:raise ValueError(name)
tools=base/'node_modules'
asar=tools/'@electron/asar/bin/asar.js'
esbuild=tools/'@esbuild/win32-x64/esbuild.exe'
editor=tools/'electron-winstaller/vendor/rcedit.exe'
target=base/'out/Yanjiu-scrcpy'
target.mkdir(parents=True,exist_ok=False)
runtime=inputs/'electron.zip'
with ZipFile(runtime) as z:z.extractall(target)
with ZipFile(inputs/'win.zip') as z:
 for n in z.namelist():
  if n.startswith(('scrcpy/','resources/')):z.extract(n,target)
(target/'electron.exe').replace(target/'Yanjiu-scrcpy.exe')
resources=target/'resources'
app=resources/'app'
subprocess.run(['node',str(asar),'extract',str(resources/'app.asar'),str(app)],check=True)
(resources/'app.asar').unlink()
dist=app/'dist-electron'
for p in [*dist.glob('*.js'),*dist.glob('*.mjs')]:
 s=p.read_text(encoding='utf8').replace('import.meta.url','require("node:url").pathToFileURL(__filename).href').replace('preload.mjs','preload.cjs').replace(".setBackgroundMaterial(", ".setBackgroundMaterial?.(").replace(".setAppDetails(", ".setAppDetails?.(").replace(".setShape(", ".setShape?.(")
 for chunk in dist.glob('dist-*.js'):
  s=s.replace(f'import("./{chunk.name}")',f'Promise.resolve().then(()=>require("./{chunk.stem}.cjs"))')
 s=s.replace('./main.js','./main.cjs')
 p.write_text(s,encoding='utf8')
 subprocess.run([str(esbuild),str(p),'--format=cjs','--platform=node','--target=node16',f'--outfile={p.with_suffix(".cjs")}'],check=True)
meta=app/'package.json'
data=json.loads(meta.read_text(encoding='utf8'));data['main']='dist-electron/main.cjs'
meta.write_text(json.dumps(data),encoding='utf8')
for name in ['main','preload']:
 subprocess.run(['git','apply','--whitespace=nowarn',str(src/(name+'.patch'))],cwd=dist,check=True)
preload=dist/'preload.cjs'
preload.write_text(preload.read_text('utf8'),'utf8')
main=dist/'main.cjs'
s=main.read_text('utf8')
assert s.count('/* R13_DESKTOP_RUNTIME */')==1
main.write_text(s.replace('/* R13_DESKTOP_RUNTIME */', (src/'desktop-runtime.cjs').read_text('utf8').rstrip()),'utf8')
for f in src.iterdir():
 if f.suffix in ('.css','.js'):shutil.copyfile(f,app/'dist/assets'/f.name)
for f in [main,dist/'preload.cjs',*src.glob('*.js')]:subprocess.run(['node','--check',f],check=True)
for f in ['兼容版说明.txt','连接检测说明.txt']:shutil.copyfile(src/f,target/f)
legacy=target/'scrcpy/win7'
legacy.mkdir()
with ZipFile(inputs/'pt33.zip') as z:
 for name in ['adb.exe','AdbWinApi.dll','AdbWinUsbApi.dll','NOTICE.txt','source.properties']:
  (legacy/name).write_bytes(z.read('platform-tools/'+name))
with ZipFile(inputs/'sdk.zip') as z:
 for name in z.namelist():
  if '/ucrt/DLLs/x86/' in name and name.endswith('.dll'):
   (legacy/Path(name).name).write_bytes(z.read(name))
assert (legacy/'ucrtbase.dll').exists() and (legacy/'api-ms-win-crt-private-l1-1-0.dll').exists()
usb=resources/'usb-offline'
with ZipFile(inputs/'googleusb.zip') as z:z.extractall(usb)
shutil.copyfile(src/'说明.txt',usb/'说明.txt')
win=resources/'extra/win'
shutil.copyfile(src/'desktop-window.ps1',win/'desktop-window.ps1')
def build(src,exe,extra=[]):
 refs=[Path('C:/Windows/Microsoft.NET/Framework64/v2.0.50727')/f for f in ['mscorlib.dll','System.dll']]+[next(Path('C:/Windows/assembly/GAC_MSIL',k).glob('3.5*/'+k+'.dll')) for k in extra]
 subprocess.run(['C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe','/nologo','/warn:0','/platform:x64','/noconfig','/nostdlib','/optimize+','/out:'+str(exe),*['/r:'+str(r) for r in refs],str(base/'src'/src)],check=True)
build('bridge12.cs',win/'DesktopWin7.exe',['System.Core','System.Web.Extensions'])
build('Usb12.cs',usb/'USBHelper.exe')
for exe in [win/'DesktopWin7.exe',usb/'USBHelper.exe']:shutil.copyfile(src/'USBHelper.exe.config',str(exe)+'.config')
subprocess.run([usb/'USBHelper.exe','test'],check=True)
exe=target/'Yanjiu-scrcpy-Compat.exe'
(target/'Yanjiu-scrcpy.exe').replace(exe)
args=[str(editor),str(exe),'--set-icon',str(target/'resources/build/logo.ico')]
for k,v in dict(OriginalFilename=exe.name,InternalName=exe.stem,FileDescription='Yanjiu-scrcpy',CompanyName='Xiao-Yanjiu',ProductName='Yanjiu-scrcpy').items():args.extend(['--set-version-string',k,v])
subprocess.run(args,check=True)
out=target.parent/'Yanjiu-scrcpy-Win7-Win10-Win11-x64-preview-r13.zip'
with ZipFile(out,'w',ZIP_DEFLATED,compresslevel=3) as z:
 for f in sorted(target.rglob('*')):
  if f.is_file():z.write(f,f.relative_to(target.parent))
with ZipFile(out) as z:assert z.testzip() is None
print(out)
