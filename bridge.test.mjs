import test, {after} from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';

const home = fs.mkdtempSync(path.join(os.tmpdir(), 'dot-bridge-'));
after(() => fs.rmSync(home, {recursive:true, force:true}));
process.env.DOTSTUDIO_HOME = home;
const {call, transact, fresh, read} = await import('./bridge.mjs');
const file = path.join(home, 'project.json');
const backup = file + '.bak';
const lock = path.join(home, 'project.lock');
const bytes = target => fs.readFileSync(target);
const clean = () => assert.deepEqual(fs.readdirSync(home).sort(), ['project.json','project.json.bak']);
function seed(){
  fs.writeFileSync(file, '\uFEFF'+JSON.stringify(fresh(8,8)));
  fs.writeFileSync(backup, JSON.stringify(fresh(16,16)));
  return read().revision;
}

test('initial creation needs no backup', () => {
  fs.rmSync(file,{force:true});
  fs.rmSync(backup,{force:true});
  transact(p=>p);
  assert.deepEqual(fs.readdirSync(home), ['project.json']);
});

test('MCP preserves exact previous bytes and rotates a single backup', () => {
  const expectedRevision = seed();
  const original = bytes(file);
  const next = call('apply_operations',{expectedRevision, operations:[
    {type:'pixel',x:2,y:1,color:'#FFFFFF'}
  ]});
  assert.deepEqual(bytes(backup),original);
  assert.equal(read().layers[0].pixels[10],'#FFFFFF');
  const edited = bytes(file);
  call('create_project',{expectedRevision:next.revision,width:16,height:16});
  assert.deepEqual(bytes(backup),edited);
  assert.equal(read().width,16);
  clean();
});

test('stale revisions, invalid batches and competing locks leave both files intact', () => {
  const expectedRevision = seed();
  const original = bytes(file), previous = bytes(backup);
  assert.throws(()=>call('add_layer',{expectedRevision:'stale',name:'x'}),/changed/);
  const pixel = {type:'pixel',x:0,y:0,color:'#FFFFFF'};
  assert.throws(()=>call('apply_operations',{expectedRevision,operations:[pixel,{...pixel,x:8}]}),/integer/);
  fs.writeFileSync(lock,'other');
  assert.throws(()=>call('add_layer',{expectedRevision,name:'x'}),/busy/);
  assert.equal(fs.readFileSync(lock,'utf8'),'other');
  fs.unlinkSync(lock);
  assert.deepEqual(bytes(file),original);
  assert.deepEqual(bytes(backup),previous);
  clean();
});

test('a blocked backup prevents replacement and releases the lock', () => {
  const expectedRevision = seed();
  const original = bytes(file);
  fs.unlinkSync(backup);
  fs.mkdirSync(backup);
  try {
    assert.throws(()=>call('add_layer',{expectedRevision,name:'x'}));
    assert.deepEqual(bytes(file),original);
    clean();
  } finally { fs.rmdirSync(backup); }
});
