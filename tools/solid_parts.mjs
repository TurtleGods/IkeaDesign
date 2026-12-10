export function boxMesh(name,size,center,material=0){
  const faces=[[[0,0,1],[[-1,-1,1],[1,-1,1],[1,1,1],[-1,1,1]]],[[0,0,-1],[[1,-1,-1],[-1,-1,-1],[-1,1,-1],[1,1,-1]]],
    [[1,0,0],[[1,-1,1],[1,-1,-1],[1,1,-1],[1,1,1]]],[[-1,0,0],[[-1,-1,-1],[-1,-1,1],[-1,1,1],[-1,1,-1]]],
    [[0,1,0],[[-1,1,1],[1,1,1],[1,1,-1],[-1,1,-1]]],[[0,-1,0],[[-1,-1,-1],[1,-1,-1],[1,-1,1],[-1,-1,1]]]];
  const pos=[],norm=[],uv=[],ind=[];
  for(const [n,points]of faces){const first=pos.length;for(const [j,p]of points.entries()){pos.push(p.map((v,i)=>v*size[i]/2+center[i]));norm.push(n);uv.push([[0,0],[1,0],[1,1],[0,1]][j]);}ind.push(first,first+1,first+2,first,first+2,first+3);}
  return {name,pos,norm,uv,ind,material};
}
