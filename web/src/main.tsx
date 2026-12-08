import { createRoot } from 'react-dom/client';
import './index.css';
import App from './App';

createRoot(document.getElementById('root')!).render(<App />);

// 🔒 개발자 도구 단축키·우클릭 막기 (F12, Ctrl+Shift+I/J/C/K, Ctrl+U, Mac Cmd+Opt+I/J/C)
if (typeof window !== 'undefined') {
  window.addEventListener('keydown', (e) => {
    const k = e.code.startsWith('Key') ? e.code.slice(3) : e.key.toUpperCase(); // Mac Opt 조합은 key 가 특수문자라 code 로
    const ctrl = e.ctrlKey || e.metaKey;
    if (e.key === 'F12' || (ctrl && (e.shiftKey || e.altKey) && ['I', 'J', 'C', 'K'].includes(k)) || (ctrl && k === 'U') || (ctrl && k === 'S')) {
      e.preventDefault();
      e.stopPropagation();
    }
  }, true);
  window.addEventListener('contextmenu', (e) => e.preventDefault(), true);
}
