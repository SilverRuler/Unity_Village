export const MEMBERS = ['계', '썬빈', '먀미장 킴', '강맹', '엄엉', '자라관', '발발', '재쫄', '주식회사이리', '삼성킴', '문탷', '옥형'];
const COLORS = ['#34d399', '#fbbf24', '#fb7185', '#60a5fa', '#c084fc', '#2dd4bf', '#fb923c', '#22d3ee', '#818cf8', '#38bdf8', '#e879f9', '#a3e635'];
export const memberColor = (n: string) => (MEMBERS.indexOf(n) >= 0 ? COLORS[MEMBERS.indexOf(n)] : n === '운영자' ? '#facc15' : '#94a3b8');

export const BLOCKS: { id: number; name: string; color: string; premium?: boolean }[] = [
  { id: 1, name: '잔디', color: '#5fa83a' }, { id: 2, name: '흙', color: '#8a5a35' }, { id: 3, name: '돌', color: '#8b8f96' },
  { id: 4, name: '조약돌', color: '#9ca3ab' }, { id: 5, name: '모래', color: '#e3d08f' }, { id: 6, name: '원목', color: '#7a5532' },
  { id: 7, name: '판자', color: '#b8894e' }, { id: 8, name: '벽돌', color: '#a8432f' }, { id: 9, name: '유리', color: '#bfe3ff' },
  { id: 10, name: '잎', color: '#3f8a2e' }, { id: 11, name: '흰 양털', color: '#eeeeee' }, { id: 12, name: '빨강', color: '#c0392b' },
  { id: 13, name: '주황', color: '#e67e22' }, { id: 14, name: '노랑', color: '#f1c40f' }, { id: 15, name: '초록', color: '#3fa34d' },
  { id: 16, name: '파랑', color: '#2e6fd8' }, { id: 17, name: '보라', color: '#8e44ad' }, { id: 18, name: '검정', color: '#26262b' },
  // 🪙 SOL 상점 블록 (보관함에서 1개씩 사용)
  { id: 21, name: '다이아 블록', color: '#4fe3e0', premium: true }, { id: 19, name: '금 블록', color: '#e6b422', premium: true },
  { id: 31, name: '자수정', color: '#8b5cf6', premium: true }, { id: 22, name: '석영', color: '#f1eee6', premium: true },
  { id: 32, name: '대리석 기둥', color: '#e2dfd8', premium: true }, { id: 23, name: '랜턴', color: '#ffcf4a', premium: true },
  { id: 24, name: '책장', color: '#8a4b2e', premium: true }, { id: 27, name: '짙은 판자', color: '#4a3320', premium: true },
  { id: 28, name: '기와 지붕', color: '#b8442d', premium: true }, { id: 26, name: '이끼 돌벽돌', color: '#6f8a5c', premium: true },
  { id: 25, name: '벚꽃 잎', color: '#f7a8c8', premium: true }, { id: 33, name: '꽃밭', color: '#79b84a', premium: true },
  { id: 29, name: '하늘 유리', color: '#74c7ff', premium: true }, { id: 30, name: '얼음', color: '#b3e0ff', premium: true },
];
export const isPremium = (id: number) => !!BLOCKS.find((b) => b.id === id)?.premium;

/** 아바타 꾸미기 → Unity 모양 (gacha2-web AvatarDresser.lookForUnity 와 같음). 그림은 /assets (nginx 가 gacha2 에서 서빙) */
const FIG_IMG: Record<string, string> = {
  m0: 'fern.png', m1: 'kitagawa_marine_plush.png', m2: 'rem.png', m3: 'frieren.png', m4: 'tayama_plush.png', m5: 'vanica.png', m6: 'lucy.png',
  m7: 'miku_plush.png', m8: 'nezuko.png', m9: 'reze.png', m10: 'sandrone_plush.png', m11: 'sinobu.png', m12: 'makima_plush.png',
  m17: 'hancock_plush.png', m18: 'albedo_plush.png',
};
function petVisual(key?: string): { kind: string; img?: string; color?: string } | null {
  if (!key) return null;
  const base = window.location.origin;
  if (key === 'bigdoll') return { kind: 'bigdoll', img: `${base}/assets/rangiku_bigdoll.png` };
  if (key === 'bigreze') return { kind: 'bigdoll', img: `${base}/assets/reze_bigdoll.png` };
  if (FIG_IMG[key]) return { kind: 'stand', img: `${base}/assets/${FIG_IMG[key]}` };
  if (key === 'slot777') return { kind: 'jackpot' };
  const poke: Record<string, [string, string]> = { medal_see: ['pokemon_see.png', '#10b981'], medal_ggobu: ['pokemon_ggobu.png', '#0ea5e9'], medal_fire: ['pokemon_fire.png', '#f97316'], m13: ['pokemon_see.png', '#10b981'] };
  if (poke[key]) return { kind: 'capsule', img: `${base}/assets/${poke[key][0]}`, color: poke[key][1] };
  if (key === 'm14') return { kind: 'capsule', img: `${base}/assets/capsule_nami.png`, color: '#ec4899' };
  return { kind: 'capsule', color: key === 'm15' ? '#a855f7' : '#f59e0b' };
}
export function lookForUnity(look?: Record<string, string>): Record<string, string> | undefined {
  if (!look || !Object.keys(look).length) return undefined;
  const { pet, tag: _tag, ...rest } = look;
  const pv = petVisual(pet);
  return { ...rest, ...(pv ? { petKind: pv.kind, ...(pv.img ? { petImg: pv.img } : {}), ...(pv.color ? { petColor: pv.color } : {}) } : {}) };
}

