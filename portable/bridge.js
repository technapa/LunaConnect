'use strict';
const chrome = {webview:{
 postMessage(message){window.webkit.messageHandlers.luna.postMessage(JSON.stringify(message))},
 addEventListener(_,receive){window.lunaReceive=data=>receive({data})}
}};
