/**
 * 🧱 AIAL 블록 마을 — village.silverruler.cloud
 *  서버: win.silverruler.cloud /api/village/{world,edit,sync,log} (같은 도메인 /api 로 nginx 프록시)
 *  Unity: /unity (aial-village-unity WebGL). 입력은 전부 React → SendMessage('Game', ...)
 */
import { useCallback, useEffect, useRef, useState } from 'react';
import VillageMap from './VillageMap';
import ChalkBoard, { boardImage } from './ChalkBoard';
import { BLOCKS, MEMBERS, bubbleImg, isPremium, landmarkSign, lookForUnity, memberColor, nameTag, signImg } from './data';
import { loadUnity, type UnityInstance } from './unity';

const CID = (() => {
  let id = localStorage.getItem('aial_client_id') || '';
  if (!/^[\w-]{8,64}$/.test(id)) {
    id = `c${Date.now().toString(36)}${Math.random().toString(36).slice(2, 10)}`;
    localStorage.setItem('aial_client_id', id);
  }
  return id;
})();
const IS_TOUCH = typeof window !== 'undefined' && (navigator.maxTouchPoints > 0 || 'ontouchstart' in window);

type Spot = { x: number; z: number; yaw: number };
type Landmark = { key: string; name: string; icon: string; spawn: Spot; sign: Spot };
type Chat = { id: number; m: string; t: string; at: number };
type Plot = { n: number; no?: number; x0: number; z0: number; x1: number; z1: number; member: string | null; spawn: Spot; sign: Spot };
type World = { seq: number; chunks: Record<string, string>; plots: Plot[]; plaza: { x0: number; z0: number; x1: number; z1: number }; lastPos: (Spot & { y: number }) | null; landmarks: Landmark[]; board?: { x0: number; x1: number; y0: number; y1: number; z: number }; myPlot: number | null; left: number | null; limit: number | null; inv: Record<string, number> | null; extra: number | null; admin: boolean };
type ShopItem = { item: string; block?: number; house?: string; name: string; qty: number; sol: number; desc?: string };
type LogRow = { member: string; kind: 'place' | 'break' | 'house'; owner: string; count: number; at: number; area: string; house?: string };

// 관리자 세션은 서버가 준 HttpOnly 쿠키로만 (비밀번호·토큰을 브라우저 저장소에 두지 않음)
try { sessionStorage.removeItem('aial_village_admin'); } catch { /* 옛 방식 흔적 지우기 */ }
const adminApi = async (action: string, extra: object = {}) => {
  const r = await fetch('/api/village/admin', { method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ action, ...extra }) });
  return r.json().catch(() => null);
};

const ago = (t: number) => {
  const s = Math.max(0, Math.round((Date.now() - t) / 1000));
  return s < 60 ? `${s}초 전` : s < 3600 ? `${Math.floor(s / 60)}분 전` : s < 86400 ? `${Math.floor(s / 3600)}시간 전` : `${Math.floor(s / 86400)}일 전`;
};

