'use strict';
const $=id=>document.getElementById(id),C=LevelCore,KEY='diamond-level-editor-v1';
let bank=[],current=0,selected=0,tool='select',undo=[],redo=[],outputDir=null,storageFailed=false;
const clone=x=>JSON.parse(JSON.stringify(x));
const item=()=>bank[current],data=()=>item().data,piece=()=>data().carpets[selected];
const filename=n=>'level-'+String(n).padStart(3,'0')+'.json';
function toast(message){$('toast').textContent=message;$('toast').style.display='block';clearTimeout(toast.timer);toast.timer=setTimeout(()=>$('toast').style.display='none',4500);}
function persist(){try{localStorage.setItem(KEY,JSON.stringify({bank,current}));$('saveState').textContent='草稿已自动保存';}catch(e){storageFailed=true;$('saveState').textContent='自动保存不可用，请导出';}}
function snapshot(){undo.push(JSON.stringify({bank,current,selected}));if(undo.length>100)undo.shift();redo=[];}
function travel(from,to){if(!from.length)return;to.push(JSON.stringify({bank,current,selected}));({bank,current,selected}=JSON.parse(from.pop()));render();}
function mutate(fn){snapshot();fn();selected=Math.min(selected,data().carpets.length-1);render();}
function button(text,fn,cls=''){const b=document.createElement('button');b.type='button';b.textContent=text;b.className=cls;b.onclick=fn;return b;}
function setTool(t){tool=t;document.querySelectorAll('[data-tool]').forEach(b=>b.classList.toggle('active',b.dataset.tool===t));$('hint').textContent={select:'点选钻石以编辑属性',add:'点击格子添加钻石；目标默认在起点',start:'点击格子设置所选钻石的起点',target:'点击格子设置所选钻石的目标',erase:'点击格子删除其中的钻石'}[t];}
function select(i){selected=i;render();}
function cellClick(r,c){
 const hits=data().carpets.map((p,i)=>({p,i})).filter(x=>x.p.row===r&&x.p.col===c);
 if(tool==='add'){
  if(data().carpets.length>=Math.min(99,data().rows*data().cols))return toast('已达到钻石数量上限');
  mutate(()=>{data().carpets.push({id:data().carpets.length+1,row:r,col:c,targetRow:r,targetCol:c,length:0,color:C.palette[data().carpets.length%C.palette.length],groupId:'',passColor:''});selected=data().carpets.length-1;});
 }else if(tool==='select'){
  const found=hits.length?hits[(hits.findIndex(x=>x.i===selected)+1)%hits.length].i:data().carpets.findIndex(p=>p.targetRow===r&&p.targetCol===c);select(found);
 }else if(tool==='erase'){if(hits.length)mutate(()=>data().carpets.splice(hits.some(x=>x.i===selected)?selected:hits[0].i,1));}
 else if(piece())mutate(()=>{if(tool==='start'){piece().row=r;piece().col=c;}else{piece().targetRow=r;piece().targetCol=c;}});
 else toast('请先选择一个钻石');
}
function render(){
 persist();const d=data(),p=piece();
 $('title').textContent=filename(item().number);$('number').value=item().number;$('rows').value=d.rows;$('cols').value=d.cols;
 $('undo').disabled=!undo.length;$('redo').disabled=!redo.length;
 $('library').replaceChildren(...bank.map((v,i)=>{
  const b=button('',()=>{current=i;selected=0;render();},'library-item'+(i===current?' active':''));
  const icon=document.createElement('span');icon.textContent='◇';icon.style.fontSize='24px';const t=document.createElement('div');t.textContent=filename(v.number);const small=document.createElement('small');small.textContent=v.data.rows+' × '+v.data.cols+' · '+v.data.carpets.length+' 钻石';t.append(small);b.append(icon,t);return b;
 }));
 const board=$('board');board.replaceChildren();const size=Math.max(28,Math.min(64,Math.floor((Math.min(680,$('board').parentElement.clientWidth-48)-4*(d.cols-1))/d.cols)));
 board.style.setProperty('--cell',size+'px');board.style.gridTemplateColumns=`repeat(${d.cols}, ${size}px)`;
 const starts=new Map(),targets=new Map();d.carpets.forEach((v,i)=>{const s=v.row+','+v.col,t=v.targetRow+','+v.targetCol;if(!starts.has(s))starts.set(s,[]);if(!targets.has(t))targets.set(t,[]);starts.get(s).push({v,i});targets.get(t).push({v,i});});
 const fragment=document.createDocumentFragment();for(let r=0;r<d.rows;r++)for(let c=0;c<d.cols;c++){
  const b=button('',()=>cellClick(r,c),'cell'+(p&&p.row===r&&p.col===c?' selected':''));const key=r+','+c;
  b.title=`(${r}, ${c})`;
  const coord=document.createElement('span');coord.className='coord';coord.textContent=r+','+c;b.append(coord);
  for(const {v,i} of starts.get(key)||[]){const g=document.createElement('span');g.className='gem';g.style.setProperty('--color',v.color);g.title='钻石 '+(i+1)+' · 步数 '+v.length+(v.groupId?' · 组 '+v.groupId:'');const n=document.createElement('b');n.textContent=v.length;g.append(n);b.append(g);}
  const ts=document.createElement('span');ts.className='targets';for(const {v,i} of targets.get(key)||[]){const t=document.createElement('span');t.className='target';t.style.setProperty('--color',v.color);t.title='目标 '+(i+1);ts.append(t);}b.append(ts);fragment.append(b);
 }board.append(fragment);
 $('empty').hidden=!!p;$('properties').hidden=!p;
 if(p){$('pieceName').textContent='◇ 钻石 '+(selected+1);for(const k of ['row','col','targetRow','targetCol','length','groupId'])$(k).value=p[k];$('color').value=p.color.slice(0,7);$('colorText').value=p.color;
  const colors=[...new Set([...C.palette,...d.carpets.map(v=>v.color),p.passColor].filter(Boolean))];$('passColor').replaceChildren(new Option('无额外借道颜色',''),...colors.map(v=>new Option(v,v)));$('passColor').value=p.passColor;
  for(const k of ['row','targetRow'])$(k).max=d.rows-1;for(const k of ['col','targetCol'])$(k).max=d.cols-1;
 }
 $('pieces').replaceChildren(...d.carpets.map((v,i)=>{const b=button('',()=>select(i),'piece-item'+(selected===i?' active':''));const s=document.createElement('span');s.className='swatch';s.style.background=v.color;const t=document.createElement('span');t.textContent=`#${i+1} · ${v.length} 步${v.groupId?' · 组 '+v.groupId:''}　(${v.row},${v.col})`;b.append(s,t);return b;}));
 const result=C.validate(d);$('counts').textContent=d.carpets.length+' 钻石 / '+d.rows*d.cols+' 格';$('validation').replaceChildren();
 for(const [messages,cls,prefix] of [[result.errors,'error','× '],[result.warnings,'warning','! ']])for(const message of messages){const e=document.createElement('div');e.className=cls;e.textContent=prefix+message;$('validation').append(e);}
 if(!result.errors.length){const e=document.createElement('div');e.className='ok';e.textContent='✓ 数据结构符合游戏读取格式';$('validation').prepend(e);}
 $('json').textContent=C.serialize(d);$('export').disabled=!!result.errors.length;$('copy').disabled=!!result.errors.length;
}
document.querySelectorAll('[data-tool]').forEach(b=>b.onclick=()=>setTool(b.dataset.tool));
$('properties').onsubmit=e=>e.preventDefault();
for(const k of ['row','col','targetRow','targetCol','length','groupId','passColor','color','colorText'])$(k).onchange=()=>{
 if(!piece())return;const field=k==='colorText'?'color':k;let v=$(k).value;if(['row','col','targetRow','targetCol','length'].includes(k))v=Number(v);
 const next=clone(data());next.carpets[selected][field]=v;const check=C.validate(next);if(check.errors.length){toast(check.errors[0]);render();return;}mutate(()=>piece()[field]=v);
};
$('palette').replaceChildren(...C.palette.map(color=>{const b=button('',()=>{if(piece())mutate(()=>piece().color=color);});b.style.background=color;b.title=color;b.setAttribute('aria-label',color);return b;}));
$('delete').onclick=()=>{if(piece())mutate(()=>data().carpets.splice(selected,1));};
$('resize').onclick=()=>{const rows=Number($('rows').value),cols=Number($('cols').value);if(!C.integer(rows,1,99)||!C.integer(cols,1,99))return toast('行列必须是 1–99 的整数');if(data().carpets.some(p=>p.row>=rows||p.col>=cols||p.targetRow>=rows||p.targetCol>=cols)||data().carpets.length>rows*cols)return toast('缩小后存在越界钻石或目标，请先调整位置');mutate(()=>{data().rows=rows;data().cols=cols;});};
$('number').onchange=()=>{const n=Number($('number').value);if(!C.integer(n,1,2147483647)||bank.some((v,i)=>i!==current&&v.number===n)){toast('关卡编号须为唯一正整数');render();return;}mutate(()=>item().number=n);};
$('new').onclick=()=>mutate(()=>{bank.push({number:Math.max(0,...bank.map(v=>v.number))+1,data:{rows:7,cols:7,carpets:[]}});current=bank.length-1;selected=-1;setTool('add');});
$('removeLevel').onclick=()=>{if(!confirm('删除当前浏览器草稿？可使用撤销恢复。'))return;mutate(()=>{bank.splice(current,1);if(!bank.length)bank.push({number:1,data:{rows:7,cols:7,carpets:[]}});current=Math.min(current,bank.length-1);selected=0;});};
$('undo').onclick=()=>travel(undo,redo);$('redo').onclick=()=>travel(redo,undo);
document.addEventListener('keydown',e=>{if(e.target.matches('input,textarea,select'))return;if((e.ctrlKey||e.metaKey)&&['z','y'].includes(e.key.toLowerCase())){e.preventDefault();e.key.toLowerCase()==='y'||e.shiftKey?travel(redo,undo):travel(undo,redo);}});
async function importFiles(files){
 const incoming=[],failures=[];for(const f of files){try{const parsed=C.parse(await f.text());const match=f.name.replace(/\.json$/i,'').match(/(\d+)[^\d]*$/);const number=match?Number(match[1]):0;if(!C.integer(number,1,2147483647))throw Error('文件名须含正整数关卡编号，例如 level-001.json');if(incoming.some(x=>x.number===number))throw Error('本次导入存在重复编号 '+number);incoming.push({number,data:parsed});}catch(e){failures.push(f.name+'：'+e.message);}}
 if(failures.length)alert('以下文件未导入：\n'+failures.join('\n'));
 if(!incoming.length)return;if(incoming.some(x=>bank.some(v=>v.number===x.number))&&!confirm('导入将替换同编号浏览器草稿，是否继续？可使用撤销恢复。'))return;
 mutate(()=>{for(const x of incoming){const i=bank.findIndex(v=>v.number===x.number);if(i<0)bank.push(x);else bank[i]=x;}bank.sort((a,b)=>a.number-b.number);current=bank.findIndex(v=>v.number===incoming[0].number);selected=0;});toast('已导入 '+incoming.length+' 关');
}
$('import').onclick=()=>$('files').click();$('files').onchange=async()=>{await importFiles([...$('files').files]);$('files').value='';};
$('folder').onclick=async()=>{if(!window.showDirectoryPicker)return toast('当前浏览器不支持选择目录，请使用导出下载，或在 Chrome / Edge 中打开');try{outputDir=await showDirectoryPicker({mode:'readwrite'});$('folder').textContent='输出：'+outputDir.name;toast('已选择输出目录，点击导出时写入');}catch(e){if(e.name!=='AbortError')toast('选择目录失败：'+e.message);}};
$('export').onclick=async()=>{if(C.validate(data()).errors.length)return;const name=filename(item().number),text=C.serialize(data());try{if(outputDir){let exists=false;try{await outputDir.getFileHandle(name);exists=true;}catch(e){if(e.name!=='NotFoundError')throw e;}if(exists&&!confirm('输出目录中已有 '+name+'，确认覆盖？'))return;const h=await outputDir.getFileHandle(name,{create:true});const writer=await h.createWritable();await writer.write(text);await writer.close();toast('已写入 '+outputDir.name+'/'+name);}else{const url=URL.createObjectURL(new Blob([text],{type:'application/json'}));const a=document.createElement('a');a.href=url;a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(url),10000);toast('已发起下载 '+name+'；请保存至正式关卡目录');}}catch(e){toast('导出失败：'+e.message);}};
$('copy').onclick=async()=>{try{await navigator.clipboard.writeText(C.serialize(data()));toast('已复制关卡 JSON');}catch(e){toast('复制不可用，请使用导出关卡');}};
async function readProject(replace=false){try{const response=await fetch('/api/levels',{cache:'no-store'});if(!response.ok)throw Error();const entries=await response.json();const levels=entries.map(x=>({number:x.number,data:C.parse(x.data)}));if(!levels.length)throw Error('正式目录中没有关卡');if(replace){if(!confirm('用项目关卡替换当前浏览器中的全部草稿？可撤销。'))return;mutate(()=>{bank=levels;current=0;selected=0;});toast('已读取 '+levels.length+' 关');}else{bank=levels;current=0;selected=0;render();}}catch(e){if(replace)toast('无法读取项目，请使用“启动编辑器.cmd”运行或手动导入 JSON');else{bank=[{number:1,data:{rows:5,cols:3,carpets:[{id:1,row:0,col:1,targetRow:4,targetCol:1,length:4,color:C.palette[0],groupId:'',passColor:''}]}}];render();}}}
$('refreshExamples').onclick=()=>readProject(true);
async function init(){try{const saved=JSON.parse(localStorage.getItem(KEY));if(saved&&Array.isArray(saved.bank)&&saved.bank.length){const valid=saved.bank.every(x=>C.integer(x.number,1,2147483647)&&x.data&&Array.isArray(x.data.carpets)&&(x.data.carpets.length===0?C.integer(x.data.rows,1,99)&&C.integer(x.data.cols,1,99):!C.validate(x.data).errors.length));if(valid){bank=saved.bank;current=C.integer(saved.current,0,bank.length-1)?saved.current:0;render();return;}}}catch(e){}await readProject();}
init();
