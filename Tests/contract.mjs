import assert from "node:assert/strict"
import {randomUUID} from "node:crypto"
const base=process.argv[2]
if(!/^http:\/\/127\.0\.0\.1:\d+$/.test(base)) throw Error('Use a fresh local test database')
async function request(method,path,body,user,status=200){
 const r=await fetch(base+path,{method,headers:{'Content-Type':'application/json',...(user?{Authorization:'Bearer '+user.token}:{})},body:body?JSON.stringify(body):undefined})
 const text=await r.text()
 assert.equal(r.status,status,method+' '+path+' '+r.status+' '+text.slice(0,100))
 return text&&JSON.parse(text)
}
const a={name:'first',password:randomUUID()},b={name:'other',password:randomUUID()}
const users=await Promise.all([a,b].map(v=>request('POST','/register',v,null,201)))
assert.equal(users.filter(x=>x.admin).length,1)
const root=users.find(u=>u.admin),member=users.find(u=>!u.admin),credentials=[a,b].find(x=>x.name===member.name)
await request('GET','/books',null,null,401)
await request('GET','/admin',null,member,403)
await request('POST','/login',{...a,password:'incorrect'},null,401)
await request('POST','/register',a,null,409)
const path='/books/'+randomUUID().replaceAll('-','')
const body={version:0,data:'{"items":[]}'}
await request('PUT',path,body,root,204)
await request('PUT',path,body,root,409)
await request('GET',path,null,member,404)
await request('PUT',path,{...body,version:1},member,409)
await request('POST',path+'/share',{name:member.name,allow:true},root,204)
assert.equal((await request('GET','/books',null,member)).length,1)
await request('PUT',path,{version:1,data:'hello'},member,204)
assert.equal((await request('GET',path,null,root)).data,'hello')
await request('POST',path+'/share',{name:member.name,allow:false},root,204)
assert.deepEqual(await request('GET','/books',null,member),[])
const admin=await request('GET','/admin',null,root)
assert.equal(admin.users.length,2)
if(admin.enterprise)assert.ok(admin.audit.length)
await request('PUT','/admin',{...admin.policy,registration:false},root,204)
await request('POST','/register',{name:'third',password:a.password},null,403)
await request('POST','/admin/users',{name:member.name,action:'disable'},root,204)
await request('GET','/books',null,member,401)
await request('POST','/admin/users',{name:member.name,action:'enable'},root,204)
const signed=await request('POST','/login',credentials)
await request('POST','/logout',null,signed,204)
await request('GET','/books',null,signed,401)
const ms=[]
for(let i=0;i<50;i++){const t=performance.now();await request('GET','/books',null,root);ms.push(performance.now()-t)}
console.log(base,'PASS',admin.enterprise?'enterprise':'worker','GET /books p95',ms.sort((x,y)=>x-y)[47].toFixed(1),'ms')
