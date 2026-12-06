'use strict';
const preferences={copyOnSelect:true,middleClickPaste:true,rightClick:'menu',clipboardShortcuts:true,ctrlShiftShortcuts:false,windowsClipboardShortcuts:false,zoomShortcuts:true,zoomMouse:true,showScrollbar:true,scrollOnInput:true,scrollModifier:'shift'};
const terminal=new Terminal({cursorBlink:true,convertEol:false,fontFamily:'"Lucida Console",Consolas,monospace',fontSize:12,scrollback:10000,windowsPty:{backend:'conpty'},altClickMovesCursor:false,rightClickSelectsWord:false,wordSeparator:' ()[]{}\'"',allowProposedApi:true,theme:{background:'#000000',foreground:'#BFBFBF',cursor:'#BFBFBF'}});
terminal.loadAddon(new Unicode11Addon.Unicode11Addon());terminal.unicode.activeVersion='11';
const fit=new FitAddon.FitAddon();terminal.loadAddon(fit);terminal.open(document.getElementById('terminal'));
const send=value=>chrome.webview.postMessage(value);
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
let resizeTimer;
new ResizeObserver(()=>{clearTimeout(resizeTimer);resizeTimer=setTimeout(refit,60)}).observe(document.body);
document.addEventListener('paste',event=>{
 event.preventDefault();event.stopImmediatePropagation();
 const text=event.clipboardData?.getData('text/plain');
 if(text!==undefined)window.mytermPaste(text);else send({type:'pasteRequest'});
},true);
document.addEventListener('mouseup',event=>{
 if(event.button===0&&preferences.copyOnSelect)setTimeout(copy,0);
});
document.addEventListener('mousedown',event=>{
 if(event.button!==1||appMouse()&&!event.shiftKey)return;
 event.preventDefault();event.stopImmediatePropagation();
 if(event.ctrlKey&&preferences.zoomMouse)zoom(0);
 else if(event.shiftKey)copy();
 else if(preferences.middleClickPaste)send({type:'pasteRequest'});
},true);
document.addEventListener('auxclick',event=>{if(event.button===1)event.preventDefault();});
document.addEventListener('contextmenu',event=>{
 event.preventDefault();if(appMouse()&&!event.shiftKey)return;
 if(!event.shiftKey&&preferences.rightClick==='paste')send({type:'pasteRequest'});
 else if(!event.shiftKey&&preferences.rightClick==='enter')send({type:'input',data:'\r'});
 else send({type:'contextMenu',hasSelection:terminal.hasSelection()});
});
document.addEventListener('wheel',event=>{
 if(event.ctrlKey&&preferences.zoomMouse){event.preventDefault();event.stopImmediatePropagation();zoom(event.deltaY<0?1:-1);}
},{capture:true,passive:false});
chrome.webview.addEventListener('message',event=>{
 const msg=event.data;
 if(msg.type==='output'){
  terminal.write(Uint8Array.from(atob(msg.data),c=>c.charCodeAt(0)),()=>send({type:'ack'}));
 }else if(msg.type==='paste')window.mytermPaste(msg.data);
 else if(msg.type==='copy')copy();
 else if(msg.type==='selectAll'){terminal.selectAll();if(preferences.copyOnSelect)copy();}
 else if(msg.type==='focus'){refit();terminal.focus();}
 else if(msg.type==='settings'){
  Object.assign(preferences,msg);baseFontSize=msg.fontSize;
  terminal.options.windowsPty={backend:'conpty',buildNumber:msg.nativeWrap?21376:msg.windowsBuild};
  terminal.options.fontFamily=JSON.stringify(msg.fontFamily)+',Consolas,monospace';
  terminal.options.fontSize=msg.fontSize;terminal.options.scrollback=msg.scrollback;
  terminal.options.cursorBlink=msg.cursorBlink;terminal.options.cursorStyle=msg.cursorStyle;
  terminal.options.scrollOnUserInput=msg.scrollOnInput;terminal.options.theme=msg.theme;
  document.documentElement.style.setProperty('--terminal-bg',msg.theme.background);
  document.body.classList.toggle('hide-scrollbar',!msg.showScrollbar);refit();
 }else if(msg.type==='status')terminal.writeln('\r\n\x1b[90m'+msg.data+'\x1b[0m');
});
window.mytermKeyAction=(event,p=preferences)=>{
 const ctrl=event.ctrlKey&&!event.altKey&&!event.metaKey;
 if(ctrl&&event.code==='Comma')return 'settings';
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
 else if(action==='menu')send({type:'contextMenu',hasSelection:terminal.hasSelection()});
 else if(action==='zoomIn')zoom(1);else if(action==='zoomOut')zoom(-1);else if(action==='zoomReset')zoom(0);
 else if(action==='lineUp')terminal.scrollLines(-1);else if(action==='lineDown')terminal.scrollLines(1);
 else if(action==='pageUp')terminal.scrollPages(-1);else if(action==='pageDown')terminal.scrollPages(1);
 else if(action==='top')terminal.scrollToTop();else if(action==='bottom')terminal.scrollToBottom();
 else send({type:'windowAction',action});
 return false;
};
terminal.attachCustomKeyEventHandler(window.mytermHandleKey);
refit();terminal.focus();send({type:'ready',cols:terminal.cols,rows:terminal.rows});
