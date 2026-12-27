'use strict';
// Usage: node extract.js <reference package root> [output folder]
// Read only the reviewed key-pose formulas. No browser, renderer, WebGL or
// bundled third party code. No host objects or I/O exposed to the formulas.
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const {createHash} = require('node:crypto');
const root = process.argv[2];
const out = process.argv[3] || __dirname;
const expected = [
 'df162d34612128d98ff145a891ec6188de459a238be3d88807981367e13f5ee0',
 'f6e6f6f55ee1f129a47fa372730d67507844b6a62b33e623ee100012f54e596c',
 '04a579b774beceef1ef4a247fe7a62768932c306a6b8233676b75863edb37d4f',
];
const files = fs.readdirSync(root,{recursive:true}).filter(p=>p.endsWith('三维查看器.html')).sort();
if (files.length !== 3) throw Error('Expected 3 pose viewers');
const prologue = String.raw`
// Numeric primitives required by the pose calculations.
class Vec {
 constructor(x=0,y=0,z=0){this.x=x;this.y=y;this.z=z}
 set(x,y,z){this.x=x;this.y=y;this.z=z;return this}
 clone(){return new Vec(this.x,this.y,this.z)}
 add(v){return this.set(this.x+v.x,this.y+v.y,this.z+v.z)}
 sub(v){return this.set(this.x-v.x,this.y-v.y,this.z-v.z)}
 multiplyScalar(s){return this.set(this.x*s,this.y*s,this.z*s)}
 lerp(v,a){return this.set(this.x+(v.x-this.x)*a,this.y+(v.y-this.y)*a,this.z+(v.z-this.z)*a)}
 cross(v){return this.set(this.y*v.z-this.z*v.y,this.z*v.x-this.x*v.z,this.x*v.y-this.y*v.x)}
 dot(v){return this.x*v.x+this.y*v.y+this.z*v.z}
 normalize(){return this.multiplyScalar(1/(Math.sqrt(this.dot(this))||1))}
 distanceTo(v){const q=this.clone().sub(v);return Math.sqrt(q.dot(q))}
 applyMatrix4(m){return this.set(m.c*this.x+m.s*this.z,this.y,m.c*this.z-m.s*this.x).add(m.p)}
}
class ActorFrame {
 constructor(){this.rotation={y:0};this.position=new Vec()}
 traverse(){}
 updateMatrixWorld(){this.matrixWorld={s:Math.sin(this.rotation.y),c:Math.cos(this.rotation.y),p:this.position}}
}
const THREE={Group:ActorFrame,Vector3:Vec};
const scene={add(){},remove(){}},dark=0,snow=1,saffron=2,blue=3,teal=4,red=5,slate=6;
function nop(){}
const basis=nop,ell=nop,pipe=nop,blob=nop,shell=nop,axis=nop;
let group,aG,bG,hit,pts,A,B;
`;
const exportPose = String.raw`
function encode(b,o,idx){
 const m=b.group.matrixWorld||{s:0,c:1,p:V(0,0,0)};
 function point(v){return v && [v.x,v.y,v.z]}
 function axis3(v){return point(v.clone().applyMatrix4(m).sub(m.p))}
 function limb(l,i){
  const palm=b.open?.[i];
  return {t:point(l.t),e:point(l.e),g:point(l.g),h:point(l.h),knee:point(l.knee),ank:point(l.ank),
          fx:axis3(l.fx),fy:axis3(l.fy),fz:axis3(l.fz),open:palm?axis3(norm(V(...palm))):null};
 }
 return {P:point(b.P),C:point(b.C),F:axis3(b.F),S:axis3(b.S),up:axis3(b.up),head:point(b.head),top:axis3(b.top),look:axis3(b.look),
         H:axis3(b.H),hu:axis3(b.hu),R:axis3(b.R),LimbL:limb(b.limbs[0],0),LimbR:limb(b.limbs[1],1),
         spec:b.spec,turn:o?.turn??(idx?180:0),dx:o?.dx||0,dz:o?.dz||0,red:o?!!o.red:!!idx,
         rank:o?.rank||0,prop:o?.prop?point(V(...o.prop).applyMatrix4(m)):null};
}
function rowData(r){
 pose(r);
 const combo=Array.isArray(r),f=combo?'F'+String(r[0]).padStart(2,'0'):r.f;
 return {f,n:/^F\d+$/.test(f)?+f.slice(1):null,label:combo?r[1]:r.name,note:combo?r[2]:r.note,extra:combo?r[3]:r.extra,
         stop:combo?r[6]||0:0,hit:hit?[hit.x,hit.y,hit.z]:null,actors:[A,B].filter(Boolean).map((b,i)=>encode(b,r.act?.[i],i))};
}
JSON.stringify(source.map(({rows,alts,...rest})=>({...rest,rows:rows.map(rowData),alts:(alts||[]).map(rowData)})),(k,v)=>{
 if(typeof v!=='number') return v;
 if(!Number.isFinite(v)) throw Error('Non-finite '+k);
 return Math.round(v*1e7)/1e7;
});
`;
let routes=[];
for(const [i,file] of files.entries()){
 const script=fs.readFileSync(path.join(root,file),'utf8').split('<script>').pop().split('</script>')[0];
 if(createHash('sha256').update(script).digest('hex')!==expected[i]) throw Error('Unknown pose data, verify before use: '+ file);
 const formulas=script.slice(0,script.indexOf('const scene=new T.Scene'));
 const rig=script.slice(script.indexOf('function joint('),script.indexOf('function drawCam('))
  .replace('limbs.push({t,h,knee,ank,s});','limbs.push({t,h,knee,ank,s,fx,fy,fz});')
  .replace('return {group,limbs,C,P,F,S,head','return {group,limbs,H,hu,R,C,P,F,S,head');
 const source=i?'const source=routes;':"const source=[{id:'C01',title:'三段刺拳',order:'刺一 直二 刺三',times:[5,12,20],rows:seq[0]},{id:'C07',title:'四段低浮空',order:'刺一 直二 上勾 砸肘',times:[5,12,22,33],rows:seq[1]}];";
 const result=vm.runInNewContext([prologue,formulas,rig,source,exportPose].join('\n'),Object.create(null),{timeout:4000,contextCodeGeneration:{strings:false,wasm:false}});
 routes.push(...JSON.parse(result));
}
routes.sort((a,b)=>Number(b.id[0]==='C')-Number(a.id[0]==='C')||(a.id[0]==='C'?a.id.localeCompare(b.id):0));
const summary=[];
for(const r of routes){
 if(!r.rows.length)throw Error('Empty '+r.id);
 for(const row of [...r.rows,...r.alts]){
  if(!row.actors.length)throw Error('No actor '+r.id);
  for(const a of row.actors){
   for(const [o,keys] of [[a,'P C F S up head top look H hu R'],[a.LimbL,'t e g h knee ank fx fy fz'],[a.LimbR,'t e g h knee ank fx fy fz']]){
    for(const k of keys.split(' '))if(o[k]?.length!==3||!o[k].every(Number.isFinite))throw Error('Bad vector '+[r.id,row.f,k]);
   }
  }
 }
 if(r.times && r.times.join()!==r.rows.filter(v=>v.stop).map(v=>v.n).join())console.warn(r.id,'check contact time',r.times,r.rows.filter(v=>v.stop).map(v=>v.n));
 summary.push([r.id,r.title,r.clip||r.order,r.spec||r.condition,r.rows.map(v=>v.f).join(','),r.rows.map(v=>v.stop?v.f+'+'+v.stop:null).filter(Boolean).join(','),r.alts.map(v=>v.f).join(','),r.rows[0].actors.map(a=>a.turn).join(','),r.tip||r.note||'',r.focus||''].join('\t'));
}
fs.mkdirSync(out,{recursive:true});
fs.writeFileSync(path.join(out,'keys.json'),JSON.stringify({routes}));
fs.writeFileSync(path.join(out,'keys.tsv'),'\ufeffID\t名称\t片段或顺序\t时长或条件\t关键姿势\t连招触点与击停\t对照\t首帧朝向\t提示\t重点\r\n'+summary.join('\r\n'));
console.log('Routes',routes.length,'main',routes.flatMap(r=>r.rows).length,'alternates',routes.flatMap(r=>r.alts).length);
