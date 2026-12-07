/** Unity WebGL 로더 (gacha2-web unityCraneEngine 의 축소판) — /unity/build.json 의 파일명으로 로드 */
declare global {
  interface Window {
    createUnityInstance?: (canvas: HTMLCanvasElement, cfg: Record<string, unknown>, progress?: (p: number) => void) => Promise<UnityInstance>;
    __aialUnityBridge?: { emit: (type: string, payload: string) => void };
  }
}
export type UnityInstance = { SendMessage: (obj: string, method: string, arg?: string | number) => void };

const EXT_ERR_RE = /chrome-extension:|moz-extension:|MetaMask|ethereum|inpage\.js|evmAsk|solana/i;

export async function loadUnity(canvas: HTMLCanvasElement, onProgress: (p: number) => void, onEvent: (type: string, data: any) => void): Promise<UnityInstance> {
  window.__aialUnityBridge = {
    emit: (type, payload) => {
      let d: any = {};
      try { d = payload ? JSON.parse(payload) : {}; } catch { /* */ }
      onEvent(type, d);
    },
  };
  const m = await (await fetch('/unity/build.json', { cache: 'no-cache' })).json();
  await new Promise<void>((res, rej) => {
    const s = document.createElement('script');
    s.src = `/unity/Build/${m.loader}`;
    s.onload = () => res();
    s.onerror = () => rej(new Error('Unity 로더를 받지 못했어요'));
    document.head.appendChild(s);
  });
  if (!window.createUnityInstance) throw new Error('createUnityInstance 없음');
  return window.createUnityInstance(
    canvas,
    {
      dataUrl: `/unity/Build/${m.data}`,
      frameworkUrl: `/unity/Build/${m.framework}`,
      codeUrl: `/unity/Build/${m.code}`,
      companyName: 'AIAL',
      productName: 'AIAL Village',
      productVersion: m.version || '1',
      devicePixelRatio: Math.min(window.devicePixelRatio || 1, 2),
      matchWebGLToCanvasSize: true,
      errorHandler: (message: unknown, filename: unknown) => EXT_ERR_RE.test(`${message ?? ''} ${filename ?? ''}`),
    },
    onProgress
  );
}
