/** 🗺️ 전체 맵 — 위에서 내려다본 마을 + 집·건물 이름 + 나(빨강)·접속자 위치 */
import { useEffect, useRef, useState } from 'react';
import { BLOCKS, memberColor } from './data';

type Spot = { x: number; z: number; yaw: number };
type Pos = { x: number; z: number; yaw: number } | null;
const EXTRA: Record<number, string> = { 20: '#50371e', 34: '#6b4a2a' };
const COL: Record<number, string> = Object.fromEntries([...BLOCKS.map((b) => [b.id, b.color]), ...Object.entries(EXTRA)]);
const S = 6; // 칸당 픽셀

export default function VillageMap(props: {
  onClose: () => void;
  me: () => Pos;
  others: () => { member: string; x: number; z: number }[];
  plots: { n: number; no?: number; member: string | null; spawn: Spot }[];
  landmarks: { icon: string; name: string; spawn: Spot }[];
}) {
  const base = useRef<HTMLCanvasElement | null>(null);
  const view = useRef<HTMLCanvasElement>(null);
  const [err, setErr] = useState('');
  useEffect(() => {
    let stop = false;
    (async () => {
      try {
        const d = await (await fetch('/api/village/map', { cache: 'no-store' })).json();
        if (!d?.success) throw new Error(d?.message);
        const W = d.w as number;
        const top = Uint8Array.from(atob(d.top), (c) => c.charCodeAt(0));
        const h = Uint8Array.from(atob(d.h), (c) => c.charCodeAt(0));
        const c = document.createElement('canvas');
        c.width = c.height = W * S;
        const g = c.getContext('2d')!;
        const rgb = (hex: string) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
        const img = g.createImageData(W, W);
        for (let i = 0; i < W * W; i++) {
          const [r, gg, b] = rgb(COL[top[i]] || '#ff00ff');
          const k = 0.78 + Math.min(Math.max(h[i] - 3, 0), 12) * 0.03;
          img.data.set([Math.min(255, r * k), Math.min(255, gg * k), Math.min(255, b * k), 255], i * 4);
        }
        const t = document.createElement('canvas'); t.width = t.height = W;
        t.getContext('2d')!.putImageData(img, 0, 0);
        g.imageSmoothingEnabled = false;
        g.drawImage(t, 0, 0, W * S, W * S);
        // 이름표
        g.textAlign = 'center'; g.textBaseline = 'middle';
        const label = (x: number, z: number, text: string, color: string) => {
          g.font = '900 15px "Pretendard", "Noto Sans KR", sans-serif';
          const w = g.measureText(text).width + 10;
          g.fillStyle = 'rgba(15,23,42,0.78)'; g.beginPath(); g.roundRect(x * S - w / 2, z * S - 11, w, 22, 6); g.fill();
          g.fillStyle = color; g.fillText(text, x * S, z * S + 1);
        };
        const inward = (s: Spot, d: number) => [s.x + Math.sin((s.yaw * Math.PI) / 180) * d, s.z + Math.cos((s.yaw * Math.PI) / 180) * d];
        for (const p of props.plots) { const [x, z] = inward(p.spawn, 12); label(x, z, `#${p.no ?? p.n} ${p.member === '운영자' ? '마을 회관' : p.member || '빈 집 터'}`, p.member ? memberColor(p.member) : '#94a3b8'); }
        for (const l of props.landmarks) { const [x, z] = inward(l.spawn, 9); label(x, z, `${l.icon} ${l.name}`, '#fde68a'); }
        label(64, 76, '🎄 광장', '#bbf7d0');
        if (!stop) base.current = c;
      } catch (e) { if (!stop) setErr('지도를 불러오지 못했어요'); }
    })();
    const draw = () => {
      const v = view.current, b = base.current;
      if (!v || !b) return;
      const g = v.getContext('2d')!;
      g.drawImage(b, 0, 0);
      for (const o of props.others()) {
        g.fillStyle = '#ffffff'; g.strokeStyle = '#0f172a'; g.lineWidth = 3;
        g.beginPath(); g.arc(o.x * S, o.z * S, 7, 0, Math.PI * 2); g.fill(); g.stroke();
        g.font = '800 13px sans-serif'; g.textAlign = 'center'; g.fillStyle = '#fff'; g.strokeText(o.member, o.x * S, o.z * S - 14); g.fillText(o.member, o.x * S, o.z * S - 14);
      }
      const me = props.me();
      if (me) {
        const x = me.x * S, z = me.z * S, a = (me.yaw * Math.PI) / 180;
        const dx = Math.sin(a), dz = Math.cos(a);
        const pulse = 12 + 4 * Math.sin(Date.now() / 200);
        g.fillStyle = 'rgba(239,68,68,0.35)'; g.beginPath(); g.arc(x, z, pulse + 6, 0, Math.PI * 2); g.fill();
        g.fillStyle = '#ef4444'; g.strokeStyle = '#ffffff'; g.lineWidth = 3;
        g.beginPath(); g.moveTo(x + dx * 16, z + dz * 16); g.lineTo(x - dz * 9 - dx * 7, z + dx * 9 - dz * 7); g.lineTo(x + dz * 9 - dx * 7, z - dx * 9 - dz * 7); g.closePath(); g.fill(); g.stroke();
        g.beginPath(); g.arc(x, z, 7, 0, Math.PI * 2); g.fill(); g.stroke();
      }
    };
    let raf = 0;
    const loop = () => { draw(); raf = requestAnimationFrame(loop); };
    raf = requestAnimationFrame(loop);
    return () => { stop = true; cancelAnimationFrame(raf); };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);
  return (
    <div className="absolute inset-0 z-50 flex items-center justify-center bg-slate-950/75 p-3" onPointerDown={(e) => e.target === e.currentTarget && props.onClose()}>
      <div className="w-full max-w-[min(92vw,86vh)] flex flex-col rounded-2xl bg-slate-900 border-2 border-sky-400/60">
        <div className="flex items-center gap-2 px-4 py-2.5 border-b border-slate-700">
          <div className="font-black text-sky-300">🗺️ 전체 맵</div>
          <div className="text-[11px] text-slate-400"><span className="text-red-400 font-black">●</span> 나 · <span className="text-white font-black">●</span> 접속 중인 멤버</div>
          <button type="button" onClick={props.onClose} className="ml-auto text-slate-400 cursor-pointer px-1">✕</button>
        </div>
        <div className="p-2">
          {err ? <div className="p-6 text-center text-rose-300 text-sm">{err}</div> : <canvas ref={view} width={128 * S} height={128 * S} className="w-full h-auto rounded-lg bg-slate-800" style={{ imageRendering: 'pixelated' }} />}
        </div>
      </div>
    </div>
  );
}
