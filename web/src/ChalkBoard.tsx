/** 🖍️ 학교 칠판 낙서 — 획 단위로 서버에 저장, 직접 지우기 전엔 계속 남음 */
import { useEffect, useRef, useState } from 'react';

export type Stroke = { c: string; w: number; p: number[]; m?: string };
export const BW = 1024, BH = 256;
const BG = '#1f2a24';
const COLORS = ['#f8fafc', '#fde047', '#f9a8d4', '#7dd3fc', '#86efac', '#fca5a5'];

export function drawStrokes(g: CanvasRenderingContext2D, strokes: Stroke[]) {
  g.lineCap = 'round'; g.lineJoin = 'round';
  for (const s of strokes) {
    g.strokeStyle = s.c === 'e' ? BG : s.c;
    g.globalAlpha = s.c === 'e' ? 1 : 0.93;
    g.lineWidth = s.c === 'e' ? s.w * 3 : s.w;
    g.beginPath();
    g.moveTo(s.p[0], s.p[1]);
    if (s.p.length === 2) g.lineTo(s.p[0] + 0.1, s.p[1]);
    for (let i = 2; i < s.p.length; i += 2) g.lineTo(s.p[i], s.p[i + 1]);
    g.stroke();
  }
  g.globalAlpha = 1;
}
function paintBase(g: CanvasRenderingContext2D) {
  g.fillStyle = BG; g.fillRect(0, 0, BW, BH);
  g.fillStyle = 'rgba(255,255,255,0.035)';
  for (let i = 0; i < 40; i++) g.fillRect((i * 263) % BW, (i * 97) % BH, 60, 2); // 분필 자국
}
/** Unity 칠판 텍스처용 PNG blob URL */
export function boardImage(strokes: Stroke[]): Promise<string> {
  const c = document.createElement('canvas'); c.width = BW; c.height = BH;
  const g = c.getContext('2d')!; paintBase(g); drawStrokes(g, strokes);
  return new Promise((res) => c.toBlob((b) => res(b ? URL.createObjectURL(b) : ''), 'image/png'));
}

export default function ChalkBoard(props: { member: string; cid: string; ver: number; onClose: () => void; onSaved: () => void; say: (t: string) => void }) {
  const cv = useRef<HTMLCanvasElement>(null);
  const strokes = useRef<Stroke[]>([]);
  const pending = useRef<Stroke[]>([]);
  const cur = useRef<Stroke | null>(null);
  const [color, setColor] = useState(COLORS[0]);
  const [width, setWidth] = useState(6);
  const [busy, setBusy] = useState(false);
  const canDraw = !!props.member;

  const redraw = () => {
    const g = cv.current?.getContext('2d'); if (!g) return;
    paintBase(g); drawStrokes(g, [...strokes.current, ...pending.current, ...(cur.current ? [cur.current] : [])]);
  };
  const load = async () => {
    try {
      const d = await (await fetch('/api/village/board', { cache: 'no-store' })).json();
      if (d?.success) { strokes.current = d.strokes || []; redraw(); }
    } catch { /* */ }
  };
  useEffect(() => { load(); /* eslint-disable-next-line react-hooks/exhaustive-deps */ }, [props.ver]);

  const post = async (body: object) => {
    const r = await fetch('/api/village/board', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ member: props.member, cid: props.cid, ...body }) });
    return r.json().catch(() => null);
  };
  const flush = async () => {
    if (!pending.current.length) return;
    const send = pending.current.splice(0);
    strokes.current.push(...send);
    const d = await post({ action: 'add', strokes: send });
    if (!d?.success) { props.say(d?.message || '저장하지 못했어요'); await load(); }
    else props.onSaved();
  };
  const pt = (e: React.PointerEvent<HTMLCanvasElement>) => {
    const r = e.currentTarget.getBoundingClientRect();
    return [Math.round(((e.clientX - r.left) / r.width) * BW), Math.round(((e.clientY - r.top) / r.height) * BH)];
  };
  const down = (e: React.PointerEvent<HTMLCanvasElement>) => {
    if (!canDraw) { props.say('멤버로 들어와야 낙서할 수 있어요'); return; }
    e.currentTarget.setPointerCapture(e.pointerId);
    cur.current = { c: color, w: width, p: pt(e) };
    redraw();
  };
  const move = (e: React.PointerEvent<HTMLCanvasElement>) => {
    const s = cur.current; if (!s) return;
    const [x, y] = pt(e); const n = s.p.length;
    if (Math.hypot(x - s.p[n - 2], y - s.p[n - 1]) < 2) return;
    s.p.push(x, y);
    if (s.p.length >= 1200) { pending.current.push(s); cur.current = { c: s.c, w: s.w, p: [x, y] }; }
    redraw();
  };
  const up = () => {
    if (!cur.current) return;
    pending.current.push(cur.current); cur.current = null;
    redraw(); flush();
  };
  const clearAll = async () => {
    if (!confirm('칠판을 전부 지울까요? (모두의 낙서가 지워져요)')) return;
    setBusy(true);
    const d = await post({ action: 'clear' });
    setBusy(false);
    if (!d?.success) { props.say(d?.message || '지우지 못했어요'); return; }
    strokes.current = []; redraw(); props.onSaved();
  };

  return (
    <div className="absolute inset-0 z-50 flex items-center justify-center bg-slate-950/75 p-2" onPointerDown={(e) => e.target === e.currentTarget && props.onClose()}>
      <div className="w-full max-w-5xl rounded-2xl bg-[#5b3b22] border-4 border-[#7a5232] p-2 shadow-2xl">
        <div className="flex items-center gap-2 px-1 pb-2">
          <div className="font-black text-amber-100 text-sm">🖍️ 학교 칠판</div>
          <div className="text-[10px] text-amber-200/70">직접 지우기 전까지 계속 남아요</div>
          <button type="button" onClick={props.onClose} className="ml-auto rounded-lg bg-black/30 px-2 py-0.5 text-amber-100 cursor-pointer">✕</button>
        </div>
        <canvas
          ref={cv}
          width={BW}
          height={BH}
          onPointerDown={down}
          onPointerMove={move}
          onPointerUp={up}
          onPointerCancel={up}
          className="w-full h-auto rounded-md touch-none cursor-crosshair"
        />
        <div className="flex flex-wrap items-center gap-1.5 pt-2">
          {COLORS.map((c) => (
            <button key={c} type="button" onClick={() => setColor(c)} className={`w-7 h-7 rounded-full border-2 cursor-pointer ${color === c ? 'border-white scale-110' : 'border-black/30'}`} style={{ background: c }} />
          ))}
          <button type="button" onClick={() => setColor('e')} className={`rounded-lg px-2 h-7 text-xs font-black cursor-pointer ${color === 'e' ? 'bg-white text-slate-900' : 'bg-black/30 text-amber-100'}`}>🧽 지우개</button>
          <div className="flex gap-1 ml-1">
            {[[3, '가늘게'], [6, '보통'], [12, '굵게']].map(([w, t]) => (
              <button key={w} type="button" onClick={() => setWidth(w as number)} className={`rounded-lg px-2 h-7 text-xs font-bold cursor-pointer ${width === w ? 'bg-amber-200 text-slate-900' : 'bg-black/30 text-amber-100'}`}>{t}</button>
            ))}
          </div>
          <button type="button" disabled={busy || !canDraw} onClick={clearAll} className="ml-auto rounded-lg bg-rose-700 px-2.5 h-7 text-xs font-black text-white cursor-pointer disabled:opacity-40">🗑️ 전체 지우기</button>
        </div>
      </div>
    </div>
  );
}
