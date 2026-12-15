function privateEnv(config) {
 const env=process.env;
 delete env.ADB_SERVER_SOCKET;
 delete env.ANDROID_ADB_SERVER_ADDRESS;
 delete env.ADB_SERVER_PORT;
 env.ADB_HOST="127.0.0.1";
 env.ADB_PORT=env.ANDROID_ADB_SERVER_PORT=String(config.port);
 env.ADB=config.bin;
}
var privateAdb;
async function preparePrivateAdb(){
 const {app,ipcMain}=require("electron"),path=require("path");
 const choice=J.get("adbSelection")||{};
 const mode=["win7","win10","win11","external"].includes(choice.mode)?choice.mode:"auto";
 const external=mode==="external";
 const bin=external?choice.path:path.join(yanjiuAdbDirectory(mode==="auto"?require("os").release():mode==="win7"?"6.1":"10.0",process.execPath),"adb.exe");
 if(external && (typeof bin!=="string"||!/^[a-z]:\\/i.test(bin)||path.basename(bin).toLowerCase()!=="adb.exe"))throw Error("外部 ADB 路径无效");
 const port=external?5037:await new Promise((resolve,reject)=>{
  const socket=require("net").createServer();
  socket.once("error",reject);
  socket.listen(0,"127.0.0.1",()=>{const p=socket.address().port;socket.close(()=>resolve(p))});
 });
 if(!external&&port===5037)throw Error("无法分配独立端口");
 privateAdb={bin,port,external,mode};
 privateEnv(privateAdb);
 ipcMain.on("yanjiu-adb-config",event=>{event.returnValue=privateAdb});
 app.once("will-quit",()=>{
  if(external||!privateAdb.started)return;
  try{require("child_process").execFileSync(privateAdb.bin,["-P",String(port),"kill-server"],{timeout:1800,windowsHide:true,stdio:"ignore"})}catch{}
 });
}
function installUsbWatcher(win) {
 const {app,dialog,ipcMain}=require("electron"),path=require("path");
 const file=path.join(process.resourcesPath,"usb-offline","USBHelper.exe");
 const {bin,port,external}=privateAdb;
 let closed=false,timer,busy=false,again=false;
 const seen=new Set(),waiting={state:"wait",text:"检测中…"};
 let state={mode:privateAdb.mode,adb:waiting,usb:waiting},jobs={};
 function send(kind,status){
   state[kind]=status;
   if(!closed&&!win.isDestroyed()&&!win.webContents.isDestroyed())win.webContents.send("yanjiu-health-state",state);
 }
 const run=(args)=>new Promise(resolve=>require("child_process").execFile(file,args,{windowsHide:true,timeout:args[0]==="scan"?15000:0},(err,out,stderr)=>resolve({code:err?(err.code||-1):0,out,stderr:stderr.trim()})));
 async function adb(){
   const exec=require("util").promisify(require("child_process").execFile);
   const cmd=args=>exec(bin,["-P",String(port),...args],{windowsHide:true,timeout:12000});
   const version=(await cmd(["version"])).stdout.match(/^Version\s+([\d.]+)/mi);
   if(!version)throw Error("无法识别 ADB 版本");
   const {stdout}=await cmd(["devices","-l"]);
   if(!stdout.includes("List of devices attached"))throw Error("设备列表响应异常");
   privateAdb.started=true;
   const rows=stdout.split(/\r?\n/).map(x=>x.trim().split(/\s+/)[1]);
   const total=rows.filter(x=>x==="device").length;
   const status=rows.includes("unauthorized")?"等待手机授权":total?total+" 台在线":rows.includes("offline")?"设备离线":"无在线设备";
   return {state:"ok",text:(external?"外部 ":"内置 ")+version[1]+" · "+port+" · "+status,detail:bin+"\n127.0.0.1:"+port,external};
 }
 async function usb(){
   const report=await run(["scan"]);
   if(report.code!==0)throw Error("驱动检测失败 "+(report.stderr||report.code));
   const lines=report.out.split(/\r?\n/);
   const list=lines.map(x=>x.split(" ")).filter(([key,id,mode])=>/^[A-F0-9]{64}$/.test(key)&&["native","exact","compatible"].includes(mode));
   for(const key of seen)if(!list.some(x=>x[0]===key))seen.delete(key);
   if(list.length)return {state:"bad",text:"缺少驱动 · 代码 28",list};
   const problem=lines.find(x=>x.startsWith("ERROR "));
   if(problem)return {state:"bad",text:"设备异常 · 代码 "+problem.split(" ")[1],detail:"已有驱动或接口被禁用，请在设备管理器检查。"};
   const installed=lines.filter(x=>x.startsWith("OK ")).map(x=>Buffer.from(x.slice(3),"base64").toString("utf8"));
   if(installed.length)return {state:"ok",text:installed[0].replace(/ \| /g," · "),detail:installed.join("\n")};
   return {state:"idle",text:"等待手机连接并开启 USB 调试"};
 }
 function check(kind){
   if(jobs[kind])return jobs[kind];
   send(kind,waiting);
   jobs[kind]=(kind==="adb"?adb():usb()).catch(err=>({
     state:"bad",external:kind==="adb"&&external,text:kind==="adb"?"ADB 启动失败 · "+port:"驱动检测失败",
     detail:(kind==="adb"?bin+"\n":"")+(err.stderr||err.message)
   })).then(result=>{delete jobs[kind];send(kind,result);return result});
   return jobs[kind];
 }
 async function choose(){
   const options=["auto","win7","win10","win11","external"];
   const labels=["自动选择（推荐）","Win7 · 内置 33.0.3","Win10 · 内置 37.0.0","Win11 · 内置 37.0.0","外部 adb.exe"];
   const index=await new Promise(resolve=>{
    const menu=require("electron").Menu.buildFromTemplate(labels.map((label,i)=>({label,type:"radio",checked:privateAdb.mode===options[i],click:()=>resolve(i)})));
    menu.popup({window:win,callback:()=>setTimeout(()=>resolve(-1),120)});
   });
   if(index<0)return;
   const mode=options[index];
   if(mode===privateAdb.mode&&mode!=="external")return;
   const next={mode};
   if(mode==="external"){
     const result=await dialog.showOpenDialog(win,{title:"选择可信的 adb.exe",properties:["openFile"],filters:[{name:"ADB",extensions:["exe"]}]});
     if(result.canceled||!result.filePaths.length)return;
     next.path=result.filePaths[0];
     if(!/^[a-z]:\\/i.test(next.path)||path.basename(next.path).toLowerCase()!=="adb.exe"){
       await dialog.showMessageBox(win,{message:"请选择本地磁盘中的 adb.exe"});return;
     }
   }
   const legacy=/^6\./.test(require("os").release());
   if(legacy&&(mode==="win10"||mode==="win11")){
     await dialog.showMessageBox(win,{message:"当前系统不支持 ADB 37，请选择自动、Win7 或兼容的外部 ADB。"});return;
   }
   const result=await dialog.showMessageBox(win,{type:"question",message:"切换至 "+labels[index]+" 并重启软件？",detail:(next.path?next.path+"\n使用通用端口 5037，可能与其他软件共用服务。":"使用独立本机端口。")+"\n当前投屏将断开。软件会记住此选择。",buttons:["确认重启","取消"],cancelId:1,defaultId:1});
   if(result.response!==0)return;
   J.set("adbSelection",next);
   app.relaunch();app.quit();
 }
 function schedule(){if(!closed){clearTimeout(timer);timer=setTimeout(()=>scan(false),2000)}}
 async function scan(manual){
   if(closed||win.isDestroyed()||app.isQuitting||app.bossHidden)return;
   if(busy){again=true;return}
   busy=true;
   try{
     const report=await check("usb");
     if(manual&&!report.list){
       if(report.state==="bad")await dialog.showMessageBox(win,{message:report.text,detail:report.detail||"没有可安全安装的接口。"});
       return;
     }
     for(const [key,id,mode] of report.list||[]){
       if((!manual&&seen.has(key))||closed||app.bossHidden)continue;
       seen.add(key);
        const compat=mode==="compatible";
        const choice=await dialog.showMessageBox({
          type:compat?"warning":"info",title:"Yanjiu-scrcpy · USB 调试",
          message:"检测到 ADB 接口缺少驱动（代码 28）",
          detail:id+"\n\n"+(mode==="native"?"Windows 已匹配本机的 Microsoft WinUSB 通用驱动，无需下载。":compat?"此硬件 ID 未列入 Google 驱动清单。设备报告了标准 ADB 接口，可尝试使用随包的 Microsoft WinUSB 组件和 Google 签名兼容 INF，部分机型可能需要厂商驱动。":"此接口与包内 Google 签名 INF 匹配，将使用 Microsoft WinUSB。")+"\n\n请确认连接的是你的安卓手机。仅为该接口离线安装，需要 Windows 管理员权限。",
          buttons:[compat?"尝试兼容安装":"一键安装","暂不安装"],defaultId:1,cancelId:1,noLink:true
        });
        if(choice.response!==0||closed)continue;
        const result=await run(["request",key,mode]);
        if(result.code===13||closed)continue;
        await check("usb"); let msg;
        if(result.code===11)msg="Windows 提示需要重启电脑才能完成驱动安装。";
        else if(result.code===10)msg="设备已断开或驱动状态已改变，已停止安装。";
        else if(result.code===0){
          await new Promise(r=>setTimeout(r,1800));
          const check=await run(["scan"]);
          msg=check.code===0&&!check.out.includes(key)?"Windows 已完成安装。请保持手机解锁，出现 USB 调试提示时点允许。":"尚未确认驱动生效，请重新插拔手机后在设备管理器中查看。";
        }else msg="未能安装驱动（"+(result.stderr||result.code)+"）。请确认压缩包已完整解压。若系统拒绝该驱动，请使用手机厂商的签名驱动。";
        if(!closed)await dialog.showMessageBox({type:"info",title:"ADB USB 驱动",message:msg,buttons:["确定"]});
      }
    }catch(err){console.warn("USB driver check",err.message);}
    finally{busy=false;if(again){again=false;schedule();}}
  }

 const channel="yanjiu-health";
 ipcMain.handle(channel,async(event,action)=>{
   if(event.sender!==win.webContents)return;
   if(action==="adb"||action==="usb")await check(action);
   if(action==="install")await scan(true);
   if(action==="choose")await choose();
   return state;
 });
 win.hookWindowMessage(0x219,schedule);
 win.on("show",schedule);
 win.once("closed",()=>{closed=true;clearTimeout(timer);ipcMain.removeHandler(channel)});
 check("adb");scan(false);
}
function launcherColor() {
  return J.get("common.isDark") === false ? "#f5f5f7" : "#19191c";
}
function showDesktopMenu(win) {
  const screen=import_electron.screen;
  if(win.isDestroyed()||import_electron.app.bossHidden)return false;
  if(win.isVisible()&&!win.isMinimized()){
    if(!win.isFocused())win.focus();
    return true;
  }
  let tray=win.fusionTrayBounds;
  try {if(win.trayAnchor)tray=win.trayAnchor();} catch {tray=null;}
  const area=screen.getPrimaryDisplay().workArea;
  const point=tray&&tray.width>0&&tray.height>0?{x:Math.round(tray.x+tray.width/2),y:Math.round(tray.y)}:null;
  const a=point?screen.getDisplayNearestPoint(point).workArea:area;
  const width=Math.min(620,a.width),height=Math.min(680,a.height);
  const x=Math.max(a.x,Math.min((point?point.x: a.x+a.width)-Math.round(width/2),a.x+a.width-width));
  const bottom=point&&point.y>=a.y+a.height-64?Math.min(a.y+a.height,point.y):a.y+a.height;
  if(win.isMinimized())win.restore();
  const y=Math.max(a.y,bottom-height-6);
  const current=win.getBounds();
  if(current.x!==x||current.y!==y||current.width!==width||current.height!==height)
    win.setBounds({x,y,width,height});
  try{clipLauncher(win)}catch(err){console.warn("Launcher clip",err.message)}
  win.menuOpenedAt=Date.now();
  if(!win.isVisible())win.show();
  if(!win.isFocused())win.focus();
  return true;
}
function clipLauncher(win) {
  if (win.isDestroyed() || win.isMinimized() || typeof win.setShape !== "function") return;
  const [width,height] = win.getSize();
  const scale=import_electron.screen.getDisplayMatching(win.getBounds()).scaleFactor;
  const key=[width,height,scale].join("/");
  if(win.launcherClipKey===key)return;
  const radius = Math.min(32, Math.floor(Math.min(width,height)/2));
  if (radius < 1) return;
  const rows = [];
  for (let y=0;y<radius;y++) {
    const x = Math.ceil(radius-Math.sqrt(radius*radius-(radius-y-0.5)**2));
    const row = {x,y,width:width-2*x,height:1};
    if(row.width>0) rows.push(row,{...row,y:height-1-y});
  }
  if(height>radius*2) rows.push({x:0,y:radius,width,height:height-2*radius});
  win.setShape(rows);
  win.launcherClipKey=key;
}
