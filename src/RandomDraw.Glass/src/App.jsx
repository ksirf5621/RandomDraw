import React, { useEffect, useRef, useState } from 'react';
import { Backdrop, GlassButton, GlassSurface } from './glass.jsx';
import { sendAction, subscribeState } from './bridge.js';
import { HistoryIcon, SettingsIcon } from './Icons.jsx';
import Rail from './Rail.jsx';
import StageContent from './Stage.jsx';
import { HistoryDialog, ResetDialog, SettingsDialog } from './Dialogs.jsx';

function BrandSeal({ large = false }) {
  return (
    <span className={`brand-seal${large ? ' is-large' : ''}`} aria-hidden="true">
      <span>7</span>
    </span>
  );
}

function BootScreen() {
  return (
    <div className="app is-booting">
      <Backdrop />
      <div className="boot-panel">
        <BrandSeal large />
        <p className="boot-title">RandomDraw</p>
        <p className="boot-note">正在点亮光路…</p>
      </div>
    </div>
  );
}

export default function App() {
  const [state, setState] = useState(null);
  const [modal, setModal] = useState(null);
  const previousModal = useRef(null);

  useEffect(() => {
    const unsubscribe = subscribeState(setState);
    sendAction('hello');
    return unsubscribe;
  }, []);

  // Restore focus to the primary action when a modal closes. This replaces the
  // repeated post-close focus workaround that v1.0 needed with ContentDialog.
  useEffect(() => {
    const previous = previousModal.current;
    previousModal.current = modal;
    if (!previous || modal) return undefined;
    const frame = window.requestAnimationFrame(() => {
      const fallbackId = previous === 'reset' ? 'secondary-action' : 'primary-draw';
      const fallback = document.getElementById(fallbackId);
      const primary = document.getElementById('primary-draw');
      if (previous === 'reset' && fallback && !fallback.disabled) {
        fallback.focus({ preventScroll: true });
      } else if (primary && !primary.disabled) {
        primary.focus({ preventScroll: true });
      } else {
        document.getElementById('settings-button')?.focus({ preventScroll: true });
      }
    });
    return () => window.cancelAnimationFrame(frame);
  }, [modal]);

  useEffect(() => {
    const onKeyDown = (event) => {
      const modifier = event.ctrlKey || event.metaKey;
      if (event.key === 'Escape') {
        if (modal) {
          event.preventDefault();
          event.stopPropagation();
          setModal(null);
        } else if (state && (state.phase === 'rolling' || state.phase === 'paused')) {
          event.preventDefault();
          sendAction('skip');
        }
        return;
      }
      if (!state || modal) return;
      if (modifier && event.key === 'Enter') {
        if (state.primaryEnabled && state.phase !== 'rolling') {
          event.preventDefault();
          sendAction('primary');
        }
      } else if (modifier && (event.key === 'h' || event.key === 'H')) {
        if (state.headerActionsEnabled) {
          event.preventDefault();
          setModal('history');
        }
      } else if (modifier && (event.key === ',' || event.code === 'Comma')) {
        if (state.headerActionsEnabled) {
          event.preventDefault();
          setModal('settings');
        }
      }
    };
    window.addEventListener('keydown', onKeyDown, true);
    return () => window.removeEventListener('keydown', onKeyDown, true);
  }, [state, modal]);

  if (!state) return <BootScreen />;

  const tier = state.effectiveTier ?? 1;
  const calm = !!state.reduceMotion;
  const modalOpen = modal !== null;

  const openHistory = () => {
    if (state.headerActionsEnabled) setModal('history');
  };
  const openSettings = () => {
    if (state.headerActionsEnabled) setModal('settings');
  };
  const closeModal = () => setModal(null);
  const handleSecondary = () => {
    if (state.phase === 'revealed' && !state.allowDuplicates && (state.roundDrawCount ?? 0) > 0) {
      setModal('reset');
    } else {
      sendAction('secondary');
    }
  };
  const applySettings = (preference, reduceMotion) => {
    sendAction('applySettings', { preference, reduceMotion });
    setModal(null);
  };
  const confirmReset = () => {
    sendAction('resetRound');
    setModal(null);
  };

  return (
    <div className={`app phase-${state.phase} tier-${tier}${calm ? ' is-calm' : ''}`}>
      <Backdrop />

      <div className="app-shell" inert={modalOpen ? true : undefined} aria-hidden={modalOpen || undefined}>
        <header className="topbar">
          <div className="brand">
            <BrandSeal />
            <div className="brand-copy">
              <span className="brand-overline">RANDOMDRAW</span>
              <h1 className="brand-title">随机抽取</h1>
            </div>
            <span className="brand-tag">Liquid Glass Edition</span>
          </div>
          <nav className="top-actions" aria-label="应用导航">
            <GlassButton
              variant="top"
              tier={tier}
              calm={calm}
              id="history-button"
              ariaLabel="历史记录"
              ariaHaspopup="dialog"
              ariaExpanded={modal === 'history'}
              disabled={!state.headerActionsEnabled}
              title="抽取记录 (Ctrl+H)"
              onClick={openHistory}
            >
              <HistoryIcon />
              <span>记录</span>
            </GlassButton>
            <GlassButton
              variant="top"
              tier={tier}
              calm={calm}
              id="settings-button"
              ariaLabel="设置"
              ariaHaspopup="dialog"
              ariaExpanded={modal === 'settings'}
              disabled={!state.headerActionsEnabled}
              title="画质与动效 (Ctrl+,)"
              onClick={openSettings}
            >
              <SettingsIcon />
              <span>设置</span>
            </GlassButton>
          </nav>
        </header>

        <main className="workspace">
          <GlassSurface slotClass="stage-slot" material="stage" tier={tier} calm={calm}>
            <StageContent state={state} />
          </GlassSurface>
          <GlassSurface slotClass="rail-slot" material="rail" tier={tier} calm={calm}>
            <Rail state={state} onSecondary={handleSecondary} />
          </GlassSurface>
        </main>

        <footer className="app-foot">
          <span>先定结果，再演光路。</span>
          <span className="app-foot-right">Windows 宿主 · WebView2 · liquid-glass-react</span>
        </footer>
      </div>

      {modal === 'settings' ? (
        <SettingsDialog state={state} onClose={closeModal} onApply={applySettings} />
      ) : null}
      {modal === 'history' ? (
        <HistoryDialog state={state} onClose={closeModal} />
      ) : null}
      {modal === 'reset' ? (
        <ResetDialog state={state} onClose={closeModal} onConfirm={confirmReset} />
      ) : null}
    </div>
  );
}
