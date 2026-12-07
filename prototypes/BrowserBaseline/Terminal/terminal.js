'use strict';
const preferences={copyOnSelect:true,middleClickPaste:true,rightClick:'menu',clipboardShortcuts:true,ctrlShiftShortcuts:false,windowsClipboardShortcuts:false,zoomShortcuts:true,zoomMouse:true,showScrollbar:true,scrollOnInput:true,scrollModifier:'shift'};
const boot=window.mytermInitialSettings||{};
const terminal=new Terminal({cursorBlink:boot.cursorBlink??true,convertEol:false,fontFamily:JSON.stringify(boot.fontFamily||'Lucida Console')+',Consolas,monospace',fontSize:boot.fontSize||12,scrollback:boot.scrollback??10000,windowsPty:{backend:'conpty',buildNumber:21376},altClickMovesCursor:false,rightClickSelectsWord:false,wordSeparator:' ()[]{}\'"',allowProposedApi:true,theme:boot.theme||{background:'#000000',foreground:'#BFBFBF',cursor:'#BFBFBF'}});
terminal.loadAddon(new Unicode11Addon.Unicode11Addon());terminal.unicode.activeVersion='11';
const fit=new FitAddon.FitAddon();terminal.loadAddon(fit);terminal.open(document.getElementById('terminal'));
// Immutable first-construction evidence; a later settings message cannot mask a bad startup.
window.mytermStartupSnapshot=Object.freeze({background:terminal.options.theme.background,fontSize:terminal.options.fontSize,fontFamily:terminal.options.fontFamily,documentBackground:getComputedStyle(document.documentElement).backgroundColor,colorScheme:getComputedStyle(document.documentElement).colorScheme,seeded:!!window.mytermInitialSettings});
const send=value=>chrome.webview.postMessage(value);
const searchAddon=new SearchAddon.SearchAddon({highlightLimit:1000});terminal.loadAddon(searchAddon);
const searchPanel=document.getElementById('terminal-search'),searchQuery=document.getElementById('search-query'),searchResult=document.getElementById('search-result'),searchCase=document.getElementById('search-case');
let searchTimer,searchLabels=boot.searchLabels||{},searchActive=false;
function findText(previous=false,incremental=false){
 clearTimeout(searchTimer);if(searchPanel.hidden)return;
 const query=searchQuery.value;if(!query){searchAddon.clearDecorations();terminal.clearSelection();searchResult.textContent='';return;}
 const theme=terminal.options.theme;
 const options={caseSensitive:searchCase.getAttribute('aria-pressed')==='true',incremental,decorations:{matchBackground:theme.selectionBackground,activeMatchBackground:theme.selectionBackground,activeMatchBorder:theme.cursor,matchOverviewRuler:theme.cursor,activeMatchColorOverviewRuler:theme.cursor}};
 const found=previous?searchAddon.findPrevious(query,options):searchAddon.findNext(query,options);
 if(!found)searchResult.textContent=searchLabels.none||'No matches';
}
function openSearch(){searchPanel.hidden=false;searchActive=true;searchQuery.focus();searchQuery.select();if(searchQuery.value)findText(false,true);}
function closeSearch(){clearTimeout(searchTimer);searchPanel.hidden=true;searchActive=false;searchAddon.clearDecorations();terminal.clearSelection();terminal.focus();}
searchAddon.onDidChangeResults(({resultIndex,resultCount})=>{searchResult.textContent=resultCount?`${resultIndex<0?'…':resultIndex+1}/${resultCount}`:searchQuery.value?(searchLabels.none||'No matches'):'';});
searchPanel.addEventListener('submit',event=>{event.preventDefault();findText();});
searchQuery.addEventListener('input',()=>{clearTimeout(searchTimer);searchTimer=setTimeout(()=>findText(false,true),120);});
searchPanel.addEventListener('keydown',event=>{if(event.key==='Escape'){event.preventDefault();closeSearch();}else if(event.key==='Enter'&&event.shiftKey){event.preventDefault();findText(true);}event.stopPropagation();});
document.getElementById('search-previous').onclick=()=>findText(true);
document.getElementById('search-close').onclick=closeSearch;
searchCase.onclick=()=>{searchCase.setAttribute('aria-pressed',searchCase.getAttribute('aria-pressed')==='true'?'false':'true');findText(false,true);};
const refit=()=>{const box=document.getElementById('terminal');if(box.clientWidth>40&&box.clientHeight>30)fit.fit();};
const copy=()=>{const data=terminal.getSelection();if(data)send({type:'copy',data});};
const appMouse=()=>terminal.modes.mouseTrackingMode!=='none';
let baseFontSize=12;
function zoom(amount){terminal.options.fontSize=amount===0?baseFontSize:Math.min(40,Math.max(8,terminal.options.fontSize+amount));refit();}
window.mytermPaste=text=>{
 if(typeof text!=='string'||text.length===0)return;
 if(text.length>8*1024*1024){send({type:'inputError',data:'单次粘贴最多 8M 个字符，请分段粘贴。'});return;}
 terminal.paste(text.replace(/\r\n|\n/g,'\r'));terminal.focus();
};
terminal.onData(data=>{terminal.clearSelection();send({type:'input',data});});
terminal.onResize(({cols,rows})=>send({type:'resize',cols,rows}));
terminal.onBell(()=>send({type:'bell'}));
let resizeTimer;
new ResizeObserver(()=>{clearTimeout(resizeTimer);resizeTimer=setTimeout(refit,60)}).observe(document.body);
document.addEventListener('paste',event=>{
 if(searchPanel.contains(event.target))return;
 event.preventDefault();event.stopImmediatePropagation();
 const text=event.clipboardData?.getData('text/plain');
 if(text!==undefined)window.mytermPaste(text);else send({type:'pasteRequest'});
},true);
let selectionPress=null,lastWordClick=null;
document.addEventListener('mousedown',event=>{if(event.button===0)selectionPress={x:event.clientX,y:event.clientY};},true);
function selectClickedWord(event){
 const screen=terminal.element.querySelector('.xterm-screen'),box=screen.getBoundingClientRect();
 const x=Math.floor((event.clientX-box.left)/(box.width/terminal.cols)),y=terminal.buffer.active.viewportY+Math.floor((event.clientY-box.top)/(box.height/terminal.rows));
 if(x<0||x>=terminal.cols||y<0)return;const buffer=terminal.buffer.active,line=buffer.getLine(y);if(!line)return;
 const wholeLine=()=>{let start=y,end=y;while(start>0&&buffer.getLine(start)?.isWrapped)start--;while(end+1<buffer.length&&buffer.getLine(end+1)?.isWrapped)end++;let used=0;const last=buffer.getLine(end);for(let col=0;col<last.length;col++){const cell=last.getCell(col);if(cell?.getChars())used=col+cell.getWidth();}terminal.select(0,start,(end-start)*terminal.cols+used);};
 const word=()=>{const separator=col=>{const chars=line.getCell(col)?.getChars()||'';return chars.length>0&&(terminal.options.wordSeparator.includes(chars)||/\s/u.test(chars));};let start=x,end=x;if(!separator(x)){while(start>0&&!separator(start-1))start--;while(end+1<terminal.cols&&!separator(end+1))end++;}terminal.select(start,y,end-start+1);return {start,end,y};};
 if(preferences.selection==='singleclickword'){if(event.detail>=2)wholeLine();else word();}
 else if(preferences.selection==='doubleclickword'&&event.detail>=2){const now=performance.now(),current=word();if(event.detail>=3||lastWordClick&&now-lastWordClick.time<1500&&current.y===lastWordClick.y&&current.start===lastWordClick.start)wholeLine();lastWordClick={...current,time:now};}
}
document.addEventListener('mouseup',event=>{
 if(searchPanel.contains(event.target))return;
 if(event.button===0){if(selectionPress&&Math.abs(selectionPress.x-event.clientX)<=3&&Math.abs(selectionPress.y-event.clientY)<=3&&(!appMouse()||event.shiftKey)&&preferences.selection!=='drag')selectClickedWord(event);selectionPress=null;if(preferences.copyOnSelect)setTimeout(copy,0);}
});
document.addEventListener('mousedown',event=>{
 if(searchPanel.contains(event.target))return;
 if(event.button!==1||appMouse()&&!event.shiftKey)return;
 event.preventDefault();event.stopImmediatePropagation();
 if(event.ctrlKey&&preferences.zoomMouse)zoom(0);
 else if(event.shiftKey)copy();
 else if(preferences.middleClickPaste)send({type:'pasteRequest'});
},true);
document.addEventListener('auxclick',event=>{if(event.button===1)event.preventDefault();});
document.addEventListener('contextmenu',event=>{
 if(searchPanel.contains(event.target))return;
 event.preventDefault();if(appMouse()&&!event.shiftKey)return;
 if(!event.shiftKey&&preferences.rightClick==='paste')send({type:'pasteRequest'});
 else if(!event.shiftKey&&preferences.rightClick==='enter')send({type:'input',data:'\r'});
 else send({type:'contextMenu',hasSelection:terminal.hasSelection()});
});
let lastPageScroll=0,pageScrollAmount=0;
document.addEventListener('wheel',event=>{
 if(event.ctrlKey&&preferences.zoomMouse){event.preventDefault();event.stopImmediatePropagation();zoom(event.deltaY<0?1:-1);}
 else if(terminal.buffer.active.type==='alternate'&&!preferences.codex&&!appMouse()&&!event.shiftKey&&preferences.alternateScroll!=='standard'){
  event.preventDefault();event.stopImmediatePropagation();const up=event.deltaY<0;
  if(preferences.alternateScroll==='pages'){if(Math.sign(pageScrollAmount)!==Math.sign(event.deltaY))pageScrollAmount=0;pageScrollAmount+=event.deltaY;if(Math.abs(pageScrollAmount)>=48&&performance.now()-lastPageScroll>=180){lastPageScroll=performance.now();pageScrollAmount=0;send({type:'input',data:up?'\x1b[5~':'\x1b[6~'});}}
  else send({type:'input',data:(up?'\x1b[A':'\x1b[B').repeat(4)});
 }
},{capture:true,passive:false});
chrome.webview.addEventListener('message',event=>{
 const msg=event.data;
 if(msg.type==='output'){
  terminal.write(Uint8Array.from(atob(msg.data),c=>c.charCodeAt(0)),()=>{scheduleHighlight();send({type:'ack'});});
 }else if(msg.type==='paste')window.mytermPaste(msg.data);
 else if(msg.type==='copy')copy();
 else if(msg.type==='selectAll'){terminal.selectAll();if(preferences.copyOnSelect)copy();}
 else if(msg.type==='focus'){refit();if(searchActive)searchQuery.focus();else terminal.focus();}
 else if(msg.type==='find')openSearch();
 else if(msg.type==='settings'){
  Object.assign(preferences,msg);baseFontSize=msg.fontSize;
  terminal.options.windowsPty={backend:'conpty',buildNumber:msg.nativeWrap?21376:msg.windowsBuild};
  terminal.options.fontFamily=JSON.stringify(msg.fontFamily)+',Consolas,monospace';
  terminal.options.fontSize=msg.fontSize;terminal.options.scrollback=msg.scrollback;
  terminal.options.cursorBlink=msg.cursorBlink;terminal.options.cursorStyle=msg.cursorStyle;
  terminal.options.drawBoldTextInBrightColors=msg.brightBold;configureHighlight(msg.highlighting,msg.remote);
  terminal.options.scrollOnUserInput=msg.scrollOnInput;terminal.options.theme=msg.theme;
  document.documentElement.style.setProperty('--terminal-bg',msg.theme.background);
  document.documentElement.style.setProperty('--terminal-fg',msg.theme.foreground);
  document.documentElement.style.setProperty('--terminal-accent',msg.theme.cursor);
  const rgb=msg.theme.background.slice(1).match(/../g).map(value=>parseInt(value,16));document.documentElement.style.colorScheme=rgb[0]*.299+rgb[1]*.587+rgb[2]*.114<128?'dark':'light';
  searchLabels=msg.searchLabels;searchQuery.placeholder=searchLabels.find;searchQuery.setAttribute('aria-label',searchLabels.find);searchPanel.setAttribute('aria-label',searchLabels.find);
  for(const [id,label] of [['search-case',searchLabels.matchCase],['search-previous',searchLabels.previous],['search-next',searchLabels.next],['search-close',searchLabels.close]]){const element=document.getElementById(id);element.title=label;element.setAttribute('aria-label',label);}
  if(searchActive&&searchQuery.value)findText(false,true);
  document.body.classList.toggle('hide-scrollbar',!msg.showScrollbar);refit();
 }else if(msg.type==='status')terminal.writeln('\r\n\x1b[90m'+msg.data+'\x1b[0m');
});
window.mytermKeyAction=(event,p=preferences)=>{
 const ctrl=event.ctrlKey&&!event.altKey&&!event.metaKey;
 if(ctrl&&event.code==='Comma')return 'settings';
 if(ctrl&&event.shiftKey&&event.code==='KeyF')return 'find';
 if(event.code==='ContextMenu'||event.shiftKey&&event.code==='F10')return 'menu';
 if(event.altKey&&!event.ctrlKey&&event.code==='Enter')return 'fullscreen';
 if(event.altKey&&!event.ctrlKey&&event.code==='F2')return 'newLocal';
 if(ctrl&&event.code==='Tab')return event.shiftKey?'previousTab':'nextTab';
 if(ctrl&&event.shiftKey&&event.code==='KeyW')return 'closeTab';
 if(ctrl&&p.windowsClipboardShortcuts&&event.code==='KeyC')return event.shiftKey?'interrupt':'copy';
 if(ctrl&&p.windowsClipboardShortcuts&&event.code==='KeyV')return event.shiftKey?'literalPaste':'paste';
 if(p.clipboardShortcuts&&event.code==='Insert'&&!event.altKey&&!event.metaKey){
  if(ctrl&&!event.shiftKey)return 'copy';if(event.shiftKey&&!event.ctrlKey)return 'paste';
 }
 if(ctrl&&event.shiftKey&&p.ctrlShiftShortcuts){
  if(event.code==='KeyC')return 'copy';if(event.code==='KeyV')return 'paste';if(event.code==='KeyA')return 'selectAll';
 }
 if(ctrl&&p.zoomShortcuts){
  if(event.code==='Equal'||event.code==='NumpadAdd')return 'zoomIn';
  if(event.code==='Minus'||event.code==='NumpadSubtract')return 'zoomOut';
  if(event.code==='Digit0'||event.code==='Numpad0')return 'zoomReset';
 }
 const mask=(event.shiftKey?1:0)|(event.altKey?2:0)|(event.ctrlKey?4:0);
 const wanted={shift:1,alt:2,control:4,off:-1}[p.scrollModifier];
 if(!event.metaKey&&mask===wanted){
  const actions={ArrowUp:'lineUp',ArrowDown:'lineDown',PageUp:'pageUp',PageDown:'pageDown',Home:'top',End:'bottom'};
  return actions[event.code]||null;
 }
 return null;
};
window.mytermHandleKey=event=>{
 const action=window.mytermKeyAction(event);if(!action)return true;
 event.preventDefault();if(event.type!=='keydown')return false;
 if(action==='copy')copy();
 else if(action==='paste')send({type:'pasteRequest'});
 else if(action==='interrupt')send({type:'input',data:'\x03'});
 else if(action==='literalPaste')send({type:'input',data:'\x16'});
 else if(action==='selectAll'){terminal.selectAll();if(preferences.copyOnSelect)copy();}
 else if(action==='settings')send({type:'settingsRequest'});
 else if(action==='find')openSearch();
 else if(action==='menu')send({type:'contextMenu',hasSelection:terminal.hasSelection()});
 else if(action==='zoomIn')zoom(1);else if(action==='zoomOut')zoom(-1);else if(action==='zoomReset')zoom(0);
 else if(action==='lineUp')terminal.scrollLines(-1);else if(action==='lineDown')terminal.scrollLines(1);
 else if(action==='pageUp')terminal.scrollPages(-1);else if(action==='pageDown')terminal.scrollPages(1);
 else if(action==='top')terminal.scrollToTop();else if(action==='bottom')terminal.scrollToBottom();
 else send({type:'windowAction',action});
 return false;
};
terminal.attachCustomKeyEventHandler(window.mytermHandleKey);
initializeHighlight();refit();terminal.focus();send({type:'ready',cols:terminal.cols,rows:terminal.rows});
