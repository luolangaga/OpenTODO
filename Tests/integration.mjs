import {spawn} from "node:child_process"
import {mkdtemp} from "node:fs/promises"
import {tmpdir} from "node:os"
import {join,resolve} from "node:path"
import {once} from "node:events"
const dir=await mkdtemp(join(tmpdir(),'opentodo-'))
const base="http://127.0.0.1:15817"
const env={...process.env,ConnectionStrings__Sqlite:'Data Source='+join(dir,'test.db'),ConnectionStrings__Postgres:'',OPENTODO_TEST_URL:base}
const api=spawn(resolve(process.argv[2]),['--urls',base],{cwd:dir,env,windowsHide:true,stdio:['ignore','ignore','inherit']})
try{
 let ready=false
 for(let i=0;i<60&&!ready;i++){
  await new Promise(r=>setTimeout(r,200))
  try{ready=(await fetch(base+'/health')).ok}catch{}
 }
 if(!ready)throw Error("Server unavailable")
 const tests=spawn("dotnet",["test","Tests","--no-restore"],{env,stdio:'inherit',windowsHide:true})
 process.exitCode=(await once(tests,'exit'))[0]??1
}finally{api.kill()}
