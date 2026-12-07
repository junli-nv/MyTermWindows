'use strict';
// Runs in <head>, before stylesheets or xterm. No CDN, storage or theme guess.
const initialSettings=window.mytermInitialSettings;
if(initialSettings?.theme){
 const root=document.documentElement,palette=initialSettings.theme;
 root.style.setProperty('--terminal-bg',palette.background);
 root.style.setProperty('--terminal-fg',palette.foreground);
 root.style.setProperty('--terminal-accent',palette.cursor);
 const rgb=palette.background.slice(1).match(/../g).map(value=>parseInt(value,16));
 root.style.colorScheme=rgb[0]*.299+rgb[1]*.587+rgb[2]*.114<128?'dark':'light';
}