const FONT = 'system-ui, "Malgun Gothic", "Apple SD Gothic Neo", sans-serif';
const urlCache = new Map<string, Promise<string>>();
function canvasUrl(key: string, w: number, h: number, draw: (g: CanvasRenderingContext2D) => void): Promise<string> {
  const hit = urlCache.get(key);
  if (hit) return hit;
  const c = document.createElement('canvas');
  c.width = w; c.height = h;
  draw(c.getContext('2d')!);
  const p = new Promise<string>((res) => c.toBlob((b) => res(b ? URL.createObjectURL(b) : ''), 'image/png'));
  urlCache.set(key, p);
  return p;
}
/** 머리 위 이름표 */
export const nameTag = (name: string, me = false) =>
  canvasUrl(`tag|${name}|${me}`, 312, 80, (g) => {
    g.fillStyle = 'rgba(2,6,23,0.88)';
    g.beginPath(); g.roundRect(4, 4, 304, 72, 36); g.fill();
    g.strokeStyle = memberColor(name); g.lineWidth = 6; g.stroke();
    g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillStyle = '#fff';
    let s = 36; g.font = `900 ${s}px ${FONT}`;
    const t = `${me ? '⭐ ' : ''}${name}`;
    while (g.measureText(t).width > 280 && s > 18) g.font = `900 ${(s -= 2)}px ${FONT}`;
    g.fillText(t, 156, 42);
  });
/** 집 터 팻말 */
export const signImg = (n: number, owner: string | null) =>
  canvasUrl(`sign|${n}|${owner}`, 360, 104, (g) => {
    g.fillStyle = '#3b2a1a'; g.fillRect(0, 0, 360, 104);
    g.strokeStyle = owner ? memberColor(owner) : '#a8a29e'; g.lineWidth = 8; g.strokeRect(4, 4, 352, 96);
    g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillStyle = '#fef3c7';
    let s = 40; g.font = `900 ${s}px ${FONT}`;
    const t = owner === '운영자' ? `#${n} 운영자 집` : owner ? `#${n} ${owner}의 집` : `#${n} 빈 집 터`;
    while (g.measureText(t).width > 330 && s > 18) g.font = `900 ${(s -= 2)}px ${FONT}`;
    g.fillText(t, 180, 54);
  });
/** 공용 건물 팻말 */
export const landmarkSign = (icon: string, name: string) =>
  canvasUrl(`lm|${name}`, 360, 104, (g) => {
    g.fillStyle = '#1e293b'; g.fillRect(0, 0, 360, 104);
    g.strokeStyle = '#facc15'; g.lineWidth = 8; g.strokeRect(4, 4, 352, 96);
    g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillStyle = '#fef9c3';
    g.font = `900 44px ${FONT}`;
    g.fillText(`${icon} ${name}`, 180, 54);
  });
/** 💬 머리 위 말풍선 (최대 2줄) */
export function bubbleImg(text: string): Promise<string> {
  const c = document.createElement('canvas');
  c.width = 400; c.height = 124;
  const g = c.getContext('2d')!;
  g.fillStyle = 'rgba(255,255,255,0.96)';
  g.beginPath(); g.roundRect(4, 4, 392, 100, 22); g.fill();
  g.beginPath(); g.moveTo(180, 102); g.lineTo(200, 122); g.lineTo(220, 102); g.fill();
  g.fillStyle = '#0f172a'; g.textAlign = 'center'; g.textBaseline = 'middle';
  let size = 30; g.font = `800 ${size}px ${FONT}`;
  const lines: string[] = [];
  let cur = '';
  for (const ch of text) { if (g.measureText(cur + ch).width > 360) { lines.push(cur); cur = ch; if (lines.length === 2) break; } else cur += ch; }
  if (lines.length < 2 && cur) lines.push(cur);
  if (lines.length === 2 && text.length > lines.join('').length) lines[1] = lines[1].slice(0, -1) + '…';
  if (lines.length === 1) { while (g.measureText(lines[0]).width > 360 && size > 18) g.font = `800 ${(size -= 2)}px ${FONT}`; g.fillText(lines[0], 200, 54); }
  else { g.fillText(lines[0], 200, 36); g.fillText(lines[1], 200, 74); }
  return new Promise((res) => c.toBlob((b) => res(b ? URL.createObjectURL(b) : ''), 'image/png'));
}
