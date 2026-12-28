import fs from 'node:fs';
import {generateDrawing} from './local-generation.mjs';
import path from 'node:path';
import os from 'node:os';
import readline from 'node:readline';
import {randomUUID} from 'node:crypto';
import {fileURLToPath} from 'node:url';

export const home=process.env.DOTSTUDIO_HOME||path.join(process.env.LOCALAPPDATA||os.homedir(),'DotStudio');
fs.mkdirSync(home,{recursive:true});
const file=path.join(home,'project.json'), lock=path.join(home,'project.lock');
export function fresh(w=32,h=32){return {width:w,height:h,revision:randomUUID(),palette:['#172238','#465775','#7889A4','#EDF2F7','#6C5CE7','#A29BFE','#00B894','#55EFC4','#FDCB6E','#E17055','#E84393','#FFFFFF'],layers:[{name:'Layer 1',visible:true,pixels:Array(w*h).fill(null)}]};}
function int(v,min,max){if(!Number.isInteger(v)||v<min||v>max)throw Error(`Expected integer ${min}..${max}: ${v}`);return v;}
export function validate(p){int(p.width,8,256);int(p.height,8,256);if(!Array.isArray(p.palette)||p.palette.length<1||p.palette.length>256||p.palette.some(c=>!/^#[0-9A-Fa-f]{6}$/.test(c)))throw Error('Invalid palette');if(!Array.isArray(p.layers)||p.layers.length<1||p.layers.length>16)throw Error('Expected 1..16 layers');for(const l of p.layers){if(typeof l.name!=='string'||typeof l.visible!=='boolean'||!Array.isArray(l.pixels)||l.pixels.length!==p.width*p.height||l.pixels.some(c=>c!==null&&!p.palette.some(v=>v.toUpperCase()===String(c).toUpperCase())))throw Error('Layer pixels must be null or a palette color');}return p;}
export function read(){return validate(JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,'')));}
export function transact(fn, expected){
  let fd;
  try { fd = fs.openSync(lock,'wx'); }
  catch { throw Error('Project busy; retry shortly. If the app crashed, close it and remove project.lock.'); }
  try {
    const exists = fs.existsSync(file);
    const old = exists ? read() : fresh();
    if(expected && old.revision !== expected) throw Error('Project changed. Read current project and retry.');
    const next = validate(fn(structuredClone(old)));
    next.revision = randomUUID();
    const temp = file + '.' + next.revision + '.tmp';
    const stagedBackup = temp + '.bak';
    try {
      fs.writeFileSync(temp, JSON.stringify(next), {flag:'wx'});
      if(exists){
        // Publish a complete recovery copy before replacing the active project.
        fs.copyFileSync(file, stagedBackup, fs.constants.COPYFILE_EXCL);
        fs.renameSync(stagedBackup, file + '.bak');
      }
      fs.renameSync(temp, file);
      return next;
    } finally {
      fs.rmSync(temp, {force:true});
      fs.rmSync(stagedBackup, {force:true});
    }
  } finally {
    fs.closeSync(fd);
    fs.unlinkSync(lock);
  }
}
export function apply(p,ops){if(!Array.isArray(ops)||ops.length>20000)throw Error('Expected at most 20000 operations');for(const o of ops){const li=int(o.layer??0,0,p.layers.length-1), pixels=p.layers[li].pixels;const color=o.color===null?null:String(o.color).toUpperCase();if(color!==null&&!p.palette.some(c=>c.toUpperCase()===color))throw Error('Color must belong to project palette: '+color);const x=int(o.x,0,p.width-1),y=int(o.y,0,p.height-1);const put=(a,b)=>{pixels[b*p.width+a]=color;};if(o.type==='pixel')put(x,y);else if(o.type==='rect'){const w=int(o.width,1,p.width-x),h=int(o.height,1,p.height-y);for(let b=y;b<y+h;b++)for(let a=x;a<x+w;a++)if(o.filled!==false||a===x||b===y||a===x+w-1||b===y+h-1)put(a,b);}else if(o.type==='line'){let a=x,b=y;const tx=int(o.x2,0,p.width-1),ty=int(o.y2,0,p.height-1),dx=Math.abs(tx-a),dy=-Math.abs(ty-b),sx=a<tx?1:-1,sy=b<ty?1:-1;let e=dx+dy;for(;;){put(a,b);if(a===tx&&b===ty)break;const z=2*e;if(z>=dy){e+=dy;a+=sx;}if(z<=dx){e+=dx;b+=sy;}}}else if(o.type==='fill'){const target=pixels[y*p.width+x];if(target===color)continue;const stack=[[x,y]];while(stack.length){const [a,b]=stack.pop();if(a<0||b<0||a>=p.width||b>=p.height||pixels[b*p.width+a]!==target)continue;put(a,b);stack.push([a-1,b],[a+1,b],[a,b-1],[a,b+1]);}}else throw Error('Unknown operation '+o.type);}return p;}
const obj=(properties,required=[])=>({type:'object',properties,required,additionalProperties:false});
const number={type:'integer'},string={type:'string'};
const opSchema=obj({type:{enum:['pixel','rect','line','fill']},layer:number,x:number,y:number,x2:number,y2:number,width:number,height:number,filled:{type:'boolean'},color:{type:['string','null']}},['type','x','y','color']);
const tools=[
 {name:'get_project',description:'Read exact pixel grid, palette, layers and revision. All coordinates are integer native pixels. Transparent pixels are null.',inputSchema:obj({})},
 {name:'create_project',description:'Replace the active project with a blank fixed grid. Only use when user requests a new canvas. Read revision first.',inputSchema:obj({width:number,height:number,expectedRevision:string},['width','height','expectedRevision'])},
 {name:'apply_operations',description:'Atomically draw native pixels using ONLY current palette colors or null. Rectangles and lines use integer coordinates. Rejects invalid batches without changing the project. Read project first.',inputSchema:obj({expectedRevision:string,operations:{type:'array',items:opSchema,maxItems:20000}},['expectedRevision','operations'])},
 {name:'add_layer',description:'Add a transparent layer above existing layers (maximum 16).',inputSchema:obj({name:string,expectedRevision:string},['name','expectedRevision'])},
 {name:'add_palette_color',description:'Add an exact #RRGGBB color to the shared palette.',inputSchema:obj({color:string,expectedRevision:string},['color','expectedRevision'])}
];
export function call(name,a={}){if(name==='get_project')return read();if(!a.expectedRevision)throw Error('expectedRevision is required');const p=transact(p=>{if(name==='create_project')return fresh(int(a.width,8,256),int(a.height,8,256));if(name==='apply_operations')return apply(p,a.operations);if(name==='add_layer'){p.layers.push({name:String(a.name).slice(0,80),visible:true,pixels:Array(p.width*p.height).fill(null)});return p;}if(name==='add_palette_color'){p.palette.push(a.color);return p;}throw Error('Unknown tool');},a.expectedRevision);return {revision:p.revision,width:p.width,height:p.height,layers:p.layers.length};}
async function generate(requestFile){
 const request=JSON.parse(fs.readFileSync(requestFile,'utf8').replace(/^\uFEFF/,'')),p=read();
 if(request.revision!==p.revision)throw Error('생성 전에 프로젝트가 변경되었습니다. 다시 실행하세요.');
 const count=await generateDrawing(p,request,{applyResult:operations=>call('apply_operations',{expectedRevision:p.revision,operations})});
 process.stdout.write(count+'개 도형 적용 완료');
}
async function main(){if(!fs.existsSync(file))transact(p=>p);if(process.argv[2]==='generate'){await generate(process.argv[3]);return;}const rl=readline.createInterface({input:process.stdin,crlfDelay:Infinity});for await(const line of rl){let m;try{m=JSON.parse(line);}catch{process.stdout.write(JSON.stringify({jsonrpc:'2.0',id:null,error:{code:-32700,message:'Parse error'}})+'\n');continue;}if(m.id===undefined)continue;let response;try{if(m.method==='initialize'){const versions=['2025-11-25','2025-06-18','2024-11-05'];response={protocolVersion:versions.includes(m.params?.protocolVersion)?m.params.protocolVersion:'2025-11-25',capabilities:{tools:{listChanged:false}},serverInfo:{name:'dotstudio-local',version:'1.0.0'},instructions:'Fixed-grid pixel editor. Read get_project before editing; use expectedRevision. The desktop app refreshes automatically.'};}else if(m.method==='ping')response={};else if(m.method==='tools/list')response={tools};else if(m.method==='tools/call'){try{response={content:[{type:'text',text:JSON.stringify(call(m.params.name,m.params.arguments))}]};}catch(e){response={isError:true,content:[{type:'text',text:e.message}]};}}else{process.stdout.write(JSON.stringify({jsonrpc:'2.0',id:m.id,error:{code:-32601,message:'Method not found'}})+'\n');continue;}process.stdout.write(JSON.stringify({jsonrpc:'2.0',id:m.id,result:response})+'\n');}catch(e){process.stdout.write(JSON.stringify({jsonrpc:'2.0',id:m.id,error:{code:-32603,message:e.message}})+'\n');}}}
if(process.argv[1]&&path.resolve(process.argv[1])===fileURLToPath(import.meta.url))main().catch(e=>{process.stderr.write(e.message+'\n');process.exitCode=1;});
