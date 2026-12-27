// Dead Six handling lab. A standalone local preview, with no writes to the game.
(() => {
'use strict';
const {THREE:T,GLTFLoader}=Vendor, {stock,cars,test,light}=DeadSix;
const $=id=>document.getElementById(id), el=(tag,p)=>Object.assign(document.createElement(tag),p);
const {min,max,abs,sin,cos,atan2,PI}=Math, rad=PI/180, clamp=T.MathUtils.clamp;
const canvas=$('road'), scene=new T.Scene(), world=new T.Group(), cam=new T.PerspectiveCamera(48,1,.075,1700);
world.scale.x=-1; scene.add(world);
const renderer=new T.WebGLRenderer({canvas,antialias:true,alpha:false,powerPreference:'high-performance'});
renderer.shadowMap.enabled=true;
renderer.shadowMap.type=T.PCFSoftShadowMap;
renderer.outputColorSpace=T.SRGBColorSpace;
function size(){cam.aspect=innerWidth/innerHeight;cam.updateProjectionMatrix(); renderer.setPixelRatio(min(1.5,devicePixelRatio,2000/innerWidth));renderer.setSize(innerWidth,innerHeight,false)}
size();window.addEventListener('resize',size);
scene.fog=new T.Fog(0xc1d6de,120,1050);
const sky=new T.Mesh(new T.SphereGeometry(1160,40,32),new T.ShaderMaterial({
  side:T.BackSide,depthWrite:false,vertexShader:'varying vec3 dir; void main(){dir=position;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}',
  fragmentShader:`varying vec3 dir;
  float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1,311.7)))*43758.5453); }
  float noise(vec2 p){ vec2 i=floor(p), f=fract(p);f=f*f*(3.-2.*f);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y); }
  void main(){vec3 d=normalize(dir);
  vec3 tint=mix(vec3(.83,.88,.88),vec3(.12,.43,.71),pow(max(0.,d.y),.47));
  vec2 p=d.xz/(max(.02,d.y)+.02)*1.6;
  float f=.58*noise(p)+.25*noise(p*2.21)+.12*noise(p*5.81)+.05*noise(p*12.);
  tint=mix(tint,vec3(.98,.99,1.),smoothstep(.51,.85,f)*.63*smoothstep(.05,.25,d.y));
  float v=max(0.,dot(d,normalize(vec3(.85,.65,-.55))));
  gl_FragColor=vec4(tint+vec3(.32,.25,.17)*pow(v,20.),1.);}`}));
scene.add(sky);
const hemi=new T.HemisphereLight(0xf4faff,0xbcc2c7,1.68);scene.add(hemi);
const sun=new T.DirectionalLight(0xffedcd,2.33);sun.castShadow=true;
const sc=sun.shadow.camera; Object.assign(sc,{left:-18,right:18,top:18,bottom:-18,near:1,far:140});sc.updateProjectionMatrix();
sun.shadow.mapSize.set(1536,1536);sun.shadow.bias=-.00015;sun.shadow.normalBias=.018;
scene.add(sun,sun.target);
createTrack(world);
const axle=new T.Group();world.add(axle);
// Small procedural sky reflection map for the original paint, glass and metal.
function environment(){
 const c=el('canvas',{width:512,height:256}),ctx=c.getContext('2d');
 const g=ctx.createLinearGradient(0,0,0,256);
 for(const [s,col] of [[0,'#6599b5'],[.42,'#e8f7ff'],[.5,'#bcd6ec'],[.51,'#454e49'],[.58,'#333737'],[.68,'#888681'],[1,'#444545']])g.addColorStop(s,col);
 ctx.fillStyle=g;ctx.fillRect(0,0,512,256);
 for(let i=0;i<33;i++){ctx.fillStyle=i%2?'#475561':'#32444d';ctx.fillRect(i*16,122-8*sin(i*1.32),16,15);}
 ctx.fillStyle='#fff';ctx.fillRect(62,65,130,16);ctx.fillRect(298,82,104,15);
 const map=new T.CanvasTexture(c);map.mapping=T.EquirectangularReflectionMapping;map.colorSpace=T.SRGBColorSpace;
 const generator=new T.PMREMGenerator(renderer);const env=generator.fromEquirectangular(map);generator.dispose();map.dispose();return env.texture;
}
scene.environment=environment();scene.environmentIntensity=.58;
const contact=new T.Mesh(new T.PlaneGeometry(1,1),new T.MeshBasicMaterial({transparent:true,opacity:.83,depthWrite:false}));
{
 const c=el('canvas',{width:128,height:256}),ctx=c.getContext('2d');
 ctx.filter='blur(8px)';ctx.fillStyle='#030607';ctx.fillRect(16,23,96,210);ctx.filter='none';
 contact.material.map=new T.CanvasTexture(c); contact.rotation.x=-PI/2;world.add(contact);
}
const loader=new GLTFLoader(), loaded=new Map();
const slots=['FL','FR','RL','RR'], fronts=new T.Vector3(0,1,0),spinAxis=new T.Vector3(1,0,0),rot=new T.Quaternion();
async function model(kind){
 if(loaded.has(kind.id))return loaded.get(kind.id);
 const key=kind.id;
 if(!D6models[key])await new Promise((resolve,reject)=>{
   let s=el('script',{src:'Preview/Cars/'+key+'.js',onload:resolve,onerror:()=>reject(new Error('Could not open '+key+'.js. Keep Preview/Cars together with Drive.html.'))});document.head.appendChild(s);
 });
 const data=D6models[key];for(const i of data.images)if(D6textures[i.uri])i.uri=D6textures[i.uri];
 const file=await loader.parseAsync(JSON.stringify(data),'');
 const car=file.scene; car.scale.x=-1;
 car.traverse(o=>{
  if(o.name==='Far'||o.name.startsWith('Shade')||o.name.startsWith('Blur'))o.visible=false;
  if(!o.isMesh)return;
  const m=o.material;
  o.castShadow=m.name!=='Glass';o.receiveShadow=true;
  if(m.name==='Paint'){m.color.setHex(kind.colour);m.roughness=.235;m.metalness=.30;m.envMapIntensity=1.08;}
  if(m.name==='Glass'){m.depthWrite=false;m.roughness=.14;m.metalness=.32;m.color.setHex(0xa3c8db)}
 });
 const wheels=slots.map(s=>{
  let o=car.getObjectByName('Wheel_'+s), b=car.getObjectByName('Brake_'+s);
  return {o,b,at:o.position.clone(),off:b.position.clone().sub(o.position),part:o.quaternion.clone(),brake:b.quaternion.clone(),angle:0};
 });
 const item={car,wheels};loaded.set(key,item);return item;
}
let kind=cars[1], sim=new CarSim(kind), current=null, version=0, mode='tuned', compare='tuned', cameraMode=0;
let acc=0,heading=0,orbit=.65,elevation=0,drag=null,firstLook=true,intro=1,rollTest=null,paused=false,keys=new Set(),timer;
const labels={stock:'Stock',light:'Light',test:'Test',tuned:'Tuned'};
const presets={test,light},tunes={test:{},light:{},tuned:{}};
const defaultsFor=(which,id)=>which==='tuned'?DeadSix.tuned[id]:presets[which];
const common=[['bar','Anti-roll bar',.5,3],['damping','Damping',.65,2],['grip','Tire grip',.75,1.3],['steering','Steering input',.65,1.15]];
const adjustable=[['response','Response',0,1.25],...common];
const specs={test:common,light:adjustable,tuned:[...adjustable.slice(0,-1),['fastSteering','High-speed steering',.65,1.15]]};
const storageKey=(which,id)=>(which==='test'?'d6-v1-':'d6-'+which+'-v1-')+id;
for(const which of Object.keys(tunes))for(const k of cars){
 const setup=tunes[which][k.id]={...defaultsFor(which,k.id)};
 try{const saved=JSON.parse(localStorage.getItem(storageKey(which,k.id)));for(const [id,,lo,hi] of specs[which])if(Number.isFinite(saved?.[id]))setup[id]=clamp(saved[id],lo,hi);}catch{}
}
function active(){return mode==='stock'?stock:tunes[mode][kind.id]}
function remember(){try{localStorage.setItem(storageKey(compare,kind.id),JSON.stringify(tunes[compare][kind.id]))}catch{}}
function tell(s,ms=1700){clearTimeout(timer);$('toast').textContent=s;$('toast').hidden=false;if(ms)timer=setTimeout(()=>$('toast').hidden=true,ms);}
function setMode(m,notice=true){
 mode=m;
 if(m!=='stock'&&m!==compare){compare=m;sliders();$('results').hidden=true;}
 for(const s of Object.keys(labels))$(s).setAttribute('aria-pressed',String(m===s));
 if(notice)tell(labels[m]+' handling');
}
function setup(open){$('panel').hidden=!open;$('setup').setAttribute('aria-expanded',open);if(open)$('results').hidden=true;}
function sliders(){
 $('sliders').replaceChildren();$('tune-car').textContent=kind.name;
 $('edit-label').textContent=labels[compare].toUpperCase()+' SETUP';
 $('defaults').textContent='Reset '+labels[compare];
 $('tip').textContent=compare==='tuned'?'Full steering stays at 1.00× up to 45 km/h and reaches the selected value at 90 km/h. Smaller stick movements change less.':compare==='light'?'Response adjusts turn-in, throttle, shifts, braking and camera follow. Stock stays unchanged.':'Your previous settings are separate from Light. Reset Test restores the firmer suspension preset.';
 const tune=tunes[compare][kind.id];
 for(const [key,name,min,max] of specs[compare]){
  const fine=key==='fastSteering'||(key==='grip'&&compare!=='test');
  const l=el('label'),row=el('div',{className:'row'}),v=el('b'),x=el('input',{type:'range',min,max,step:fine?.01:.05,value:tune[key]});
  row.append(name,v);l.append(row,x);$('sliders').append(l);
  v.textContent=(+x.value).toFixed(2)+'×';
  x.oninput=()=>{if(rollTest)reset();tune[key]=+x.value;v.textContent=(+x.value).toFixed(2)+'×';setMode(compare,false);remember()};
 }
}
function reset(showcase=false){
 sim.reset();keys.clear();paused=false;rollTest=null;acc=0;heading=0;orbit=showcase?.65:0;elevation=0;firstLook=showcase;intro=showcase?1:0;
 $('run').querySelector('span').textContent='Run roll test';$('results').hidden=true;$('toast').hidden=true;
 if(current)for(const w of current.wheels)w.angle=0;
 last=performance.now();rememberPose();
}
async function select(k){
 const ticket=++version;$('load').hidden=false;$('status').textContent='Preparing '+k.name+'…';
 try{
 const item=await model(k);if(ticket!==version)return;
 if(current)axle.remove(current.car);current=item;axle.add(item.car);kind=k;sim=new CarSim(k);reset(true);cameraMode=0;
 contact.scale.set(k.width*1.39,k.length*1.19,1);
 $('name').textContent=kind.name+'   /   '+(kind.front?'AWD':'RWD');
 for(const b of $('cars').children)b.setAttribute('aria-pressed',String(b.dataset.id===kind.id));
 sliders();render(1,0);$('load').hidden=true;last=performance.now();
 }catch(e){console.error(e);$('status').textContent='Could not start the preview. '+e.message}
}
for(const [i,k] of cars.entries()){
 const b=el('button',{title:'Select '+k.name+' ('+(i+1)+')'});b.dataset.id=k.id;b.append(el('small',{textContent:String(i+1)}),k.name);b.onclick=()=>select(k);$('cars').append(b);
}
for(const s of Object.keys(labels))$(s).onclick=()=>{if(rollTest)reset();setMode(s)};
$('setup').onclick=()=>setup($('panel').hidden);$('close').onclick=()=>setup(false);
$('defaults').onclick=()=>{if(rollTest)reset();tunes[compare][kind.id]={...defaultsFor(compare,kind.id)};sliders();setMode(compare);remember()};
$('expand').onclick=async()=>{try{if(document.fullscreenElement)await document.exitFullscreen();else await document.documentElement.requestFullscreen()}catch{tell('Press F11 for full screen')}};
$('save').onclick=()=>{
 const a=el('a',{download:'dead-six-'+kind.id+'-'+compare+'.json',href:URL.createObjectURL(new Blob([JSON.stringify({base:'26ca629888dd20aee7e9ea6d5a5c8fcc5b46efc3',car:kind.id,setup:compare,previewOnly:true,multipliers:tunes[compare][kind.id]},null,2)],{type:'application/json'}))});
 a.click();setTimeout(()=>URL.revokeObjectURL(a.href),5000);
};
function camera(){cameraMode=(cameraMode+1)%3;firstLook=false;intro=0;orbit=elevation=0;tell(['Chase camera','Low rear camera','Overhead camera'][cameraMode]);if(paused)render(1,0)}
function pause(){paused=!paused;keys.clear();if(paused)tell('Paused  ·  P to resume',0);else $('toast').hidden=true}
window.addEventListener('keydown',e=>{
 if(e.ctrlKey||e.metaKey||e.altKey)return;
 const c=e.code;if(c==='Tab')return;
 if(e.target.matches('input')&&c.startsWith('Arrow'))return;
 if(['Space','KeyW','KeyS','KeyA','KeyD','ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(c)){
  e.preventDefault(); if(rollTest)reset();if(paused)pause();firstLook=false;keys.add(c);return;
 }
 if(e.repeat)return;
 if(c==='KeyR')reset();if(c==='KeyT')setup($('panel').hidden);
 if(c==='Escape'){setup(false);$('results').hidden=true}
 if(c==='KeyP')pause();if(c==='KeyC')camera();
 if(c==='KeyB'){if(rollTest)reset();setMode(mode==='stock'?compare:'stock')}
 if(c==='KeyL'){if(rollTest)reset();setMode('light')}
 if(c==='KeyV')runTest();
 if(/^Digit[123]$/.test(c))select(cars[Number(c[5])-1]);
});
window.addEventListener('keyup',e=>keys.delete(e.code));window.addEventListener('blur',()=>keys.clear());
document.addEventListener('visibilitychange',()=>{keys.clear();last=performance.now();if(document.hidden&&sim.vel.length()>1&&!paused)pause()});
canvas.onpointerdown=e=>{canvas.setPointerCapture(e.pointerId);drag=[e.clientX,e.clientY,orbit,elevation];firstLook=false;};
canvas.onpointermove=e=>{if(!drag)return;orbit=drag[2]+(e.clientX-drag[0])*.007;elevation=clamp(drag[3]+(e.clientY-drag[1])*.015,-.88,9)};
canvas.onlostpointercapture=()=>drag=null;
const pressed=(a,b)=>Number(keys.has('Key'+a)||keys.has('Arrow'+b));
function input(){
 let f=pressed('W','Up'),b=pressed('S','Down'),s=pressed('D','Right')-pressed('A','Left'),handbrake=keys.has('Space');
 const pad=navigator.getGamepads?.()?.[0];
 if(pad?.connected){
  const axis=pad.axes[0]||0;if(abs(axis)>.12)s=clamp(s+Math.sign(axis)*(abs(axis)-.12)/.88,-1,1);
  f=max(f,pad.buttons[7]?.value||0);b=max(b,pad.buttons[6]?.value||0);handbrake=handbrake||pad.buttons[5]?.pressed;
 }
 if(s||f||b||handbrake)firstLook=false;
 return {gas:f-b,steer:s,handbrake,both:f>.5&&b>.5}
}
// Two independent runs use a speed-triggered steering pulse and a fixed 20 ms step.
function trial(k,tune){
 const c=new CarSim(k),frames=[],roll=[];
 for(let n=0;n<600&&c.speed*3.6<70;n++){frames.push({gas:1});c.step(frames.at(-1),tune)}
 const start=frames.length;
 for(let i=0;i<125;i++){
  const p={steer:i<25?1:0};frames.push(p);c.step(p,tune);roll.push(c.roll);
 }
 let peak=roll.reduce((a,b)=>abs(b)>abs(a)?b:a,0);
 let rebound=max(0,...roll.slice(25).map(x=>-Math.sign(peak)*x));
 return {peak:abs(peak),rebound,roll,frames,start};
}
function runTest(){
 if(rollTest){reset();return}
 reset();setup(false);
 const a=trial(kind,stock),b=trial(kind,tunes[compare][kind.id]);const run=mode==='stock'?a:b;
 $('other').textContent=labels[compare];
 for(const [prefix,data] of [['s',a],['t',b]]){
  $(prefix+'p').textContent=data.peak.toFixed(2)+'°';
  $(prefix+'r').textContent=data.rebound.toFixed(2)+'°';
 }
 const g=$('graph').getContext('2d'),scale=54/max(1,a.peak,b.peak);g.clearRect(0,0,560,146);
 function line(x,y,w,h){g.fillStyle='#ffffff38';g.fillRect(x,y,w,h)}
 line(0,72,560,2);line(111,0,2,146);
 for(const [idx,data] of [a,b].entries()){
  g.strokeStyle=idx?'#ffbd35':'#c3dfef';g.lineWidth=4;g.beginPath();data.roll.forEach((v,i)=>g.lineTo(i*558/124,72-v*scale));g.stroke();
 }
 $('results').hidden=false;rollTest={...run,step:0};
 $('run').querySelector('span').textContent='Stop test';tell('Auto drive  ·  '+labels[mode]+' setup',0);
}
$('run').onclick=runTest;$('hideResults').onclick=()=>$('results').hidden=true;
function tick(){
 let commands;
 if(rollTest){
  if(rollTest.step===rollTest.start)tell('Turning right  ·  0.50 s',0);
  if(rollTest.step===rollTest.start+25)tell('Steering released',0);
  commands=rollTest.frames[rollTest.step++]||{gas:-1};
  if(rollTest.step>rollTest.frames.length&&sim.speed<.9){
   commands={handbrake:true};rollTest=null;$('run').querySelector('span').textContent='Run roll test';tell('Test complete  ·  R to reset');
  }
 }else commands=input();
 rememberPose();
 sim.step(commands,active());
 if(!Number.isFinite(sim.pos.x)||abs(sim.pos.x-77.5)>222||sim.pos.z< -269||sim.pos.z>469||sim.pos.y< -1||sim.up.y<.25){reset();tell('Back at the start');return}
 current.wheels.forEach((w,i)=>{w.angle+=.02*sim.wheels[i].spin});
}
const oldPos=new T.Vector3(),oldQ=new T.Quaternion();
function rememberPose(){oldPos.copy(sim.pos);oldQ.copy(sim.q)}
let last=performance.now();
function render(a,dt){
 const p=axle.position.lerpVectors(oldPos,sim.pos,a);axle.quaternion.slerpQuaternions(oldQ,sim.q,a);
 current.wheels.forEach((w,i)=>{
  const s=sim.wheels[i],ang=i<2?-sim.turned*rad:0;
  w.o.position.copy(w.at);w.o.position.y+=clamp(s.up,-kind.droop,.055);
  w.b.position.copy(w.off).applyAxisAngle(fronts,ang).add(w.o.position);
  w.b.quaternion.setFromAxisAngle(fronts,ang).multiply(w.brake);
  w.o.quaternion.setFromAxisAngle(fronts,ang).multiply(w.part).multiply(rot.setFromAxisAngle(spinAxis,w.angle-(1-a)*.02*s.spin));
 });
 const speed=sim.vel.length(),yaw=atan2(sim.fwd.x,sim.fwd.z);
 contact.position.set(p.x,.024,p.z);contact.rotation.order='YXZ';contact.rotation.y=yaw;
 const response=active().response??0;
 let rate=1-Math.exp(-dt*(6+2*response));
 const angle=yaw-heading;heading+=atan2(sin(angle),cos(angle))*rate;
 if(!drag&&!firstLook&&speed>1){orbit*=1-rate;elevation*=1-rate}
 let h=heading+orbit,back=6.55+clamp(speed/40,0,1)*1.0,high=2.32+elevation,aim=1.02,forward=1.75;
 if(!firstLook)intro*=Math.exp(-dt*6);
 high-=.68*intro;back-=.70*intro;aim-=.15*intro;forward-=1.52*intro;
 if(cameraMode===1){high=1.15+elevation;back=6.1;aim=.85;forward=.2}
 if(cameraMode===2){high=24+elevation;back=5;forward=2.6;aim=.3}
 cam.position.set(-p.x+sin(h)*back,high,p.z-cos(h)*back);cam.lookAt(-p.x-sin(h)*forward,aim,p.z+cos(h)*forward);
 sky.position.copy(cam.position);sun.target.position.set(-p.x,0,p.z);sun.position.set(-p.x+30,46,p.z-26);
 renderer.render(scene,cam);
 $('speed').textContent=Math.round(speed*3.6);$('gear').textContent=sim.speed<-.4?'R':speed<.45?'N':sim.gear+1;
 $('rpm').style.width=(max(.06,sim.revs)*100)+'%';
 $('roll').textContent=(abs(sim.roll)<.05?'0.0':sim.roll.toFixed(1))+'°';$('slip').textContent=(speed<1?'0.0':abs(sim.slip).toFixed(1))+'°';
 $('tilt').style.left=clamp(50-sim.roll*5,0,100)+'%';
}
function animate(now){
 const dt=min(.15,max(0,(now-last)/1000));last=now;
 if(current&&!document.hidden&&$('load').hidden){
  if(!paused){acc+=dt;while(acc>=.02){acc-=.02;tick()}}
  if(!paused||drag)render(acc/.02,dt);
 }
 requestAnimationFrame(animate);
}
select(kind);requestAnimationFrame(animate);
})();
