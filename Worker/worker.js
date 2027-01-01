const encoder = new TextEncoder()
const hex = buf => Array.from(new Uint8Array(buf), x=>x.toString(16).padStart(2,'0')).join('')
const random = n => hex(crypto.getRandomValues(new Uint8Array(n)))
const hash = async str => hex(await crypto.subtle.digest('SHA-256',encoder.encode(str)))
const json = (data,status=200) => Response.json(data,{status,headers:{'Cache-Control':'no-store'}})
const fail = status => json({status},status)
const ok = () => new Response(null,{status:204})
async function derive(password,salt) {
  const k = await crypto.subtle.importKey('raw',encoder.encode(password),'PBKDF2',false,['deriveBits'])
  return hex(await crypto.subtle.deriveBits({name:'PBKDF2',hash:'SHA-256',salt:encoder.encode(salt),iterations:100000},k,256))
}
export default {
  async fetch(request,{DB}) {
    try {
      const q = (sql,...p) => p.length ? DB.prepare(sql).bind(...p) : DB.prepare(sql)
      const path = new URL(request.url).pathname
      const method = request.method
      if(path==='/health') return new Response('ok')
      const rules = async()=>JSON.parse((await q('SELECT data FROM settings WHERE id=1').first()).data)
      if(path==='/login'||path==='/register'){
        if(method!=='POST') return fail(405)
        const body=await request.json(), name=body.name?.trim().toLowerCase(), pass=body.password
        if(!name||!/^[a-z0-9@._+-]{2,100}$/.test(name)||typeof pass!=='string'||!pass.length||pass.length>256) return fail(400)
        const policy=await rules(), create=path==='/register'
        if(create) {
          if(!policy.registration) return fail(403)
          if(pass.length<policy.minLength) return fail(400)
          const salt=random(16), encoded=salt+'.'+await derive(pass,salt)
          // One D1 write serializes election and insertion, even on concurrent signups.
          const insert=await q(`INSERT INTO accounts(name,uid,password,admin,disabled)
            SELECT ?,?,?,CASE WHEN COUNT(*)=0 THEN 1 ELSE 0 END,0 FROM accounts
            HAVING COUNT(*)<? ON CONFLICT DO NOTHING`,name,random(16),encoded,policy.maxUsers).run()
          if(!insert.meta.changes) return fail(409)
        }
        const a=await q('SELECT * FROM accounts WHERE name=?',name).first()
        if(!create){
          const [salt,digest]=a?.password.split('.')??[random(16),random(32)]
          const actual=await derive(pass,salt)
          if(!crypto.subtle.timingSafeEqual(encoder.encode(actual),encoder.encode(digest)))return fail(401)
        }
        if(!a||a.disabled) return fail(401)
        const token=random(32)
        await DB.batch([q('DELETE FROM tickets WHERE expires<=?',Date.now()),
          q('INSERT INTO tickets(hash,name,expires) VALUES (?,?,?)',await hash(token),name,Date.now()+policy.sessionHours*3600000)])
        return json({name,token,id:a.uid,admin:!!a.admin},create?201:200)
      }
      const auth=request.headers.get('Authorization')??''
      if(!/^Bearer [a-f0-9]{64}$/.test(auth))return fail(401)
      const key=await hash(auth.slice(7))
      const user=await q('SELECT a.name,a.admin FROM accounts a JOIN tickets t ON a.name=t.name WHERE hash=? AND expires>? AND disabled=0',key,Date.now()).first()
      if(!user) return fail(401)
      const me=user.name
      if(path==='/logout'&&method==='POST'){
        await q('DELETE FROM tickets WHERE hash=?',key).run()
        return ok()
      }
      const access='(owner=? OR EXISTS(SELECT 1 FROM shares WHERE book=books.id AND name=?))'
      if(path==='/books'&&method==='GET')
        return json((await q('SELECT id,owner,revision FROM books WHERE '+access,me,me).all()).results)
      const route=path.match(/^\/books\/([a-f0-9]{32})(\/share)?$/)
      if(route){
        const id=route[1]
        if(route[2]&&method==='POST'){
          const body=await request.json(), target=body.name.trim().toLowerCase()
          if(body.allow&&!(await rules()).sharing)return fail(403)
          if(target===me||!await q('SELECT 1 FROM books,accounts WHERE books.id=? AND owner=? AND accounts.name=?',id,me,target).first())return fail(404)
          await q(body.allow?'INSERT OR IGNORE INTO shares(book,name) VALUES(?,?)':'DELETE FROM shares WHERE book=? AND name=?',id,target).run()
          return ok()
        }
        if(method==='GET'){
          const row=await q('SELECT revision AS version,data FROM books WHERE id=? AND '+access,id,me,me).first()
          return row?json(row):fail(404)
        }
        if(method==='PUT'){
          const {data,version}=await request.json()
          if(typeof data!=='string'||encoder.encode(data).length>1500000||!Number.isInteger(version)||version<0)return fail(400)
          const r=await (version===0?q('INSERT OR IGNORE INTO books(id,owner,revision,data) VALUES(?,?,1,?)',id,me,data)
            :q('UPDATE books SET revision=revision+1,data=? WHERE id=? AND revision=? AND '+access,data,id,version,me,me)).run()
          return r.meta.changes?ok():fail(409)
        }
      }
      if(!user.admin)return fail(403)
      if(path==='/admin'&&method==='GET'){
        const rows=(await q('SELECT name,admin,disabled FROM accounts ORDER BY name').all()).results
        return json({policy:await rules(),enterprise:false,audit:[],users:rows.map(r=>({name:r.name,admin:!!r.admin,disabled:!!r.disabled}))})
      }
      if(path==='/admin'&&method==='PUT'){
        const {title,minLength,registration,sharing,maxUsers,sessionHours}=await request.json()
        const valid=(n,min,max)=>Number.isInteger(n)&&n>=min&&n<=max
        if(typeof title!=='string'||!title.length||title.length>60||typeof registration!=='boolean'||typeof sharing!=='boolean'||
          !valid(minLength,8,64)||!valid(sessionHours,1,720)||!valid(maxUsers,1,100000))return fail(400)
        await q('UPDATE settings SET data=? WHERE id=1',JSON.stringify({title,minLength,registration,sharing,maxUsers,sessionHours,domain:''})).run()
        return ok()
      }
      if(path==='/admin/users'&&method==='POST'){
        const {name,action}=await request.json()
        if(name===me||!['enable','disable','revoke'].includes(action))return fail(400)
        await DB.batch([q('UPDATE accounts SET disabled=CASE WHEN ? THEN disabled ELSE ? END WHERE name=? AND admin=0',+(action==='revoke'),+(action==='disable'),name),
          q('DELETE FROM tickets WHERE name=?',name)])
        return ok()
      }
      return fail(404)
    }catch(e){
      if(e instanceof SyntaxError||e instanceof TypeError)return fail(400)
      return fail(500)
    }
  }
}
