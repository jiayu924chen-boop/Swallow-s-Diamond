(function(root){
 'use strict';
 const palette=['#e85d64','#2a9d8f','#457b9d','#f4a261','#8b6fd8','#d66ba0','#00a6a6','#b56576','#118ab2','#6a994e'];
 const integer=(x,min,max)=>Number.isInteger(x)&&x>=min&&x<=max;
 const color=x=>typeof x==='string'&&/^#[0-9a-f]{6}([0-9a-f]{2})?$/i.test(x);
 function validate(d){
  const errors=[],warnings=[];
  if(!d||typeof d!=='object')return {errors:['关卡必须是 JSON 对象'],warnings};
  if(!integer(d.rows,1,99)||!integer(d.cols,1,99))errors.push('行列必须是 1–99 的整数');
  if(!Array.isArray(d.carpets)||!d.carpets.length)return {errors:[...errors,'至少需要一个钻石'],warnings};
  if(d.carpets.length>Math.min(99,d.rows*d.cols))errors.push('钻石数超过游戏可加载上限（99 或棋盘格数）');
  const starts=new Set(),targets=new Set();
  d.carpets.forEach((p,i)=>{
   const n='钻石 '+(i+1);
   if(!p||typeof p!=='object'){errors.push(n+' 数据不是对象');return;}
   if(!integer(p.row,0,d.rows-1)||!integer(p.col,0,d.cols-1)||!integer(p.targetRow,0,d.rows-1)||!integer(p.targetCol,0,d.cols-1))errors.push(n+' 起点或目标超出棋盘');
   if(!integer(p.length,0,99))errors.push(n+' 步数必须是 0–99 的整数');
   if(!color(p.color))errors.push(n+' 颜色须为 #RRGGBB 或 #RRGGBBAA');
   if(typeof p.groupId!=='string')errors.push(n+' 同组编号必须是字符串');
   if(typeof p.passColor!=='string'||(p.passColor!==''&&!color(p.passColor)))errors.push(n+' 借道颜色不合法');
   const s=p.row+','+p.col,t=p.targetRow+','+p.targetCol;
   if(starts.has(s))warnings.push(n+' 与其他钻石起点重叠，游戏允许叠放，请确认设计');
   if(targets.has(t))warnings.push(n+' 与其他钻石目标重叠，可能无法同时获胜');
   starts.add(s);targets.add(t);
  });
  return {errors,warnings};
 }
 function parse(raw){
  const source=typeof raw==='string'?JSON.parse(raw.replace(/^\uFEFF/,'')):raw;
  const d=source&&source.level?source.level:source;
  if(!d||!Array.isArray(d.carpets))throw Error('需要 rows、cols、carpets 格式的关卡');
  const data={rows:d.rows,cols:d.cols,carpets:d.carpets.map((p,i)=>{
   if(!p||typeof p!=='object')throw Error('钻石 '+(i+1)+' 数据不是对象');
   return {id:i+1,row:p.row,col:p.col,targetRow:p.targetRow,targetCol:p.targetCol,length:p.length,color:p.color||palette[i%palette.length],groupId:p.groupId==null?'':p.groupId,passColor:p.passColor==null?'':p.passColor};
  })};
  const result=validate(data);if(result.errors.length)throw Error(result.errors.join('；'));
  return data;
 }
 function serialize(d){return JSON.stringify({rows:d.rows,cols:d.cols,carpets:d.carpets.map((p,i)=>({id:i+1,row:p.row,col:p.col,targetRow:p.targetRow,targetCol:p.targetCol,length:p.length,color:p.color,groupId:p.groupId,passColor:p.passColor}))},null,2)+'\n';}
 const api={palette,validate,parse,serialize,integer};
 if(typeof module!=='undefined')module.exports=api;else root.LevelCore=api;
})(typeof globalThis!=='undefined'?globalThis:this);
