import test from 'node:test';
import assert from 'node:assert/strict';
import {generationSchema, toOperations, generateDrawing} from './local-generation.mjs';

const project = () => ({width:16,height:16,palette:['#172238','#6C5CE7'],layers:[{pixels:Array(256).fill(null)}]});
const rectangle = {x:2,y:3,width:4,height:5,color:'#6C5CE7'};
const request = {model:'test:7b',layer:0,prompt:'Draw a spaceship'};
function mock(responses) {
  const bodies=[];
  return {bodies,fetchImpl:async (url,options) => {
    if(url.endsWith('/tags')) return {ok:true,json:async()=>({models:[{name:'test:7b'}]})};
    bodies.push(JSON.parse(options.body));
    return {ok:true,json:async()=>({response:JSON.stringify(responses.shift())})};
  }};
}
test('rectangle schema requires dimensions and constrains palette',()=>{
  const schema=generationSchema(project()).properties.rectangles.items;
  assert.deepEqual(schema.required,['x','y','width','height','color']);
  assert.deepEqual(schema.properties.color.enum,['#172238','#6C5CE7',null]);
});
test('reject missing dimensions, out-of-bounds and unknown colors',()=>{
  for(const r of [{x:0,y:0,color:'#6C5CE7'},{...rectangle,x:15},{...rectangle,color:'#FFFFFF'}])
    assert.throws(()=>toOperations({rectangles:[r]},project(),0));
  assert.equal(toOperations({rectangles:[rectangle]},project(),0)[0].width,4);
});
test('retry invalid model response before committing valid complete output',async()=>{
  const m=mock([{rectangles:[{x:0,y:0,color:'#6C5CE7'}]},{rectangles:[rectangle]}]);
  let committed=0;
  const count=await generateDrawing(project(),request,{...m,applyResult:ops=>{committed++;assert.equal(ops[0].type,'rect');}});
  assert.equal(count,1);assert.equal(committed,1);assert.equal(m.bodies.length,2);
  assert.match(m.bodies[1].prompt,/required integers/);
});
test('two invalid responses never modify the project',async()=>{
  const m=mock([{rectangles:[]},{rectangles:[]}]);let committed=false;
  await assert.rejects(generateDrawing(project(),request,{...m,applyResult:()=>{committed=true;}}));
  assert.equal(committed,false);
});
test('revision conflict is not retried as a generation error',async()=>{
  const m=mock([{rectangles:[rectangle]}]);
  await assert.rejects(generateDrawing(project(),request,{...m,applyResult:()=>{throw Error('Project changed');}}),/Project changed/);
  assert.equal(m.bodies.length,1);
});
test('unreachable Ollama provides actionable Korean error',async()=>{
  await assert.rejects(generateDrawing(project(),request,{fetchImpl:async()=>{throw Error('fetch failed');}}),/Ollama 앱을 실행/);
});
