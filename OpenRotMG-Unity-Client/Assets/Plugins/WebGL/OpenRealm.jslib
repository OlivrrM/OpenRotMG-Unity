mergeInto(LibraryManager.library, {
    RM_Available: function() { return window.realmBridge && window.realmBridge.available ? 1 : 0; },
    RM_Open: function() { return window.realmBridge.open(); },
    RM_Post: function(url,ptr,n) { return window.realmBridge.post(Pointer_stringify(url),HEAPU8.subarray(ptr,ptr+n)); },
    RM_Send: function(id,ptr,n) { return window.realmBridge.send(id,HEAPU8.subarray(ptr,ptr+n)); },
    RM_Length: function(id) { return window.realmBridge.length(id); },
    RM_Read: function(id,ptr,n) { return window.realmBridge.read(id,HEAPU8.subarray(ptr,ptr+n)); },
    RM_Close: function(id) { window.realmBridge.close(id); },
    RM_Random: function(ptr) {
        try { window.crypto.getRandomValues(HEAPU8.subarray(ptr,ptr+16)); return 1; }
        catch(e) { return 0; }
    },
    RM_Seal: function(key,value,ptr) {
        var sealed=window.realmBridge.seal(Pointer_stringify(key),Pointer_stringify(value));
        if(!sealed || sealed.length!==344) return 0;
        for(var i=0;i<344;i++) HEAPU8[ptr+i]=sealed.charCodeAt(i);
        return 344;
    }
});
