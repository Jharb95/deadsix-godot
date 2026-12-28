(()=>{
'use strict';
const T=Vendor.THREE;

// All surfaces are flat. The scenery and markers are deliberately non-colliding.
// Coordinates match the car simulation, in metres. Z is the launch direction.
window.createTrack = function createTrack(scene) {
  const pi = Math.PI, tau = 2 * pi, { sin, cos } = Math;
  let seed = 730752;
  const rng = () => ((seed = Math.imul(1664525, seed) + 1013904223 >>> 0) / 4294967296);
  const white = 0xecebe2, gold = 0xffbb32, red = 0xc94938, black = 0x252c32;
  const tmp = new T.Object3D(), ink = new T.Color();
  // Split by material, rather than creating a draw call for every marker or pine.
  function instanced(geometry, material, records, shadows = false) {
    const mesh = new T.InstancedMesh(geometry, material, records.length);
    records.forEach(([x,y,z,w,h,d,colour,turn = 0], i) => {
      tmp.position.set(x,y,z);
      tmp.rotation.set(0,turn,0);
      tmp.scale.set(w,h,d);
      tmp.updateMatrix();
      mesh.setMatrixAt(i,tmp.matrix);
      mesh.setColorAt(i,ink.set(colour));
    });
    mesh.castShadow = shadows;
    mesh.receiveShadow = true;
    scene.add(mesh);
  }
  function surface(pts, cols, material, scale) {
    const geo = new T.BufferGeometry();
    geo.setAttribute('position',new T.Float32BufferAttribute(pts,3));
    if (cols.length) geo.setAttribute('color',new T.Float32BufferAttribute(cols,3));
    if (scale) {
      const uv = [];
      for (let i=0;i<pts.length;i+=3) uv.push(pts[i]/scale,pts[i+2]/scale);
      geo.setAttribute('uv',new T.Float32BufferAttribute(uv,2));
    }
    geo.computeVertexNormals();
    material.side = T.DoubleSide;
    const mesh = new T.Mesh(geo,material);
    mesh.receiveShadow = !!scale || !!material.isMeshLambertMaterial;
    scene.add(mesh);
    return mesh;
  }
  // Two hand-made, seamless, seeded grain textures, with coarser variations
  // that survive mipmapping when viewed at road level.
  function grain(grass) {
    const canvas = document.createElement('canvas'), n = grass ? 512 : 1024;
    canvas.width = canvas.height = n;
    const ctx = canvas.getContext('2d'), image = ctx.createImageData(n,n);
    for (let y=0,i=0;y<n;y++) {
      const v = tau*y/n;
      for (let x=0;x<n;x++,i+=4) {
        const u = tau*x/n;
        const soft = sin(u*3+2*sin(v*2)) + cos(v*5+sin(u*4)) + sin(v+u+cos(u*3-v*2));
        const f = soft*(grass?5:1.55)+(rng()+rng()-1)*(grass?42:32)+(rng()>.973 ? 21:0);
        image.data[i]= (grass?116:79)+f;
        image.data[i+1]=(grass?132:83)+f;
        image.data[i+2]=(grass?86:85)+f;
        image.data[i+3]=255;
      }
    }
    ctx.putImageData(image,0,0);
    if (!grass) {
      for (let i=0;i<950;i++) {
        ctx.fillStyle = rng()>.6 ? 'rgba(168,164,156,.07)' : 'rgba(8,15,24,.07)';
        ctx.fillRect(rng()*n,rng()*n,1+rng()*4,rng()*120);
      }
    }
    const tex = new T.CanvasTexture(canvas);
    tex.wrapS = tex.wrapT = T.RepeatWrapping;
    tex.colorSpace = T.SRGBColorSpace;
    tex.anisotropy = 8;
    return tex;
  }
  function batch(y) {
    const pts=[], cols=[];
    function quad(a,b,c,d,colour) {
      ink.set(colour);
      for (const p of [a,b,c,a,c,d]) {
        pts.push(p[0],y,p[1]);
        cols.push(ink.r,ink.g,ink.b);
      }
    }
    function rect(x,z,w,h,col=0xffffff) {
      quad([x-w/2,z-h/2],[x-w/2,z+h/2],[x+w/2,z+h/2],[x+w/2,z-h/2],col);
    }
    function arc(x,z,r0,r1,from,to,col,steps=96) {
      const xy = (a,r) => [x+r*cos(a),z+r*sin(a)];
      for (let i=0;i<steps;i++) {
        const a=from+(to-from)*i/steps, b=from+(to-from)*(i+1)/steps;
        quad(xy(a,r0),xy(b,r0),xy(b,r1),xy(a,r1),typeof col==='function'?col(i):col);
      }
    }
    return {pts,cols,rect,quad,arc};
  }
  const turf=batch(-.035), tarmac=batch(0), paint=batch(.012), rubber=batch(.006);
  turf.rect(75,100,1900,1900);
  surface(turf.pts,[],new T.MeshLambertMaterial({map:grain(true)}),34);
  const alternating = i => i%2 ? white:red;
  const steel=[], props=[], lamps=[], cones=[], shadows=[];
  const box=(x,y,z,w,h,d,col,ry=0)=>props.push([x,y,z,w,h,d,col,ry]);
  // Road apron, two fast straights and returning bends.
  for (const x of [0,155]) {
    tarmac.rect(x,100,28,500);
    for (const side of [-1,1]) {
      const gap = x===0 && side===1;
      const parts = gap ? [[-150,38],[132,350]]:[[-150,350]];
      for (const [start,end] of parts) {
        paint.rect(x+side*11.7,(start+end)/2,.19,end-start,white);
        for (let z=start;z<end-1;z+=2) {
          if (z<-112 || z>310 || (x===0 && z>=-36 && z<38))
            paint.rect(x+side*12.35,z+1,.95,2,alternating((z-start)/2));
        }
      }
      for(let z=-145;z<=345;z+=10) paint.rect(x+side*4.2,z,.12,4,0xc8cac4);
      for(let z=-144;z<=345;z+=18) {
        if(gap && z>=18 && z<145) continue;
        if (x===0 && side===-1 && z<=118 && z>-48) continue;
        box(x+side*15,.35,z,.12,.78,.12,white);
        box(x+side*15,.6,z,.14,.18,.14,black);
      }
    }
  }
  for(let k=0;k<2;k++) {
    const z=k?-150:350;
    tarmac.arc(77.5,z,63.5,91.5,pi*k,pi*(k+1),0xffffff,128);
    for(const sign of [-1,1]) {
      const r=77.5+sign*11.7;
      paint.arc(77.5,z,r-.1,r+.1,pi*k,pi*(k+1),white,128);
      paint.arc(77.5,z,r+sign*.2,r+sign*1.15,pi*k,pi*(k+1),alternating,128);
    }
  }
  // A sweeping, open entrance from the straight to the skidpad.
  tarmac.rect(27,85,26,94);
  tarmac.arc(78,85,0,47,0,tau,0xffffff,160);
  paint.arc(78,85,37.9,38.1,0,tau,white,160);
  paint.arc(78,85,23.94,24.06,0,tau,0xc1c2bd,128);
  paint.arc(78,85,10,10.2,0,tau,gold);
  paint.arc(78,85,43.5,45,-2.23,2.23,alternating,96);
  for (let i=0;i<16;i++) {
    const a=i*tau/16;
    cones.push([78+24*cos(a),85+24*sin(a)]);
  }
  // Launch line and staggered starting boxes.
  for (let i=0;i<40;i++) for(let j=0;j<2;j++)
    paint.rect((i-19.5)*.58,10+j*.58,.58,.58,(i+j)%2?white:0x25282c);
  for(const [x,z] of [[0,0],[-6,4],[6,-4],[-6,-12],[6,-20],[0,-27]]) {
    paint.rect(x,z+2.9,3.2,.16,white);
    for(const sign of [-1,1]) {
      paint.rect(x+sign*1.52,z+2.18,.16,1.3,white);
      paint.rect(x+sign*1.52,z-2.15,.16,1.25,white);
      paint.rect(x+sign*1.1,z-2.7,.99,.15,white);
    }
  }
  for(let z=35;z<=310;z+=25) {
    cones.push([0,z]);
    paint.rect(0,z,.85,.85,0xe0decf);
    for (const side of [-1,1]) paint.rect(side*10.95,z,1.25,.2,gold);
  }
  // Direction chevrons on the approach to the skidpad.
  for (let i=0;i<3;i++) {
    const x=16+3.5*i;
    for(const s of [-1,1]) paint.quad([x,52+s*2.2],[x+.95,52+s*2.2],[x+2.7,52],[x+1.75,52],gold);
  }
  // Worn arcs on the pad and tire traces on the straight.
  for (let i=0;i<46;i++) {
    const a=rng()*tau, r=7+rng()*33, x=78+8*rng()-4, z=85+8*rng()-4, b=a+.4+rng()*4;
    for(const d of [0,1.48]) rubber.arc(x,z,r+d,r+d+.23,a,b,black,52);
  }
  for(let i=0;i<22;i++) {
    const x=(rng()-.5)*12, z=(rng()-.5)*85;
    const f=t=>x+sin(t*.075)*1.45;
    const n=10+Math.floor(rng()*21);
    for (const side of [-.72,.72]) for(let t=z;t<z+n;t++) {
      const a=f(t)+side, b=f(t+1)+side;
      rubber.quad([a,t],[b,t+1],[b+.21,t+1],[a+.21,t],black);
    }
  }
  tarmac.rect(-24,29,20,164);
  surface(tarmac.pts,[],new T.MeshLambertMaterial({map:grain(false)}),14);
  const finish = (b,options,order) => {
    const m=surface(b.pts,b.cols,new T.MeshLambertMaterial({vertexColors:true,polygonOffset:true,polygonOffsetFactor:-1,polygonOffsetUnits:-order,...options}));
    m.renderOrder=order;
  };
  finish(rubber,{transparent:true,opacity:.24,depthWrite:false},1);
  finish(paint,{},2);
  // Barriers and pit building on the outside of the straight.
  for (let i=0;i<62;i++) {
    const z=-140+i*8;
    for (const x of [-17,173]) {
      if (x<0 && (z===60 || z===68)) continue;
      steel.push([x,.39,z,.36,.81,7.99,i%6<3?0xbfc3c1:0x49525a]);
      steel.push([x,.76,z,.38,.11,8,gold]);
    }
  }
  box(-35,3.45,35,14,7,94,0x3e484e);
  box(-33.8,5.07,35,13,.31,96,0xb3b7b6);
  box(-33.5,6.62,35,13,2.7,93,0x344b57);
  box(-34,8.05,35,18,.34,98,white);
  box(-25,7.94,35,.29,.47,98,0x1c262d);
  box(-25,7.79,35,.31,.12,98,gold);
  for(let i=0;i<12;i++) {
    const z=-8+i*7.8;
    box(-27.9,2.2,z,.36,4.4,6.6,0x202428);
    box(-27.65,2.12,z,.26,4.24,6.13,i%4===2?0x9c3c28:0x626d71);
    box(-27.5,2.58,z,.13,.59,5.7,0x28343a);
    box(-26.85,6.6,z,.21,2.8,.11,0x1f2a2f);
    box(-26.85,6.6,z+3.9,.21,2.8,.11,0x1f2a2f);
    box(-26.4,4.53,z,3.45,.22,7.8,white);
    box(-24.7,2.25,z-3.85,.14,4.5,.14,0x3e4749);
  }
  // Steel start arch with light clusters and marigold end caps.
  const gate=29;
  for (const s of [-1,1]) {
    box(13.55*s,3.5,gate,.55,7,1.18,black);
    box(13.55*s,.67,gate,1.05,1.35,1.62,0xadb1ac);
    box(13.55*s,4.12,gate-.61,.21,5.5,.05,gold);
    box(11.12*s,6.95,gate,5.35,1.07,1.3,gold);
    for(let i=0;i<3;i++) box(s*(9.2+i*.75),6.95,gate-.66,.34,.84,.06,black);
  }
  box(0,6.95,gate,17.24,1,1.2,black);
  for (let i=-2;i<=2;i++) {
    box(i*.95,6.35,gate,.75,.95,1.65,0x15191c);
    lamps.push([i*.95,6.3,gate-.85,.45,.36,.04,0x47f89e]);
  }
  for (const [x,z] of cones) {
    box(x,.033,z,.51,.062,.51,black);
    shadows.push([x,.023,z,.53,.001,.53,0x161c1d]);
  }
  for (const [from,to,r0,r1,col] of [[.06,.28,.205,.145,0xff5a0a],[.28,.41,.145,.112,white],[.41,.56,.112,.072,0xff5a0a],[.56,.66,.072,.046,white],[.66,.76,.046,.02,0xff5a0a]]) {
    instanced(new T.CylinderGeometry(r1,r0,to-from,10),new T.MeshLambertMaterial(),cones.map(([x,z])=>[x,(from+to)/2,z,1,1,1,col]),true);
  }
  instanced(new T.BoxGeometry(),new T.MeshLambertMaterial(),props,true);
  instanced(new T.BoxGeometry(),new T.MeshLambertMaterial(),steel);
  instanced(new T.BoxGeometry(),new T.MeshBasicMaterial(),lamps);
  instanced(new T.CylinderGeometry(1,1,1,12),new T.MeshBasicMaterial({transparent:true,opacity:.28,depthWrite:false}),shadows);

  // Layered peaks, foothills and pine forests. Profile wraps at the seam.
  function peaks(layer,radX,radZ,base,amplitude,low,high) {
    const n=236, pts=[], cols=[], steps=10;
    const heights=[];
    for(let i=0;i<n;i++) {
      const a=i*tau/n;
      heights.push(base+amplitude*(.64+.26*cos(5*a+layer)+.16*sin(9*a+.7*layer)+.08*sin(a*23)+.12*(rng()-.5)));
    }
    let previous;
    for(let j=0;j<=steps;j++) {
      const row=[];
      for(let i=0;i<n;i++) {
        const a=i*tau/n, k=j/steps;
        const radius=.71+.29*k+.06*cos(23*a+layer)+.025*rng();
        const h=heights[i]*k-4+amplitude*.09*k*(rng()-.5);
        row.push([77+sin(a)*radX*radius,h,100+cos(a)*radZ*radius]);
      }
      if (previous) for(let i=0;i<n;i++) {
        const next=(i+1)%n;
        const make=(a,b,c)=>{
          pts.push(...a,...b,...c);
          const mid=(a[1]+b[1]+c[1])/3;
          const snow=layer===1 && mid>109+18*sin(i*.2)+rng()*15;
          const col=new T.Color(low).lerp(new T.Color(high),j/steps);
          if(snow) col.set(0xdce7e9);
          col.multiplyScalar(.85+.15*rng()+.16*cos(i*1.3));
          for(let k=0;k<3;k++) cols.push(col.r,col.g,col.b);
        };
        make(previous[i],previous[next],row[i]); make(row[i],previous[next],row[next]);
      }
      previous=row;
    }
    surface(pts,cols,new T.MeshBasicMaterial({vertexColors:true}));
  }
  peaks(1,610,725,61,110,0x697c8b,0x8ea0a7);
  peaks(2,485,605,25,65,0x405453,0x778a81);
  peaks(3,365,575,12,32,0x536439,0x425c51);
  const trees=[], trunks=[], leaves=[0x315340,0x27473c,0x355844,0x446043,0x344e40];
  for (let i=0;i<1200;i++) {
    const a=i*tau/1200, d=.62+.36*rng();
    const x=77+sin(a)*264*d, z=100+cos(a)*591*d;
    const h=4+Math.pow(rng(),1.5)*15;
    const hue=leaves[Math.floor(rng()*leaves.length)];
    trunks.push([x,h*.17,z,h*.026,h*.34,h*.026,0x665744]);
    trees.push([x,h*.49,z,h*.207,h*.61,h*.207,hue,a]);
    trees.push([x,h*.71,z,h*.154,h*.66,h*.154,hue,a+.3]);
  }
  instanced(new T.CylinderGeometry(.5,.6,1,5),new T.MeshLambertMaterial(),trunks);
  instanced(new T.ConeGeometry(1,1,7),new T.MeshLambertMaterial(),trees);
}

})();