export default function App() {
  const [member, setMember] = useState<string>(() => {
    const q = new URLSearchParams(location.search).get('member') || localStorage.getItem('aial_gacha_member') || '';
    return MEMBERS.includes(q) ? q : '';
  });
  const [picking, setPicking] = useState(true);
  const [err, setErr] = useState('');
  const [loadPct, setLoadPct] = useState(0);
  const [inWorld, setInWorld] = useState(false);
  const [sel, setSel] = useState(8);
  const [mode, setMode] = useState<'place' | 'break'>('place');
  const [left, setLeft] = useState<number | null>(null);
  const [limit, setLimit] = useState<number | null>(null);
  const [myPlot, setMyPlot] = useState<number | null>(null);
  const [online, setOnline] = useState<string[]>([]);
  const [toast, setToast] = useState<{ t: string; k: number } | null>(null);
  const [logOpen, setLogOpen] = useState(false);
  const [logFilter, setLogFilter] = useState<'all' | 'break' | 'mine'>('all');
  const [logRows, setLogRows] = useState<LogRow[]>([]);
  const [isAdmin, setIsAdmin] = useState(false);
  const isAdminRef = useRef(false);
  useEffect(() => { isAdminRef.current = isAdmin; }, [isAdmin]);
  useEffect(() => { adminApi('me').then((d) => { if (d?.admin) { setIsAdmin(true); isAdminRef.current = true; } }); }, []);
  const [inv, setInv] = useState<Record<string, number>>({});
  const [extra, setExtra] = useState(0);
  const [shopOpen, setShopOpen] = useState(false);
  const [shop, setShop] = useState<{ items: ShopItem[]; sol: number | null }>({ items: [], sol: null });
  const [buying, setBuying] = useState('');
  const [pickOpen, setPickOpen] = useState(false);
  const [goOpen, setGoOpen] = useState(false);
  // 🎵 BGM: 두 곡을 랜덤으로 끝없이 (ON/OFF 는 기기에 기억)
  const [bgmOn, setBgmOn] = useState(() => localStorage.getItem('aial_village_bgm') !== 'off');
  const bgmRef = useRef<HTMLAudioElement | null>(null);
  const [loginOpen, setLoginOpen] = useState(false);
  const [adminOpen, setAdminOpen] = useState(false);
  const [mapOpen, setMapOpen] = useState(false);
  const othersRef = useRef<{ member: string; x: number; z: number }[]>([]);
  const [locked, setLocked] = useState(false);
  const [chats, setChats] = useState<Chat[]>([]);
  const [chatOpen, setChatOpen] = useState(false);
  const [chatText, setChatText] = useState('');
  const chatSince = useRef(0);
  const chatInput = useRef<HTMLInputElement>(null);
  const landmarksRef = useRef<Landmark[]>([]);
  // 아래 막대 = 블록 10칸 (블록 선택·구매하면 맨 앞으로)
  const [hotbar, setHotbar] = useState<number[]>(() => {
    try {
      const v = JSON.parse(localStorage.getItem('aial_village_hotbar') || 'null');
      if (Array.isArray(v) && v.length) return v.filter((n) => BLOCKS.some((b) => b.id === n)).slice(0, 10);
    } catch { /* */ }
    return [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
  });
  useEffect(() => { localStorage.setItem('aial_village_hotbar', JSON.stringify(hotbar)); }, [hotbar]);
  const pushHot = (id: number) => setHotbar((h) => (h.includes(id) ? h : [id, ...h].slice(0, 10)));
  const cnt = useRef<{ left: number | null; extra: number; inv: Record<string, number>; admin: boolean }>({ left: null, extra: 0, inv: {}, admin: false });
  const syncCounts = (left: number | null, ex: number | null, iv: Record<string, number> | null) => {
    cnt.current.left = left;
    cnt.current.extra = ex ?? 0;
    cnt.current.inv = { ...(iv || {}) };
    setLeft(left);
    setExtra(ex ?? 0);
    setInv({ ...(iv || {}) });
  };

  const canvasRef = useRef<HTMLCanvasElement>(null);
  const unityRef = useRef<UnityInstance | null>(null);
  const unityReady = useRef<Promise<void> | null>(null);
  const readyResolve = useRef<(() => void) | null>(null);
  const memberRef = useRef(member);
  memberRef.current = member;
  const modeRef = useRef(mode);
  modeRef.current = mode;
  const seqRef = useRef(0);
  const posRef = useRef<{ x: number; y: number; z: number; yaw: number } | null>(null);
  const pendingOps = useRef<{ x: number; y: number; z: number; b: number; from: number }[]>([]);
  const looksRef = useRef<Record<string, Record<string, string>>>({});
  const plotsRef = useRef<Plot[]>([]);
  const inWorldRef = useRef(false);
  inWorldRef.current = inWorld;

  const send = useCallback((method: string, arg: string | number = '') => unityRef.current?.SendMessage('Game', method, arg), []);
  const say = useCallback((t: string) => setToast({ t, k: Date.now() }), []);
  useEffect(() => {
    if (!toast) return;
    const id = setTimeout(() => setToast(null), 2200);
    return () => clearTimeout(id);
  }, [toast]);

  // ---------- 서버 ----------
  const loadLooks = useCallback(async () => {
    try {
      const d = await (await fetch(`/api/arcade/look?_t=${Date.now()}`, { cache: 'no-store' })).json();
      if (d?.success && d.looks) looksRef.current = d.looks;
    } catch { /* */ }
  }, []);

  const plazaRef = useRef({ x0: 36, z0: 36, x1: 59, z1: 59 });
  // 🖍️ 학교 칠판
  const boardRect = useRef<World['board'] | null>(null);
  const boardVerRef = useRef(-1);
  const [boardVer, setBoardVer] = useState(0);
  const [boardOpen, setBoardOpen] = useState(false);
  const boardOpenRef = useRef(false);
  useEffect(() => { boardOpenRef.current = boardOpen; }, [boardOpen]);
  const boardImgRef = useRef('');
  const refreshBoard = useCallback(async () => {
    if (!boardRect.current) return;
    try {
      const d = await (await fetch('/api/village/board', { cache: 'no-store' })).json();
      if (!d?.success) return;
      boardVerRef.current = d.ver; setBoardVer(d.ver);
      const img = await boardImage(d.strokes || []);
      send('JsVillageBoard', JSON.stringify({ ...boardRect.current, img }));
      const old = boardImgRef.current; boardImgRef.current = img;
      if (old) setTimeout(() => URL.revokeObjectURL(old), 5000);
    } catch { /* */ }
  }, [send]);
  const pushSigns = useCallback(async (plots: Plot[]) => {
    send('JsVillageRules', JSON.stringify({ admin: isAdminRef.current, me: memberRef.current, plaza: plazaRef.current, plots }));
    const arr = [
      ...(await Promise.all(plots.map(async (p) => ({ ...p.sign, img: await signImg(p.no ?? p.n, p.member) })))),
      ...(await Promise.all(landmarksRef.current.map(async (l) => ({ ...l.sign, img: await landmarkSign(l.icon, l.name) })))),
    ];
    send('JsVillageSigns', JSON.stringify(arr));
  }, [send]);

  const enterWorld = useCallback(async (who: string) => {
    setErr('');
    const r = await fetch(`/api/village/world?member=${encodeURIComponent(who)}&cid=${CID}&_t=${Date.now()}`, { cache: 'no-store' });
    const d = (await r.json().catch(() => null)) as (World & { success: boolean; message?: string }) | null;
    if (!d?.success) throw new Error(d?.message || '마을 정보를 받지 못했어요');
    await unityReady.current;
    await loadLooks();
    seqRef.current = d.seq;
    plotsRef.current = d.plots;
    landmarksRef.current = d.landmarks || [];
    if (d.plaza) plazaRef.current = d.plaza;
    boardRect.current = d.board || null;
    cnt.current.admin = !!d.admin;
    isAdminRef.current = !!d.admin;
    setIsAdmin(!!d.admin);
    syncCounts(d.left, d.extra, d.inv);
    setLimit(d.limit);
    setMyPlot(d.myPlot);
    const look = who ? lookForUnity(looksRef.current[who]) : undefined;
    const mine = d.myPlot ? d.plots.find((p) => p.n === d.myPlot) : null;
    // 다시 들어오면 마지막 위치, 처음이면 내 집 앞 (구경은 광장 남쪽)
    const spawn = d.lastPos ? d.lastPos : mine ? mine.spawn : { x: 64, z: 93, yaw: 180 };
    send('JsVillageEnter', JSON.stringify({ color: memberColor(who), look, tag: who ? await nameTag(who, true) : '', chunks: d.chunks, spawn }));
    send('JsVillageSelect', String(sel));
    send('JsVillageMode', modeRef.current);
    pushSigns(d.plots);
    boardVerRef.current = -1;
    refreshBoard();
    setInWorld(true);
  }, [loadLooks, pushSigns, refreshBoard, send, sel]);

  // Unity 로드 (한 번)
  useEffect(() => {
    if (unityReady.current || !canvasRef.current) return;
    unityReady.current = new Promise<void>((res) => (readyResolve.current = res));
    loadUnity(canvasRef.current, (p) => setLoadPct(Math.round(p * 100)), (type, data) => onUnity.current(type, data))
      .then((u) => {
        unityRef.current = u;
      })
      .catch((e) => setErr(String(e?.message || e)));
  }, []);

  // 편집 묶어 보내기
  const flushEdits = useCallback(async () => {
    const ops = pendingOps.current.splice(0);
    if (!ops.length) return;
    try {
      const r = await fetch('/api/village/edit', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ member: memberRef.current, cid: CID, ops: ops.map(({ x, y, z, b }) => ({ x, y, z, b })) }),
      });
      const d = await r.json().catch(() => null);
      if (!d?.success) {
        send('JsVillageApply', JSON.stringify({ ops: ops.map((o) => ({ x: o.x, y: o.y, z: o.z, b: o.from })) }));
        say(d?.message || '저장하지 못했어요');
        return;
      }
      if (d.rejected?.length) {
        send('JsVillageApply', JSON.stringify({ ops: d.rejected.map((o: any) => ({ x: o.x, y: o.y, z: o.z, b: o.b })) }));
        say(d.rejected[0].reason);
      }
      if (!cnt.current.admin && typeof d.left === 'number') syncCounts(d.left, d.extra, d.inv);
    } catch {
      send('JsVillageApply', JSON.stringify({ ops: ops.map((o) => ({ x: o.x, y: o.y, z: o.z, b: o.from })) }));
      say('연결이 불안정해요');
    }
  }, [say, send]);
  const hotRef = useRef<number[]>([]);
  hotRef.current = hotbar;
  const openChat = () => {
    if (!memberRef.current) { say('멤버로 들어와야 채팅할 수 있어요'); return; }
    setChatOpen(true);
    chatInput.current?.focus(); // 모바일 키보드는 터치와 같은 순간에 포커스해야 뜸 → 입력창은 항상 붙어 있음
  };
  const sendChat = async () => {
    const t = chatText.trim();
    if (!t) return;
    setChatText('');
    try {
      const r = await fetch('/api/village/chat', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ member: memberRef.current, cid: CID, text: t }) });
      const d = await r.json().catch(() => null);
      if (!d?.success) say(d?.message || '보내지 못했어요');
      else send('JsVillageBubble', JSON.stringify({ member: '', img: await bubbleImg(t) }));
    } catch { say('연결이 불안정해요'); }
  };
  // 🏠 멀리서 꾹/우클릭 → 산 집 통째 회수
  const pickBusy = useRef(false);
  const pickHouse = async (c: { x: number; y: number; z: number }) => {
    if (pickBusy.current) return;
    pickBusy.current = true;
    try {
      const w = await (await fetch('/api/village/house', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ action: 'which', member: memberRef.current, ...c }) })).json();
      const h = w?.house;
      if (!h) { say('멀리서는 산 집만 통째로 회수할 수 있어요 · 가까이 가면 블록을 하나씩 부술 수 있어요'); return; }
      if (!h.mine && !cnt.current.admin) { say(`${h.member}님의 ${h.name}이에요`); return; }
      if (!confirm(`🏠 ${h.name}을(를) 통째로 회수할까요?\n보관함에 1채가 돌아와서 언제든 다시 지을 수 있어요.`)) return;
      const r = await fetch('/api/village/house', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ action: 'remove', member: memberRef.current, cid: CID, ...c }) });
      const d = await r.json().catch(() => null);
      if (!d?.success) { say(d?.message || '회수하지 못했어요'); return; }
      if (d.inv) syncCounts(cnt.current.left, d.extra, d.inv);
      setToast({ t: `✅ ${d.message}`, k: Date.now() });
    } catch { say('연결이 불안정해요'); } finally { pickBusy.current = false; }
  };
  const teleport = (sp: Spot, label: string) => {
    send('JsTeleport', JSON.stringify(sp));
    setGoOpen(false);
    setToast({ t: `✅ ${label}(으)로 이동했어요`, k: Date.now() });
  };
  const [chatTick, setChatTick] = useState(0);
  useEffect(() => { const id = setInterval(() => setChatTick((n) => n + 1), 5000); return () => clearInterval(id); }, []);
  const flushTimer = useRef<ReturnType<typeof setTimeout> | null>(null);

  // Unity 이벤트
  const onUnity = useRef<(type: string, d: any) => void>(() => {});
  onUnity.current = (type, d) => {
    if (type === 'unity_ready') readyResolve.current?.();
    else if (type === 'village_pos') posRef.current = d;
    else if (type === 'village_miss') say(d.reason);
    else if (type === 'village_pick') pickHouse(d);
    else if (type === 'village_board') setBoardOpen(true);
    else if (type === 'village_edit') {
      const c = cnt.current;
      for (const o of d.ops || []) {
        // 서버에 보내기 전에 남은 수량 확인 → 부족하면 바로 되돌림 (블록이 '옮겨 다니는' 것처럼 보이지 않게)
        if (!c.admin && o.b > 0) {
          if (isPremium(o.b)) {
            if (!((c.inv[o.b] || 0) > 0)) {
              send('JsVillageApply', JSON.stringify({ ops: [{ x: o.x, y: o.y, z: o.z, b: o.from }] }));
              say(`${BLOCKS.find((b) => b.id === o.b)?.name || '이 블록'}이(가) 보관함에 없어요 — 🛒 상점에서 살 수 있어요`);
              continue;
            }
            c.inv[o.b] -= 1;
            setInv({ ...c.inv });
          } else if ((c.left ?? 0) > 0) {
            c.left = (c.left ?? 0) - 1;
            setLeft(c.left);
          } else if (c.extra > 0) {
            c.extra -= 1;
            setExtra(c.extra);
          } else {
            send('JsVillageApply', JSON.stringify({ ops: [{ x: o.x, y: o.y, z: o.z, b: o.from }] }));
            say('오늘 놓을 수 있는 블록을 다 썼어요 — 🛒 상점에서 추가 블록을 살 수 있어요');
            continue;
          }
        }
        pendingOps.current.push(o);
      }
      if (!flushTimer.current) flushTimer.current = setTimeout(() => { flushTimer.current = null; flushEdits(); }, 150);
    }
  };

  // 1초 동기화
  useEffect(() => {
    if (!inWorld) return;
    let stop = false;
    let busy = false;
    const players = new Map<string, string>();
    const tick = async () => {
      if (busy || stop) return;
      busy = true;
      try {
        const me = memberRef.current;
        const r = await fetch('/api/village/sync', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ member: me, cid: CID, since: seqRef.current, pos: posRef.current, chatSince: chatSince.current }),
        });
        const d = await r.json().catch(() => null);
        if (d?.kicked) {
          setErr(d.message);
          setInWorld(false);
          setPicking(true);
          return;
        }
        if (!d?.success) return;
        if (d.resync) {
          await enterWorld(me);
          return;
        }
        if (d.ops?.length) {
          send('JsVillageApply', JSON.stringify({ ops: d.ops }));
          // 다른 사람 편집으로 집 터 주인이 바뀌진 않지만, 새 멤버가 들어오면 팻말 갱신
        }
        seqRef.current = Math.max(seqRef.current, d.seq);
        const list = await Promise.all(
          (d.players || []).map(async (p: any) => {
            const look = looksRef.current[p.member];
            if (!players.has(p.member)) players.set(p.member, await nameTag(p.member));
            return { ...p, color: memberColor(p.member), look: lookForUnity(look), sig: JSON.stringify(look || {}), tag: players.get(p.member) };
          })
        );
        send('JsVillagePlayers', JSON.stringify(list));
        if (typeof d.boardVer === 'number' && d.boardVer !== boardVerRef.current) { boardVerRef.current = d.boardVer; refreshBoard(); }
        othersRef.current = list.map((p: any) => ({ member: p.member, x: p.x, z: p.z }));
        setOnline(list.map((p) => p.member));
        if (d.chats?.length) {
          const first = chatSince.current === 0;
          chatSince.current = d.chats[d.chats.length - 1].id;
          setChats((c) => [...c, ...d.chats].slice(-40));
          if (!first) for (const c of d.chats as Chat[]) if (Date.now() - c.at < 15000) send('JsVillageBubble', JSON.stringify({ member: c.m === me ? '' : c.m, img: await bubbleImg(c.t) }));
        }
      } catch { /* 다음 틱 */ } finally {
        busy = false;
      }
    };
    tick();
    const id = setInterval(tick, 1000);
    const lk = setInterval(loadLooks, 30_000);
    return () => {
      stop = true;
      clearInterval(id);
      clearInterval(lk);
    };
  }, [inWorld, enterWorld, loadLooks, send]);

  // 집 터 주인 바뀜 반영 (30초)
  useEffect(() => {
    if (!inWorld) return;
    const id = setInterval(async () => {
      try {
        const d = await (await fetch(`/api/village/world?_t=${Date.now()}`, { cache: 'no-store' })).json();
        if (d?.success && JSON.stringify(d.plots) !== JSON.stringify(plotsRef.current)) {
          plotsRef.current = d.plots;
          pushSigns(d.plots);
          if (myPlot === null && memberRef.current) {
            const n = d.plots.find((p: Plot) => p.member === memberRef.current)?.n;
            if (n) setMyPlot(n);
          }
        }
      } catch { /* */ }
    }, 30_000);
    return () => clearInterval(id);
  }, [inWorld, pushSigns, myPlot]);

  // 🛒 상점
  const loadShop = useCallback(async () => {
    try {
      const d = await (await fetch(`/api/village/shop?member=${encodeURIComponent(memberRef.current)}&_t=${Date.now()}`, { cache: 'no-store' })).json();
      if (d?.success) {
        setShop({ items: d.items, sol: typeof d.sol === 'number' ? d.sol : null });
        if (d.inv && !cnt.current.admin) syncCounts(cnt.current.left, d.extra, d.inv);
      }
    } catch { /* */ }
  }, []);
  useEffect(() => { if (shopOpen) loadShop(); }, [shopOpen, loadShop]);
  const build = async (it: ShopItem) => {
    if (!it.house) return;
    if (!confirm(`🏠 ${it.name}을(를) 내 집 터 가운데에 지을까요?\n(집 자리에 블록이 있으면 먼저 비워 주세요)`)) return;
    setBuying(it.item);
    try {
      const r = await fetch('/api/village/house', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ member, cid: CID, house: it.house }) });
      const d = await r.json().catch(() => null);
      if (!d?.success) { say(d?.message || '짓지 못했어요'); return; }
      if (d.inv) syncCounts(cnt.current.left, d.extra, d.inv);
      setToast({ t: `✅ ${d.message}`, k: Date.now() });
      setShopOpen(false);
    } finally {
      setBuying('');
    }
  };
  const buy = async (it: ShopItem, packs: number) => {
    if (!member) { say('멤버로 들어와야 살 수 있어요'); return; }
    if (!confirm(it.house ? `🏠 ${it.name} 1채를 ${it.sol} SOL 에 살까요?\n(사고 나서 '내 집 터에 짓기'를 누르면 바로 지어져요)` : `${it.name} ${it.qty * packs}개를 ${Math.round(it.sol * packs * 1e6) / 1e6} SOL 에 살까요?`)) return;
    setBuying(it.item);
    try {
      const r = await fetch('/api/village/shop', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ member, cid: CID, item: it.item, packs }) });
      const d = await r.json().catch(() => null);
      if (!d?.success) { say(d?.message || '구매하지 못했어요'); return; }
      syncCounts(cnt.current.left, d.extra, d.inv);
      setShop((s) => ({ ...s, sol: d.sol }));
      setToast({ t: `✅ ${d.message}`, k: Date.now() });
      if (it.block) { pushHot(it.block); select(it.block); }
    } finally {
      setBuying('');
    }
  };

  // ---------- 조작 ----------
  const select = useCallback((id: number) => {
    setSel(id);
    setHotbar((h) => (h.includes(id) ? h : [id, ...h].slice(0, 10)));
    send('JsVillageSelect', String(id));
    setMode('place');
    send('JsVillageMode', 'place');
  }, [send]);
  const toggleMode = useCallback((m?: 'place' | 'break') => {
    const next = m ?? (modeRef.current === 'place' ? 'break' : 'place');
    setMode(next);
    send('JsVillageMode', next);
  }, [send]);

  // 🎵 BGM 재생
  useEffect(() => {
    if (!inWorld || !bgmOn) { bgmRef.current?.pause(); return; }
    const SONGS = ['/bgm/login.mp3?v=1', '/bgm/koguryo.mp3?v=1'];
    let a = bgmRef.current;
    if (!a) {
      a = new Audio();
      a.volume = 0.35;
      a.preload = 'auto';
      a.addEventListener('ended', () => { a!.src = SONGS[Math.floor(Math.random() * SONGS.length)]; a!.play().catch(() => {}); });
      a.src = SONGS[Math.floor(Math.random() * SONGS.length)];
      bgmRef.current = a;
    }
    const tryPlay = () => { a!.play().catch(() => {}); };
    tryPlay();
    // 브라우저가 자동 재생을 막으면 첫 터치·클릭·키 입력 때 시작
    const kick = () => { if (a!.paused) tryPlay(); };
    window.addEventListener('pointerdown', kick);
    window.addEventListener('keydown', kick);
    return () => { window.removeEventListener('pointerdown', kick); window.removeEventListener('keydown', kick); };
  }, [inWorld, bgmOn]);
  useEffect(() => () => { bgmRef.current?.pause(); }, []);
  const toggleBgm = () => setBgmOn((v) => { const n = !v; localStorage.setItem('aial_village_bgm', n ? 'on' : 'off'); return n; });

  // 키보드
  useEffect(() => {
    if (!inWorld) return;
    const keys = new Set<string>();
    const pushMove = () => {
      const x = (keys.has('KeyD') || keys.has('ArrowRight') ? 1 : 0) - (keys.has('KeyA') || keys.has('ArrowLeft') ? 1 : 0);
      const y = (keys.has('KeyW') || keys.has('ArrowUp') ? 1 : 0) - (keys.has('KeyS') || keys.has('ArrowDown') ? 1 : 0);
      send('JsMove', `${x}|${y}|${keys.has('ShiftLeft') || keys.has('ShiftRight') ? 1 : 0}`);
    };
    const down = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || boardOpenRef.current) return;
      if (e.code === 'Space') { e.preventDefault(); send('JsVillageJump'); return; }
      if (/^Digit[0-9]$/.test(e.code)) { const k = Number(e.code.slice(5)); const id = hotRef.current[k === 0 ? 9 : k - 1]; if (id) select(id); return; }
      if (e.code === 'KeyQ') { toggleMode(); return; }
      if (e.code === 'KeyR') { send('JsCam', 'reset'); return; }
      if (e.code === 'KeyM') { document.exitPointerLock?.(); setMapOpen((o) => !o); return; }
      if (e.code === 'Enter') { e.preventDefault(); keys.clear(); pushMove(); document.exitPointerLock?.(); openChat(); return; }
      if (/^(Key[WASD]|Arrow\w+|Shift\w+)$/.test(e.code)) {
        if (e.code.startsWith('Arrow')) e.preventDefault();
        keys.add(e.code);
        pushMove();
      }
    };
    const up = (e: KeyboardEvent) => { if (keys.delete(e.code)) pushMove(); };
    const blur = () => { keys.clear(); pushMove(); };
    window.addEventListener('keydown', down);
    window.addEventListener('keyup', up);
    window.addEventListener('blur', blur);
    return () => {
      window.removeEventListener('keydown', down);
      window.removeEventListener('keyup', up);
      window.removeEventListener('blur', blur);
    };
  }, [inWorld, select, send, toggleMode]);

  // 화면 포인터: 클릭/탭 = 놓기·부수기, 드래그 = 시점, 휠·핀치 = 확대
  const ptrs = useRef(new Map<number, { x: number; y: number; sx: number; sy: number; moved: boolean; btn: number; long?: boolean; timer?: ReturnType<typeof setTimeout> }>());
  const pinch = useRef(0);
  const norm = (e: { clientX: number; clientY: number }, el: HTMLElement) => {
    const r = el.getBoundingClientRect();
    return `${((e.clientX - r.left) / r.width).toFixed(4)}|${((e.clientY - r.top) / r.height).toFixed(4)}`;
  };
  const breakAt = (at: string) => {
    send('JsVillageMode', 'break');
    send('JsPoint', `${at}|1`);
    send('JsVillageMode', modeRef.current);
  };
  const isLocked = () => !!document.pointerLockElement;
  const onDown = (e: React.PointerEvent<HTMLDivElement>) => {
    const el = e.currentTarget;
    // 🖱️ PC: 마인크래프트식 — 첫 클릭은 마우스 잠금, 잠긴 뒤엔 화면 가운데(조준점)에 놓기/부수기
    if (e.pointerType === 'mouse') {
      if (!isLocked()) { try { (el.requestPointerLock() as unknown as Promise<void> | undefined)?.catch?.(() => {}); } catch { /* */ } return; }
      if (e.button === 2) breakAt('0.5|0.5');
      else if (e.button === 0) { send('JsPoint', '0.5|0.5|0'); send('JsPoint', '0.5|0.5|1'); }
      return;
    }
    el.setPointerCapture(e.pointerId);
    const p: { x: number; y: number; sx: number; sy: number; moved: boolean; btn: number; long?: boolean; timer?: ReturnType<typeof setTimeout> } = { x: e.clientX, y: e.clientY, sx: e.clientX, sy: e.clientY, moved: false, btn: e.button };
    ptrs.current.set(e.pointerId, p);
    // 📱 꾹 누르기(0.45초) = 그 블록 회수(부수기)
    {
      const at = norm(e, el);
      send('JsPoint', `${at}|0`);
      p.timer = setTimeout(() => {
        if (p.moved || ptrs.current.size !== 1 || !ptrs.current.has(e.pointerId)) return;
        p.long = true;
        navigator.vibrate?.(25);
        breakAt(at);
      }, 450);
    }
    if (ptrs.current.size === 2) {
      for (const q of ptrs.current.values()) if (q.timer) clearTimeout(q.timer);
      const [a, b] = [...ptrs.current.values()];
      pinch.current = Math.hypot(a.x - b.x, a.y - b.y);
    }
  };
  const onMove = (e: React.PointerEvent<HTMLDivElement>) => {
    if (e.pointerType === 'mouse') {
      if (isLocked()) send('JsCam', `${(e.movementX * 0.22).toFixed(2)}|${(e.movementY * 0.16).toFixed(2)}|0`);
      return;
    }
    const p = ptrs.current.get(e.pointerId);
    if (!p) return;
    const dx = e.clientX - p.x, dy = e.clientY - p.y;
    p.x = e.clientX; p.y = e.clientY;
    if (Math.hypot(p.x - p.sx, p.y - p.sy) > 8) { p.moved = true; if (p.timer) clearTimeout(p.timer); }
    if (ptrs.current.size === 2) {
      const [a, b] = [...ptrs.current.values()];
      const d = Math.hypot(a.x - b.x, a.y - b.y);
      if (pinch.current > 0 && d > 0) send('JsCam', `0|0|${(pinch.current / d).toFixed(4)}`);
      pinch.current = d;
      return;
    }
    if (p.moved) send('JsCam', `${(dx * 0.3).toFixed(2)}|${(dy * 0.2).toFixed(2)}|0`);
  };
  const onUp = (e: React.PointerEvent<HTMLDivElement>) => {
    const p = ptrs.current.get(e.pointerId);
    ptrs.current.delete(e.pointerId);
    if (p?.timer) clearTimeout(p.timer);
    if (ptrs.current.size < 2) pinch.current = 0;
    if (!p || p.moved || p.long) return;
    const at = norm(e, e.currentTarget);
    if (p.btn === 2) { breakAt(at); return; } // PC 우클릭 = 부수기
    if (p.btn !== 0) return;
    send('JsPoint', `${at}|0`);
    send('JsPoint', `${at}|1`);
  };
  useEffect(() => {
    const ch = () => { const l = !!document.pointerLockElement; setLocked(l); if (l) send('JsPoint', '0.5|0.5|0'); };
    document.addEventListener('pointerlockchange', ch);
    // 잠긴 동안 WASD로 움직여도 조준 블록이 따라오게
    const id = setInterval(() => { if (document.pointerLockElement) send('JsPoint', '0.5|0.5|0'); }, 100);
    return () => { document.removeEventListener('pointerlockchange', ch); clearInterval(id); };
  }, [send]);
  useEffect(() => { if (mapOpen || goOpen || chatOpen || shopOpen || pickOpen || boardOpen || adminOpen || loginOpen) document.exitPointerLock?.(); }, [mapOpen, goOpen, chatOpen, shopOpen, pickOpen, boardOpen, adminOpen, loginOpen]);
  const onWheel = (e: React.WheelEvent) => send('JsCam', `0|0|${e.deltaY > 0 ? 1.1 : 0.9}`);

  // 터치 스틱
  const stick = useRef<{ id: number; cx: number; cy: number } | null>(null);
  const [knob, setKnob] = useState<{ x: number; y: number } | null>(null);
  const stickDown = (e: React.PointerEvent<HTMLDivElement>) => {
    e.stopPropagation();
    e.currentTarget.setPointerCapture(e.pointerId);
    const r = e.currentTarget.getBoundingClientRect();
    stick.current = { id: e.pointerId, cx: r.left + r.width / 2, cy: r.top + r.height / 2 };
    stickMove(e);
  };
  const stickMove = (e: React.PointerEvent<HTMLDivElement>) => {
    const s = stick.current;
    if (!s || s.id !== e.pointerId) return;
    e.stopPropagation();
    let dx = (e.clientX - s.cx) / 48, dy = (e.clientY - s.cy) / 48;
    const m = Math.hypot(dx, dy);
    if (m > 1) { dx /= m; dy /= m; }
    setKnob({ x: dx, y: dy });
    send('JsMove', `${dx.toFixed(3)}|${(-dy).toFixed(3)}|${m > 0.95 ? 1 : 0}`);
  };
  const stickUp = (e: React.PointerEvent<HTMLDivElement>) => {
    if (stick.current?.id !== e.pointerId) return;
    e.stopPropagation();
    stick.current = null;
    setKnob(null);
    send('JsMove', '0|0|0');
  };

  // 📱 오른쪽 시점 스틱: 누르고 있는 동안 계속 회전 (오른쪽 = 오른쪽으로 돌기, 위 = 올려다보기)
  const look = useRef<{ id: number; cx: number; cy: number; x: number; y: number } | null>(null);
  const [lookKnob, setLookKnob] = useState<{ x: number; y: number } | null>(null);
  const lookRaf = useRef(0);
  const lookLoop = useCallback(() => {
    let last = performance.now();
    const step = (t: number) => {
      const L = look.current;
      if (!L) { lookRaf.current = 0; return; }
      const dt = Math.min(0.05, (t - last) / 1000);
      last = t;
      // 12-08 민감도 50 → 85 (×1.7) + 덜 당겨도 잘 돌게 곡선 완화(1.6 → 1.2)
      const k = (v: number) => Math.sign(v) * Math.pow(Math.abs(v), 1.2);
      if (Math.abs(L.x) > 0.06 || Math.abs(L.y) > 0.06) send('JsCam', `${(k(L.x) * 272 * dt).toFixed(3)}|${(k(L.y) * 153 * dt).toFixed(3)}|0`);
      lookRaf.current = requestAnimationFrame(step);
    };
    lookRaf.current = requestAnimationFrame(step);
  }, [send]);
  const lookSet = (e: React.PointerEvent<HTMLDivElement>) => {
    const L = look.current;
    if (!L || L.id !== e.pointerId) return;
    let dx = (e.clientX - L.cx) / 48, dy = (e.clientY - L.cy) / 48;
    const m = Math.hypot(dx, dy);
    if (m > 1) { dx /= m; dy /= m; }
    L.x = dx; L.y = dy;
    setLookKnob({ x: dx, y: dy });
  };
  const lookDown = (e: React.PointerEvent<HTMLDivElement>) => {
    e.stopPropagation();
    e.currentTarget.setPointerCapture(e.pointerId);
    const r = e.currentTarget.getBoundingClientRect();
    look.current = { id: e.pointerId, cx: r.left + r.width / 2, cy: r.top + r.height / 2, x: 0, y: 0 };
    lookSet(e);
    if (!lookRaf.current) lookLoop();
  };
  const lookMove = (e: React.PointerEvent<HTMLDivElement>) => { if (look.current?.id === e.pointerId) { e.stopPropagation(); lookSet(e); } };
  const lookUp = (e: React.PointerEvent<HTMLDivElement>) => {
    if (look.current?.id !== e.pointerId) return;
    e.stopPropagation();
    look.current = null;
    setLookKnob(null);
  };
  useEffect(() => () => cancelAnimationFrame(lookRaf.current), []);

  // 기록
  useEffect(() => {
    if (!logOpen) return;
    let stop = false;
    const load = async () => {
      try {
        const d = await (await fetch(`/api/village/log?filter=${logFilter}&member=${encodeURIComponent(member)}&_t=${Date.now()}`, { cache: 'no-store' })).json();
        if (!stop && d?.success) setLogRows(d.rows);
      } catch { /* */ }
    };
    load();
    const id = setInterval(load, 5000);
    return () => { stop = true; clearInterval(id); };
  }, [logOpen, logFilter, member]);

  const start = async (who: string) => {
    setMember(who);
    if (who) localStorage.setItem('aial_gacha_member', who);
    setPicking(false);
    try {
      await enterWorld(who);
    } catch (e: any) {
      setErr(String(e?.message || e));
      setPicking(true);
    }
  };
  const [loginId, setLoginId] = useState('');
  const [loginPw, setLoginPw] = useState('');
  const [loginErr, setLoginErr] = useState('');
  const [loginBusy, setLoginBusy] = useState(false);
  const adminLogin = () => { setLoginId(''); setLoginPw(''); setLoginErr(''); setLoginOpen(true); };
  const submitLogin = async () => {
    if (!loginId || !loginPw || loginBusy) return;
    setLoginBusy(true); setLoginErr('');
    try {
      const d = await adminApi('login', { id: loginId, pw: loginPw });
      if (!d?.success) { setLoginErr(d?.message || '로그인하지 못했어요'); return; }
      setLoginPw(''); setLoginOpen(false);
      setIsAdmin(true); isAdminRef.current = true; cnt.current.admin = true;
      if (inWorld) { await enterWorld(memberRef.current); say('🔐 관리자로 로그인했어요'); }
    } catch { setLoginErr('연결이 불안정해요'); } finally { setLoginBusy(false); setLoginPw(''); }
  };
  const adminLogout = async () => {
    if (!confirm('관리자 로그아웃할까요?')) return;
    await adminApi('logout');
    setIsAdmin(false); isAdminRef.current = false;
    setAdminOpen(false);
    cnt.current.admin = false;
    if (inWorld) await enterWorld(memberRef.current);
  };
  const [adminStat, setAdminStat] = useState<{ damaged: number; pending: number } | null>(null);
  const [adminBusy, setAdminBusy] = useState(false);
  const openAdmin = async () => {
    setAdminOpen(true); setAdminStat(null);
    const d = await adminApi('status');
    if (d?.success) setAdminStat({ damaged: d.damaged, pending: d.pending });
    else { say(d?.message || '관리자 정보를 받지 못했어요'); if (r401(d)) { setIsAdmin(false); isAdminRef.current = false; setAdminOpen(false); } }
  };
  const r401 = (d: any) => d?.message === '관리자 로그인이 필요해요.';
  const restoreBase = async () => {
    if (!confirm('부서진 기본 지형(도로·장식·건물·땅)을 모두 원래대로 복구할까요?\n멤버 집 터 안은 건드리지 않아요.')) return;
    setAdminBusy(true);
    const d = await adminApi('restoreBase');
    setAdminBusy(false);
    if (!d?.success) { say(d?.message || '복구하지 못했어요'); if (r401(d)) { setIsAdmin(false); isAdminRef.current = false; setAdminOpen(false); } return; }
    setToast({ t: `✅ ${d.message}`, k: Date.now() });
    const s2 = await adminApi('status');
    if (s2?.success) setAdminStat({ damaged: s2.damaged, pending: s2.pending });
  };

  const myPlotInfo = myPlot ? plotsRef.current.find((p) => p.n === myPlot) : null;

  return (
    <div className="fixed inset-0 bg-[#8ec5ff]" onContextMenu={(e) => e.preventDefault()}>
      <canvas id="aial-village-canvas" ref={canvasRef} className="absolute inset-0 w-full h-full block pointer-events-none" />

      {inWorld && (
        <div
          className="absolute inset-0 touch-none"
          onPointerDown={onDown}
          onPointerMove={onMove}
          onPointerUp={onUp}
          onPointerCancel={onUp}
          onWheel={onWheel}
        />
      )}

      {/* 위: 정보 */}
      {inWorld && (
        <div className="absolute inset-x-0 top-2 flex justify-center pointer-events-none px-24">
          <div className="rounded-xl bg-slate-950/80 border border-emerald-400/50 px-3 py-1.5 text-[11px] font-bold text-center leading-snug">
            🧱 블록 마을 · {member || '구경 중'}
            {myPlotInfo && <span className="text-amber-300"> · 내 집 터 #{myPlotInfo.no ?? myPlotInfo.n}</span>}
            {left !== null && <span className="text-emerald-300"> · 오늘 남은 블록 {left}/{limit}{extra > 0 ? ` (+추가 ${extra})` : ''}</span>}
            {isAdmin && <span className="text-rose-300"> · 관리자</span>}
            <div className="text-[10px] text-slate-400 font-normal">
              {IS_TOUCH ? '탭: 놓기 · 꾹: 블록 회수 (멀리 축소해서 꾹: 내 집 통째 회수) · 왼쪽 스틱: 이동 · 오른쪽 스틱: 시점 · 두 손가락: 확대' : 'WASD 이동 · Shift 달리기 · Space 점프 · 좌클릭 놓기 · 우클릭 부수기(멀리 축소하면 내 집 통째 회수) · 클릭 후 마우스로 시점(Esc 풀기) · 휠 확대 · M 전체 맵 · 1~0 블록 · Q 전환 · R 시점 초기화'}
            </div>
          </div>
        </div>
      )}
      {inWorld && (
        <div className="absolute left-2 top-2 flex flex-col gap-1 items-start">
          <a href="https://win.silverruler.cloud" className="rounded-lg bg-slate-900/90 border border-slate-600 px-2 py-1 text-[11px] font-bold text-slate-300">← 식사배틀</a>
          <button type="button" onClick={() => setLogOpen((v) => !v)} className="rounded-lg bg-slate-900/90 border border-slate-600 px-2 py-1 text-[11px] font-bold text-slate-300 cursor-pointer">📜 기록</button>
          <button type="button" onClick={isAdmin ? adminLogout : adminLogin} className={`rounded-lg border px-2 py-1 text-[11px] font-bold cursor-pointer ${isAdmin ? 'bg-rose-900/90 border-rose-500 text-rose-100' : 'bg-slate-900/90 border-slate-600 text-slate-300'}`}>{isAdmin ? '🔓 관리자 ✓' : '🔐 관리자'}</button>
          {isAdmin && <button type="button" onClick={openAdmin} className="rounded-lg bg-rose-600 border border-rose-300 px-2 py-1 text-[11px] font-black text-white cursor-pointer">🛠️ 관리자 기능</button>}
        </div>
      )}
      {inWorld && (
        <div className="absolute right-2 top-2 flex flex-col items-end gap-1 max-w-[34%]">
          <div className="rounded-lg bg-slate-950/80 border border-slate-700 px-2 py-1 text-[10px] text-slate-300 max-w-full pointer-events-none">
            <div className="font-black text-emerald-300">접속 {online.length + 1}명</div>
            <div className="truncate">{[member || '나', ...online].join(' · ')}</div>
          </div>
          <button type="button" onClick={toggleBgm} className={`rounded-lg border px-2 py-1 text-[11px] font-black cursor-pointer ${bgmOn ? 'bg-amber-500 border-amber-200 text-slate-900' : 'bg-slate-800 border-slate-500 text-slate-400'}`}>{bgmOn ? '🎵 BGM ON' : '🔇 BGM OFF'}</button>
          <button type="button" onClick={() => setMapOpen(true)} className="rounded-lg bg-sky-600 border border-sky-300 px-2 py-1 text-[11px] font-black text-white cursor-pointer">🗺️ 전체 맵</button>
          <button type="button" onClick={() => setGoOpen(true)} className="rounded-lg bg-violet-600 border border-violet-300 px-2 py-1 text-[11px] font-black text-white cursor-pointer">🚀 빠른 이동</button>
          {!IS_TOUCH && <button type="button" onClick={openChat} className="rounded-lg bg-slate-800 border border-slate-500 px-2 py-1 text-[11px] font-bold text-slate-200 cursor-pointer">💬 채팅 (Enter)</button>}
        </div>
      )}

      {/* 기록 */}
      {logOpen && (
        <div className="absolute left-2 top-20 w-72 max-h-[60%] flex flex-col rounded-xl bg-slate-950/90 border border-slate-600 text-[11px]">
          <div className="flex gap-1 p-1.5 border-b border-slate-700">
            {(['all', 'break', 'mine'] as const).map((f) => (
              <button key={f} type="button" onClick={() => setLogFilter(f)} className={`rounded px-2 py-0.5 font-bold cursor-pointer ${logFilter === f ? 'bg-emerald-600 text-white' : 'bg-slate-800 text-slate-300'}`}>
                {f === 'all' ? '전체' : f === 'break' ? '부수기만' : '내 블록 부숨'}
              </button>
            ))}
            <button type="button" onClick={() => setLogOpen(false)} className="ml-auto px-1.5 text-slate-400 cursor-pointer">✕</button>
          </div>
          <div className="overflow-y-auto p-1.5 space-y-1">
            {!logRows.length && <div className="text-slate-500 p-2">기록이 없어요</div>}
            {logRows.map((r, i) => (
              <div key={i} className="flex gap-1.5">
                <span className="text-slate-500 shrink-0 w-14">{ago(r.at)}</span>
                <span>
                  <b style={{ color: memberColor(r.member) }}>{r.member}</b>
                  {r.kind === 'house' ? ` 🏠 ${r.house} 지음` : r.kind === 'place' ? ` 블록 ${r.count}개 놓음` : r.owner && r.owner !== r.member ? <> 이(가) <b style={{ color: memberColor(r.owner) }}>{r.owner}</b>의 블록 {r.count}개 부숨</> : ` 블록 ${r.count}개 부숨`}
                  <span className="text-slate-500"> · {r.area === 'plaza' ? '광장' : r.area === 'common' ? '공용' : `집 터 #${r.area.replace('plot', '')}`}</span>
                </span>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* 아래: 블록 막대 */}
      {inWorld && (
        <div className="absolute inset-x-0 bottom-2 flex flex-col items-center gap-1.5 pointer-events-none">
          <div className="flex items-center gap-1.5 pointer-events-auto">
            <button type="button" onClick={() => toggleMode()} className={`rounded-lg px-2.5 py-1.5 text-[11px] font-black border cursor-pointer text-white ${mode === 'break' ? 'bg-rose-600 border-rose-300' : 'bg-emerald-600 border-emerald-300'}`}>
              {mode === 'break' ? '⛏ 부수기' : '🧱 놓기'}
            </button>
            <button type="button" onClick={() => setShopOpen(true)} className="rounded-lg px-2.5 py-1.5 text-[11px] font-black border bg-amber-500 border-amber-200 text-slate-950 cursor-pointer">🛒 상점</button>
            <button type="button" onClick={() => setPickOpen(true)} className="rounded-lg px-2.5 py-1.5 text-[11px] font-black border bg-sky-600 border-sky-200 text-white cursor-pointer">🧱 블록 선택</button>
            <button type="button" onClick={() => send('JsCam', 'reset')} className="rounded-lg px-2 py-1.5 text-[11px] font-bold border bg-slate-800 border-slate-500 text-slate-200 cursor-pointer">🎥 시점</button>
          </div>
          <div className="max-w-full overflow-x-auto pointer-events-auto">
            <div className="flex gap-1 px-2 py-1 rounded-xl bg-slate-950/80 border border-slate-700">
              {hotbar.map((id) => BLOCKS.find((b) => b.id === id)!).filter(Boolean).map((b, i) => (
                <button
                  key={b.id}
                  type="button"
                  title={`${i + 1 === 10 ? 0 : i + 1}: ${b.name}${b.premium ? ` (보관함 ${isAdmin ? '∞' : inv[b.id] || 0}개)` : ''}`}
                  onClick={() => select(b.id)}
                  className={`relative shrink-0 w-8 h-8 rounded-md border-2 cursor-pointer ${sel === b.id && mode === 'place' ? 'border-amber-300 scale-110' : b.premium ? 'border-amber-500/70' : 'border-slate-600'}`}
                  style={{ background: b.color, opacity: b.id === 9 || b.id === 29 || b.id === 30 ? 0.75 : 1 }}
                >
                  {!IS_TOUCH && <span className="absolute left-0.5 top-0 text-[8px] font-black text-white drop-shadow">{i === 9 ? 0 : i + 1}</span>}
                  {b.premium && <span className="absolute right-0 bottom-0 rounded-sm bg-slate-950/80 px-0.5 text-[8px] font-black text-amber-300 leading-tight">{isAdmin ? '∞' : inv[b.id] || 0}</span>}
                </button>
              ))}
            </div>
          </div>
        </div>
      )}

      {/* 터치: 스틱 + 점프 */}
      {inWorld && IS_TOUCH && (
        <>
          <button
            type="button"
            onClick={(e) => { e.stopPropagation(); openChat(); }}
            className="absolute left-1/2 -translate-x-1/2 bottom-[8.25rem] w-14 h-14 rounded-full bg-emerald-600/85 border-2 border-emerald-200 text-white text-xl touch-none"
          >
            💬
          </button>
          <div
            className="absolute left-5 bottom-28 w-28 h-28 rounded-full bg-slate-950/35 border-2 border-white/30 touch-none"
            onPointerDown={stickDown}
            onPointerMove={stickMove}
            onPointerUp={stickUp}
            onPointerCancel={stickUp}
          >
            <div
              className="absolute w-12 h-12 rounded-full bg-white/60 left-1/2 top-1/2 pointer-events-none"
              style={{ transform: `translate(calc(-50% + ${(knob?.x || 0) * 40}px), calc(-50% + ${(knob?.y || 0) * 40}px))` }}
            />
          </div>
          {/* 오른쪽: 시점 스틱 (왼쪽 이동 스틱과 같은 크기) + 그 위 점프 */}
          <div
            className="absolute right-5 bottom-28 w-28 h-28 rounded-full bg-slate-950/35 border-2 border-white/30 touch-none"
            onPointerDown={lookDown}
            onPointerMove={lookMove}
            onPointerUp={lookUp}
            onPointerCancel={lookUp}
          >
            <div className="absolute inset-0 flex items-center justify-center text-[10px] font-black text-white/40 pointer-events-none">시점</div>
            <div
              className="absolute w-12 h-12 rounded-full bg-white/60 left-1/2 top-1/2 pointer-events-none"
              style={{ transform: `translate(calc(-50% + ${(lookKnob?.x || 0) * 40}px), calc(-50% + ${(lookKnob?.y || 0) * 40}px))` }}
            />
          </div>
          <button
            type="button"
            onPointerDown={(e) => { e.stopPropagation(); e.preventDefault(); send('JsVillageJump'); }}
            className="absolute right-[2.75rem] bottom-[15.5rem] w-16 h-16 rounded-full bg-sky-600/80 border-2 border-sky-200 text-white font-black text-sm touch-none"
          >
            ⤒
          </button>
        </>
      )}

      {/* 💬 채팅 기록 (최근 60초, 5줄) */}
      {inWorld && (() => {
        void chatTick;
        const recent = chats.filter((c) => Date.now() - c.at < 60_000).slice(-5);
        return recent.length > 0 && !logOpen ? (
          <div className="absolute left-2 top-24 w-64 max-w-[60%] space-y-0.5 pointer-events-none">
            {recent.map((c) => (
              <div key={c.id} className="rounded-md bg-slate-950/70 px-2 py-0.5 text-[11px] leading-snug break-all">
                <b style={{ color: memberColor(c.m) }}>{c.m}</b> <span className="text-slate-100">{c.t}</span>
              </div>
            ))}
          </div>
        ) : null;
      })()}
      {inWorld && (
        <div className={`absolute inset-x-0 bottom-0 z-50 flex gap-1.5 p-2 bg-slate-950/90 border-t border-slate-600 transition-transform ${chatOpen ? '' : 'translate-y-[200%] pointer-events-none'}`}>
          <input
            ref={chatInput}
            value={chatText}
            maxLength={120}
            onChange={(e) => setChatText(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !e.nativeEvent.isComposing) { e.preventDefault(); sendChat(); chatInput.current?.blur(); setChatOpen(false); }
              if (e.key === 'Escape') { chatInput.current?.blur(); setChatOpen(false); }
            }}
            placeholder="메시지 입력 (Enter 보내기 · Esc 닫기)"
            className="flex-1 min-w-0 rounded-lg bg-slate-800 border border-slate-600 px-3 py-2 text-sm text-white outline-none focus:border-emerald-400 select-text"
          />
          <button type="button" onClick={() => { sendChat(); setChatOpen(false); }} className="rounded-lg bg-emerald-600 px-3 text-sm font-black text-white cursor-pointer">보내기</button>
          <button type="button" onClick={() => { chatInput.current?.blur(); setChatOpen(false); }} className="rounded-lg bg-slate-700 px-2 text-sm text-slate-300 cursor-pointer">✕</button>
        </div>
      )}
      {loginOpen && (
        <div className="absolute inset-0 z-[60] flex items-center justify-center bg-slate-950/75 p-3" onPointerDown={(e) => e.target === e.currentTarget && setLoginOpen(false)}>
          <form
            className="w-full max-w-xs rounded-2xl bg-slate-900 border-2 border-rose-400/60 p-4 space-y-2.5"
            autoComplete="off"
            onSubmit={(e) => { e.preventDefault(); submitLogin(); }}
          >
            <div className="flex items-center">
              <div className="font-black text-rose-300">🔐 관리자 로그인</div>
              <button type="button" onClick={() => setLoginOpen(false)} className="ml-auto text-slate-400 cursor-pointer px-1">✕</button>
            </div>
            <input value={loginId} onChange={(e) => setLoginId(e.target.value)} placeholder="아이디" autoFocus autoComplete="off" className="w-full rounded-lg bg-slate-800 border border-slate-600 px-3 py-2 text-sm text-white outline-none focus:border-rose-400 select-text" />
            <input value={loginPw} onChange={(e) => setLoginPw(e.target.value)} placeholder="비밀번호" type="password" autoComplete="new-password" className="w-full rounded-lg bg-slate-800 border border-slate-600 px-3 py-2 text-sm text-white outline-none focus:border-rose-400 select-text" />
            {loginErr && <div className="text-[11px] text-rose-300 font-bold">{loginErr}</div>}
            <button type="submit" disabled={loginBusy || !loginId || !loginPw} className="w-full rounded-lg bg-rose-600 py-2 text-sm font-black text-white cursor-pointer disabled:opacity-40">{loginBusy ? '확인 중…' : '로그인'}</button>
            <div className="text-[10px] text-slate-500">서버에서 확인한 뒤 로그인돼요 · 비밀번호는 이 기기에 저장되지 않아요</div>
          </form>
        </div>
      )}
      {adminOpen && (
        <div className="absolute inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-3" onPointerDown={(e) => e.target === e.currentTarget && setAdminOpen(false)}>
          <div className="w-full max-w-sm rounded-2xl bg-slate-900 border-2 border-rose-400/60">
            <div className="flex items-center gap-2 px-4 py-3 border-b border-slate-700">
              <div className="font-black text-rose-300">🛠️ 관리자 기능</div>
              <button type="button" onClick={() => setAdminOpen(false)} className="ml-auto text-slate-400 cursor-pointer px-1">✕</button>
            </div>
            <div className="p-3 space-y-2">
              <div className="rounded-xl bg-slate-800 border border-slate-700 p-3">
                <div className="font-black text-sm text-white">🏗️ 기본 지형 복구</div>
                <div className="text-[11px] text-slate-400 mt-1 leading-snug">
                  도로·가로등·나무·학교·편의점·당구장·광장·땅 중 부서진 칸을 모두 원래대로 되돌려요. 멤버 집 터 안은 건드리지 않아요.
                  <br />관리자가 부순 지형은 자동 복구되지 않으니 여기서 복구하세요.
                </div>
                <div className="text-[11px] mt-2 text-amber-300 font-bold">
                  {adminStat ? `지금 부서진 칸 ${adminStat.damaged}개 · 1시간 자동 복구 대기 ${adminStat.pending}개` : '확인 중…'}
                </div>
                <button type="button" disabled={adminBusy || !adminStat} onClick={restoreBase} className="mt-2 w-full rounded-lg bg-rose-600 py-2 text-sm font-black text-white cursor-pointer disabled:opacity-40">
                  {adminBusy ? '복구 중…' : '기본 지형 복구'}
                </button>
              </div>
            </div>
          </div>
        </div>
      )}
      {boardOpen && (
        <ChalkBoard
          member={member}
          cid={CID}
          ver={boardVer}
          say={say}
          onClose={() => setBoardOpen(false)}
          onSaved={() => { refreshBoard(); }}
        />
      )}
      {mapOpen && (
        <VillageMap
          onClose={() => setMapOpen(false)}
          me={() => posRef.current}
          others={() => othersRef.current}
          plots={plotsRef.current}
          landmarks={landmarksRef.current}
        />
      )}
      {locked && (
        <>
          <div className="absolute left-1/2 top-1/2 -translate-x-1/2 -translate-y-1/2 pointer-events-none">
            <div className="absolute left-1/2 top-1/2 w-5 h-[2px] -translate-x-1/2 -translate-y-1/2 bg-white/90 shadow" />
            <div className="absolute left-1/2 top-1/2 w-[2px] h-5 -translate-x-1/2 -translate-y-1/2 bg-white/90 shadow" />
          </div>
          <div className="absolute left-1/2 bottom-[5.5rem] -translate-x-1/2 rounded-lg bg-slate-950/70 px-2 py-0.5 text-[10px] text-slate-300 pointer-events-none">🖱️ 마우스 시점 · 좌클릭 놓기 · 우클릭 부수기 · Esc 마우스 풀기</div>
        </>
      )}
      {inWorld && matchMedia('(pointer: fine)').matches && !locked && !mapOpen && !goOpen && !chatOpen && (
        <div className="absolute left-1/2 top-[45%] -translate-x-1/2 rounded-lg bg-slate-950/60 px-3 py-1 text-[11px] font-bold text-slate-200 pointer-events-none">🖱️ 화면을 클릭하면 마우스로 시점을 돌려요</div>
      )}
      {goOpen && (
        <div className="absolute inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-3" onPointerDown={(e) => e.target === e.currentTarget && setGoOpen(false)}>
          <div className="w-full max-w-md max-h-[85%] flex flex-col rounded-2xl bg-slate-900 border-2 border-violet-400/60">
            <div className="flex items-center gap-2 px-4 py-3 border-b border-slate-700">
              <div className="font-black text-violet-300">🚀 빠른 이동</div>
              <button type="button" onClick={() => setGoOpen(false)} className="ml-auto text-slate-400 cursor-pointer px-1">✕</button>
            </div>
            <div className="overflow-y-auto p-3 space-y-3">
              <div>
                <div className="text-[11px] font-black text-slate-400 mb-1">🏠 멤버들의 집</div>
                <div className="grid grid-cols-3 gap-1.5">
                  {plotsRef.current.filter((p) => p.member && p.member !== '운영자').sort((a, b) => (a.no ?? a.n) - (b.no ?? b.n)).map((p) => (
                    <button key={p.n} type="button" onClick={() => teleport(p.spawn, `${p.member}의 집`)} className="rounded-lg bg-slate-800 hover:bg-slate-700 border-2 px-1.5 py-1.5 text-[11px] font-black cursor-pointer truncate" style={{ borderColor: memberColor(p.member!), color: memberColor(p.member!) }}>
                      #{p.no ?? p.n} {p.member}{p.member === member ? ' ⭐' : ''}
                    </button>
                  ))}
                </div>
              </div>
              <div>
                <div className="text-[11px] font-black text-slate-400 mb-1">🏙️ 마을 건물</div>
                <div className="grid grid-cols-3 gap-1.5">
                  {[
                    ...landmarksRef.current.map((l) => ({ k: l.key, label: `${l.icon} ${l.name}`, sp: l.spawn })),
                    { k: 'plaza', label: '🎄 광장', sp: { x: 64, z: 93, yaw: 180 } },
                    ...plotsRef.current.filter((p) => p.member === '운영자').map((p) => ({ k: 'admin', label: '🏛️ 마을 회관', sp: p.spawn })),
                  ].map((t) => (
                    <button key={t.k} type="button" onClick={() => teleport(t.sp, t.label.replace(/^\S+ /, ''))} className="rounded-lg bg-slate-800 hover:bg-slate-700 border-2 border-violet-500/60 px-1.5 py-1.5 text-[11px] font-black text-violet-100 cursor-pointer">
                      {t.label}
                    </button>
                  ))}
                </div>
              </div>
            </div>
          </div>
        </div>
      )}

      {toast && (
        <div key={toast.k} className="absolute inset-x-0 top-[38%] flex justify-center pointer-events-none px-4">
          <div className={`rounded-xl border-2 px-4 py-2 text-sm font-black shadow-lg ${toast.t.startsWith('✅') ? 'bg-emerald-950/90 border-emerald-400 text-emerald-100' : 'bg-rose-950/90 border-rose-400 text-rose-100'}`}>{toast.t}</div>
        </div>
      )}

      {pickOpen && (
        <div className="absolute inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-3" onPointerDown={(e) => e.target === e.currentTarget && setPickOpen(false)}>
          <div className="w-full max-w-md max-h-[85%] flex flex-col rounded-2xl bg-slate-900 border-2 border-sky-400/60">
            <div className="flex items-center gap-2 px-4 py-3 border-b border-slate-700">
              <div className="font-black text-sky-300">🧱 블록 선택</div>
              <div className="text-[10px] text-slate-400">고르면 아래 막대 맨 앞에 들어가요 (10칸)</div>
              <button type="button" onClick={() => setPickOpen(false)} className="ml-auto text-slate-400 cursor-pointer px-1">✕</button>
            </div>
            <div className="overflow-y-auto p-3 grid grid-cols-5 sm:grid-cols-6 gap-2">
              {BLOCKS.filter((b) => !b.premium || isAdmin || (inv[b.id] || 0) > 0).map((b) => (
                <button
                  key={b.id}
                  type="button"
                  onClick={() => {
                    setHotbar((h) => [b.id, ...h.filter((x) => x !== b.id)].slice(0, 10));
                    select(b.id);
                    setPickOpen(false);
                  }}
                  className={`flex flex-col items-center gap-0.5 rounded-lg p-1 border cursor-pointer ${sel === b.id ? 'border-amber-300 bg-slate-700' : 'border-slate-700 bg-slate-800 hover:bg-slate-700'}`}
                >
                  <div className="w-8 h-8 rounded-md border border-slate-500" style={{ background: b.color }} />
                  <div className="text-[9px] font-bold leading-tight text-center">{b.name}</div>
                  {b.premium && <div className="text-[9px] text-amber-300 font-black">{isAdmin ? '∞' : `${inv[b.id] || 0}개`}</div>}
                </button>
              ))}
            </div>
            {!isAdmin && <div className="px-4 pb-3 text-[10px] text-slate-500">특별 블록은 🛒 상점에서 사면 여기에 나와요.</div>}
          </div>
        </div>
      )}

      {shopOpen && (
        <div className="absolute inset-0 z-50 flex items-center justify-center bg-slate-950/70 p-3" onPointerDown={(e) => e.target === e.currentTarget && setShopOpen(false)}>
          <div className="w-full max-w-lg max-h-[85%] flex flex-col rounded-2xl bg-slate-900 border-2 border-amber-400/60">
            <div className="flex items-center gap-2 px-4 py-3 border-b border-slate-700">
              <div className="font-black text-amber-300">🛒 상점</div>
              <div className="text-[11px] text-slate-400">{shop.sol !== null ? `신청 가능 ${shop.sol} SOL` : member ? '…' : '멤버로 들어와야 살 수 있어요'}</div>
              <button type="button" onClick={() => setShopOpen(false)} className="ml-auto text-slate-400 cursor-pointer px-1">✕</button>
            </div>
            <div className="px-4 pt-2 text-[10px] text-slate-500">🏠 집은 사서 '짓기'를 누르면 내 집 터 가운데에 한 번에 지어져요(집 자리는 비어 있어야 해요). 화면을 멀리 축소한 뒤 집을 꾹/우클릭하면 통째로 회수돼 다시 지을 수 있어요. 특별 블록은 64개 묶음 · 놓을 때 보관함에서 1개씩 · 내가 놓은 걸 내가 부수면 1개 돌려받아요. 이번 시즌 신청 가능 SOL 에서 빠져요.</div>
            <div className="overflow-y-auto p-3 grid grid-cols-2 sm:grid-cols-3 gap-2">
              {shop.items.map((it) => {
                const b = it.block ? BLOCKS.find((x) => x.id === it.block) : null;
                return (
                  <div key={it.item} className="rounded-xl bg-slate-800 border border-slate-600 p-2 flex flex-col gap-1">
                    <div className="flex items-center gap-2">
                      <div className="w-7 h-7 rounded-md border border-slate-500 shrink-0 flex items-center justify-center text-sm" style={{ background: it.house ? '#1e293b' : b?.color || '#5fa83a' }}>{it.house ? '🏠' : b ? '' : '➕'}</div>
                      <div className="min-w-0">
                        <div className="text-[12px] font-black truncate">{it.name}</div>
                        <div className="text-[10px] text-slate-400">{it.item === 'extra' ? `추가 ${extra}개 보유` : it.house ? `보유 ${inv[it.item] || 0}채` : `보관함 ${inv[it.block!] || 0}개`}</div>
                      </div>
                    </div>
                    {it.desc && <div className="text-[9px] text-slate-500 leading-tight">{it.desc}</div>}
                    {it.house ? (
                      <div className="flex gap-1 mt-auto">
                        <button type="button" disabled={!!buying} onClick={() => buy(it, 1)} className="flex-1 rounded-lg bg-amber-500 hover:bg-amber-400 text-slate-950 text-[10px] font-black py-1 cursor-pointer disabled:opacity-50">1채 · {it.sol} SOL</button>
                        <button type="button" disabled={!!buying || !(inv[it.item] > 0)} onClick={() => build(it)} className="rounded-lg bg-emerald-600 hover:bg-emerald-500 text-white text-[10px] font-black px-1.5 cursor-pointer disabled:opacity-40">🔨 짓기</button>
                      </div>
                    ) : (
                    <div className="flex gap-1 mt-auto">
                      <button type="button" disabled={!!buying} onClick={() => buy(it, 1)} className="flex-1 rounded-lg bg-amber-500 hover:bg-amber-400 text-slate-950 text-[10px] font-black py-1 cursor-pointer disabled:opacity-50">
                        {it.qty}개 · {it.sol} SOL
                      </button>
                      <button type="button" disabled={!!buying} onClick={() => buy(it, 5)} className="rounded-lg bg-slate-700 hover:bg-slate-600 text-amber-200 text-[10px] font-black px-1.5 cursor-pointer disabled:opacity-50">×5</button>
                    </div>
                    )}
                  </div>
                );
              })}
            </div>
          </div>
        </div>
      )}

      {/* 멤버 선택 */}
      {picking && (
        <div className="absolute inset-0 flex items-center justify-center bg-slate-950/85 p-4">
          <div className="w-full max-w-md rounded-2xl bg-slate-900 border border-emerald-500/40 p-5 text-center">
            <div className="text-2xl font-black text-emerald-300">🧱 AIAL 블록 마을</div>
            <div className="text-xs text-slate-400 mt-1">12명이 함께 짓는 마을 · 내 집 터는 나만, 공용 땅은 모두가 (부순 기록은 남아요)</div>
            <div className="grid grid-cols-3 gap-2 mt-4">
              {MEMBERS.map((m) => (
                <button
                  key={m}
                  type="button"
                  onClick={() => start(m)}
                  className={`rounded-xl border-2 px-2 py-2 text-sm font-black cursor-pointer ${member === m ? 'bg-slate-700' : 'bg-slate-800'} hover:bg-slate-700`}
                  style={{ borderColor: memberColor(m), color: memberColor(m) }}
                >
                  {m}
                </button>
              ))}
            </div>
            <div className="flex justify-center gap-2 mt-3">
              <button type="button" onClick={() => start('')} className="rounded-lg bg-slate-800 border border-slate-600 px-3 py-1.5 text-xs font-bold text-slate-300 cursor-pointer">👀 구경만 하기</button>
              {!isAdmin && <button type="button" onClick={adminLogin} className="rounded-lg bg-slate-800 border border-slate-700 px-2 py-1.5 text-[10px] text-slate-500 cursor-pointer">관리자</button>}
            </div>
            {loadPct < 100 && <div className="mt-3 text-[11px] text-slate-500">마을 엔진 받는 중… {loadPct}%</div>}
            {err && <div className="mt-3 text-xs font-bold text-rose-300">{err}</div>}
          </div>
        </div>
      )}
      {!picking && !inWorld && (
        <div className="absolute inset-0 flex items-center justify-center text-sm font-bold text-slate-800">
          {err || `마을로 가는 중… ${loadPct < 100 ? `${loadPct}%` : ''}`}
        </div>
      )}
    </div>
  );
}
