'use strict';
// Decorations affect only rendering: copied text and buffer contents stay intact.
let highlightOptions={Enabled:false,Rules:[]},highlightRemote=false,highlightQueued=false;
let highlightDecorations=[],highlightMarkers=[];
window.mytermHighlightCount=()=>highlightDecorations.length;
function configureHighlight(options,remote){highlightOptions=options||{Enabled:false,Rules:[]};highlightRemote=remote;scheduleHighlight();}
function scheduleHighlight(){if(highlightQueued)return;highlightQueued=true;requestAnimationFrame(()=>{highlightQueued=false;refreshHighlights();});}
function refreshHighlights(){
 for(const decoration of highlightDecorations)decoration.dispose();for(const marker of highlightMarkers)marker.dispose();highlightDecorations=[];highlightMarkers=[];
 const options=highlightOptions,buffer=terminal.buffer.active;
 if(!options.Enabled||!highlightRemote&&!options.IncludeLocal||buffer.type==='alternate'&&!options.IncludeAlternate)return;
 const compiled=(options.Rules||[]).filter(rule=>rule.Enabled).map(rule=>{
  const terms=rule.Keywords.split(/[,，]/u).map(term=>term.trim()).filter(Boolean).sort((a,b)=>b.length-a.length);
  if(!terms.length)return null;
  const escaped=terms.map(term=>term.replace(/[.*+?^${}()|[\]\\]/g,'\\$&')).join('|');
  const pattern=rule.WholeWords?'(?<![\\p{L}\\p{N}_])(?:'+escaped+')(?![\\p{L}\\p{N}_])':'(?:'+escaped+')';
  return {expression:new RegExp(pattern,rule.CaseSensitive?'gu':'giu'),color:rule.Color};
 }).filter(Boolean);
 for(let y=Math.max(0,buffer.viewportY-1);y<Math.min(buffer.length,buffer.viewportY+terminal.rows+1);y++){
  const line=buffer.getLine(y);if(!line)continue;let text='',map=[];
  for(let x=0;x<line.length;x++){const cell=line.getCell(x);if(!cell||cell.getWidth()===0)continue;const chars=cell.getChars()||' ';for(let i=0;i<chars.length;i++)map.push({x,width:cell.getWidth()});text+=chars;}
  const occupied=new Set();let marker;
  for(const rule of compiled){rule.expression.lastIndex=0;for(const match of text.matchAll(rule.expression)){
   const first=map[match.index],last=map[match.index+match[0].length-1];if(!first||!last)continue;
   const from=first.x,to=last.x+last.width;let overlap=false;for(let x=from;x<to;x++)if(occupied.has(x)){overlap=true;break;}if(overlap)continue;
   for(let x=from;x<to;x++)occupied.add(x);
   let run=-1;
   for(let x=from;x<=to;x++){
    const cell=x<to?line.getCell(x):null;
    const colorable=cell&&(!options.PreserveAnsi||cell.isFgDefault());
    if(colorable&&run<0)run=x;
    if(!colorable&&run>=0){
     if(!marker){marker=terminal.registerMarker(y-(buffer.baseY+buffer.cursorY));if(marker)highlightMarkers.push(marker);}
     if(marker){const decoration=terminal.registerDecoration({marker,x:run,width:x-run,foregroundColor:rule.color,layer:'top'});if(decoration)highlightDecorations.push(decoration);}
     run=-1;
    }
   }
   if(highlightDecorations.length>=4096)return;
  }}
 }
}
function initializeHighlight(){terminal.onScroll(scheduleHighlight);terminal.onResize(scheduleHighlight);}
