// Isolated camera with an in-memory catalogue. Never contacts a physical device.
import net from 'node:net'
import http from 'node:http'
import fs from 'node:fs'
import path from 'node:path'
const root=process.argv[2]
const files=new Map()
// Give the synthetic clips the same recording reference as a Luna segment.
// Append a legal MP4 free box in memory only, without modifying fixture files.
function fixture(key,file){
 const bytes=fs.readFileSync(file)
 if(!/\.(mp4|lrv)$/i.test(key))return bytes
 const first=Buffer.from(key.replace('/LRV_','/VID_').replace(/\.lrv$/i,'.mp4'))
 const data=Buffer.concat([Buffer.from([210,1,first.length+8,8,0,16,key.endsWith('.lrv')?1:0,26,first.length]),first,Buffer.from([32,0]),Buffer.from('8db42d694ccc418790edff439fe026bf')])
 const header=Buffer.alloc(8);header.writeUInt32BE(data.length+8);header.write('free',4)
 return Buffer.concat([bytes,header,data])
}
for(const [dir,base] of [['internal','/storage_internal/DCIM/Camera01/'],['sd','/DCIM/Camera01/']])
 for(const name of fs.readdirSync(path.join(root,dir))) files.set(base+name,path.join(root,dir,name))
let clients=0
const crc=bytes=>{
 let value=-1
 for(const x of bytes){value^=x;for(let i=0;i<32;i++)value=value<<1^(value<0?0x04c11db7:0)}
 return value>>>0
}
function page(buffer){
 let location=0,offset=0
 for(let i=0;i<buffer.length;){
  const field=buffer[i++]>>3;let n=0,s=0,z
  do{z=buffer[i++];n+=(z&127)<<s;s+=7}while(z>=128)
  if(field===4)location=n
  if(field===2)offset=n
 }
 const list=[...files.keys()].filter(x=>!location||location===(x.startsWith('/storage_internal/')?2:3))
 return Buffer.concat([...list.slice(offset,offset+50).map(x=>Buffer.concat([Buffer.from([10,x.length]),Buffer.from(x)])),Buffer.from([16,list.length])])
}
net.createServer(socket=>{
 let buf=Buffer.alloc(0),accepted=false
 socket.on('close',()=>{if(accepted)clients--})
 socket.on('error',()=>{})
 socket.on('data',incoming=>{
  buf=Buffer.concat([buf,incoming])
  while(buf.length>=16){
   let n=buf.readUInt32LE(8)+16;if(buf.length<n)return
   const frame=buf.subarray(0,n);buf=buf.subarray(n)
   if(frame.toString('ascii',0,4)!=='UCD2'||crc(frame.subarray(0,-4))!==frame.readUInt32LE(n-4))return socket.destroy()
   if(frame[6]===5){if(!accepted)clients++;accepted=true;continue}
   if(!accepted)return socket.destroy()
   const request=frame.readUInt16LE(12),input=frame.subarray(21,-4)
   let body=Buffer.alloc(0)
   if(request===13)body=page(input)
   if(request===12){
    for(let i=0;i<input.length;){
     if(input[i++]!==10)throw Error('wrong tag')
     let size=input[i++],key=input.toString('utf8',i,i+size);i+=size
     if(!files.delete(key))throw Error('unexpected path')
     console.log('removed',key)
    }
   }
   const reply=Buffer.alloc(body.length+25)
   frame.copy(reply,0,0,21);reply.writeUInt32LE(body.length+9,8);reply.writeUInt16LE(200,12);reply[14]=3;body.copy(reply,21)
   reply.writeUInt32LE(crc(reply.subarray(0,-4)),reply.length-4)
   socket.write(reply.subarray(0,7));socket.write(reply.subarray(7))
  }
 })
}).listen(6666,'127.0.0.1')
http.createServer((req,res)=>{
 const key=decodeURI(req.url), file=files.get(key)
 if(!clients||!file){res.writeHead(clients?404:403);return res.end()}
 const bytes=fixture(key,file)
 const size=bytes.length, match=/^bytes=(\d+)-(\d*)$/.exec(req.headers.range||'')
 const start=+(match?.[1]||0),end=match?.[2]?+match[2]:size-1
 if(start>=size){res.writeHead(416);return res.end()}
 res.writeHead(match?206:200,{'Content-Length':end-start+1,'Accept-Ranges':'bytes','Content-Type':file.endsWith('.jpg')?'image/jpeg':'video/mp4',ETag:'"demo"',...(match?{'Content-Range':'bytes '+start+'-'+end+'/'+size}:{})})
 res.end(bytes.subarray(start,end+1))
}).listen(18080,'127.0.0.1',()=>console.log('ready'))
