const sub=(a,b)=>a.map((v,i)=>v-b[i]);
const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const unit=a=>{const l=Math.hypot(...a);return a.map(v=>v/(l||1));};
const rotate=(v,a)=>[v[0],v[1]*Math.cos(a)-v[2]*Math.sin(a),v[1]*Math.sin(a)+v[2]*Math.cos(a)];
export function pillow(name,size,center,power=6,angle=0,tuft='',material=0,steps=32) {
  const pos=[],norm=[],uv=[],ind=[];
  function point(q) {
    const f=q.reduce((s,c)=>s+Math.abs(c)**power,0)**(-1/power);
    const a=q.map(c=>c*f),v=a.map((c,i)=>c*size[i]/2);
    if(tuft) {
      const [u,w]=tuft==='seat'?[0,2]:[0,1],surface=tuft==='seat'?1:2;
      const buttons=tuft==='seat'?[.125,.10]:tuft==='office'?[.09,0]:[.082,.070];
      let dent=0;
      for(const x of [-buttons[0],buttons[0]])for(const y of (tuft==='office'?[0]:[-buttons[1],buttons[1]])){
        const dx=v[u]-x,dy=v[w]-y;
        dent+=.022*Math.exp(-(dx*dx+dy*dy)/.0011);
        dent+=.0035*Math.exp(-dx*dx/.000055)*Math.exp(-dy*dy/.012);
        dent+=.0025*Math.exp(-dy*dy/.000055)*Math.exp(-dx*dx/.015);
      }
      v[surface]-=dent*Math.max(0,a[surface])**3;
    }
    return rotate(v,angle).map((c,i)=>c+center[i]);
  }
  for(let axis=0;axis<3;axis++)for(const sign of [-1,1]){
    const u=(axis+1)%3,v=(axis+2)%3,first=pos.length;
    const at=(s,t)=>{const q=[0,0,0];q[axis]=sign;q[u]=s;q[v]=t;return point(q);};
    for(let j=0;j<=steps;j++)for(let i=0;i<=steps;i++){
      const s=i/steps*2-1,t=j/steps*2-1;
      pos.push(at(s,t));norm.push(unit(cross(sub(at(s+.0001,t),at(s-.0001,t)),sub(at(s,t+.0001),at(s,t-.0001)))).map(c=>c*sign));
      // On the back the warp is vertical; on the seat it follows the front-to-back direction.
      uv.push([s*size[u]/(2*.18),t*size[v]/(2*.18)]);
    }
    for(let j=0;j<steps;j++)for(let i=0;i<steps;i++){
      const a=first+j*(steps+1)+i,b=a+1,c=a+steps+2,d=a+steps+1;
      ind.push(...(sign>0?[a,b,c,a,c,d]:[a,c,b,a,d,c]));
    }
  }
  const mesh={name,pos,norm,uv,ind,material};return {mesh,point};
}
export function tubeMesh(name,points,radius=.0018,material=1,closed=true){
  const pos=[],norm=[],uv=[],ind=[],sides=8,n=points.length;
  for(let i=0;i<n;i++){
    const before=points[closed?(i+n-1)%n:Math.max(0,i-1)],after=points[closed?(i+1)%n:Math.min(n-1,i+1)];
    const t=unit(sub(after,before)),u=unit(cross(t,Math.abs(t[1])>.95?[1,0,0]:[0,1,0])),v=cross(t,u);
    for(let j=0;j<sides;j++){
      const a=j*2*Math.PI/sides,normal=u.map((c,k)=>c*Math.cos(a)+v[k]*Math.sin(a));
      pos.push(points[i].map((c,k)=>c+radius*normal[k]));norm.push(normal);uv.push([i*.05,j/sides]);
      if(closed||i<n-1){const a=i*sides+j,b=i*sides+(j+1)%sides,c=((i+1)%n)*sides+(j+1)%sides,d=((i+1)%n)*sides+j;ind.push(a,b,c,a,c,d);}
    }
  }
  return {name,pos,norm,uv,ind,material};
}
