// Unity(C#) -> React 페이지 브리지. 페이지가 window.__aialUnityBridge 를 먼저 등록해둔다.
mergeInto(LibraryManager.library, {
  AialIsEmbedded: function () {
    return (typeof window !== 'undefined' && window.__aialUnityBridge) ? 1 : 0;
  },
  AialEmit: function (typePtr, payloadPtr) {
    var t = UTF8ToString(typePtr);
    var p = UTF8ToString(payloadPtr);
    try {
      if (window.__aialUnityBridge) window.__aialUnityBridge.emit(t, p);
    } catch (e) { console.error('[AialBridge] emit failed', e); }
  }
});
