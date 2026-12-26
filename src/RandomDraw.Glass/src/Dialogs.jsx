import React, { useEffect, useRef, useState } from 'react';
import { sendAction } from './bridge.js';
import { GlassButton, GlassSurface } from './glass.jsx';

const TIER_NAMES = ['轻量', '均衡', '高画质', '极致'];

const QUALITY_OPTIONS = [
  { value: 0, label: '自动', tag: 'Auto', desc: '根据本机图形能力与内存自动选择；推荐档会随硬件探测给出。' },
  { value: 4, label: '极致', tag: 'Ultra', desc: '最完整的折射、色散与边缘光，适合性能余量充足的设备。' },
  { value: 3, label: '高画质', tag: 'High', desc: '保留实时折射与色散，在精致度和流畅度之间取较高标准。' },
  { value: 2, label: '均衡', tag: 'Balanced', desc: '中等折射与较柔和的玻璃层次，适合日常使用与主流设备。' },
  { value: 1, label: '轻量', tag: 'Lite', desc: '降低光学效果成本，优先保证响应流畅和低负载。' },
];

function ModalLayer({ children, initialFocusId, onClose, slotClass = '' }) {
  const layerRef = useRef(null);

  useEffect(() => {
    let alive = true;
    const focusTarget = (onlyIfOutside) => {
      if (!alive || !layerRef.current) return;
      const root = layerRef.current;
      if (onlyIfOutside && root.contains(document.activeElement)) return;
      const target = (initialFocusId && root.querySelector(`#${initialFocusId}`))
        || root.querySelector('.dialog-content button:not([disabled])');
      target?.focus({ preventScroll: true });
    };
    const first = window.setTimeout(() => focusTarget(false), 90);
    const second = window.setTimeout(() => focusTarget(true), 380);
    return () => {
      alive = false;
      window.clearTimeout(first);
      window.clearTimeout(second);
    };
  }, [initialFocusId]);

  const trapTab = (event) => {
    if (event.key !== 'Tab' || !layerRef.current) return;
    const root = layerRef.current;
    const focusable = Array.from(
      root.querySelectorAll('button:not([disabled]), input:not([disabled]), [tabindex]:not([tabindex="-1"])'),
    ).filter((element) => element.getClientRects().length > 0);
    if (!focusable.length) {
      event.preventDefault();
      return;
    }
    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault();
      first.focus();
    }
  };

  return (
    <div
      className="modal-layer"
      ref={layerRef}
      onKeyDown={trapTab}
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onClose();
      }}
    >
      <GlassSurface slotClass={`dialog-slot ${slotClass}`} material="thick" tier={3}>
        {children}
      </GlassSurface>
    </div>
  );
}

export function SettingsDialog({ state, onClose, onApply }) {
  const [preference, setPreference] = useState(state.qualityPreference ?? 0);
  const [reduceMotion, setReduceMotion] = useState(!!state.userReduceMotion);
  const tier = state.effectiveTier ?? 1;
  const calm = !!state.reduceMotion;

  return (
    <ModalLayer initialFocusId="settings-apply" onClose={onClose} slotClass="dialog-settings">
      <div className="dialog-content" role="dialog" aria-modal="true" aria-labelledby="settings-title">
        <header className="dialog-head">
          <div>
            <p className="eyebrow">MATERIAL &amp; MOTION</p>
            <h2 id="settings-title">画质与动效</h2>
          </div>
          <span className="dialog-index">01</span>
        </header>

        <div className="dialog-scroll">
          <div className="settings-profile">
            <span className="profile-label">当前有效画质</span>
            <strong>{TIER_NAMES[tier]}</strong>
            <span className="profile-english">{['Lite', 'Balanced', 'High', 'Ultra'][tier]}</span>
          </div>

          <fieldset className="quality-set">
            <legend className="section-label">画质</legend>
            <div className="quality-options">
              {QUALITY_OPTIONS.map((option) => (
                <label
                  className={`quality-option${preference === option.value ? ' is-selected' : ''}`}
                  key={option.value}
                >
                  <input
                    type="radio"
                    name="qualityPreference"
                    value={option.value}
                    checked={preference === option.value}
                    onChange={() => setPreference(option.value)}
                  />
                  <span className="option-mark" aria-hidden="true"><i /></span>
                  <span className="option-copy">
                    <span className="option-title">
                      {option.label}
                      <em>{option.tag}</em>
                    </span>
                    <span className="option-desc">{option.desc}</span>
                  </span>
                </label>
              ))}
            </div>
          </fieldset>

          <label className="motion-toggle">
            <span className="motion-copy">
              <span className="motion-title">减少动效</span>
              <span className="motion-desc">跳过扫描与翻转，立即显示已经锁定的结果。</span>
            </span>
            <input
              type="checkbox"
              checked={reduceMotion}
              onChange={(event) => setReduceMotion(event.target.checked)}
            />
            <span className={`motion-track${reduceMotion ? ' is-on' : ''}`} aria-hidden="true">
              <span className="motion-thumb" />
            </span>
          </label>

          <div className="meter-card">
            <div className="meter-row">
              <span className="section-label">本机</span>
              <span className="meter-note">自动画质只读取硬件能力，不改随机逻辑。</span>
            </div>
            <p className="meter-line">{state.hardwareSummary || '正在读取硬件信息…'}</p>
            <p className="meter-line is-accent">{state.settingsAutoLine || ''}</p>
            <p className="meter-line is-muted">{state.lastCadenceText || '尚无动画帧节拍样本。'}</p>
            <p className="meter-disclaimer">帧节拍为 UI 线程采样，不是 GPU 时间戳。</p>
          </div>
        </div>

        <footer className="dialog-foot">
          <GlassButton variant="dialog-ghost" tier={tier} calm={calm} id="settings-cancel" onClick={onClose}>
            取消
          </GlassButton>
          <GlassButton
            variant="dialog-primary"
            tier={tier}
            calm={calm}
            id="settings-apply"
            onClick={() => onApply(preference, reduceMotion)}
          >
            完成
          </GlassButton>
        </footer>
      </div>
    </ModalLayer>
  );
}

export function HistoryDialog({ state, onClose }) {
  const [confirming, setConfirming] = useState(false);
  const history = state.history ?? [];
  const tier = state.effectiveTier ?? 1;
  const calm = !!state.reduceMotion;

  return (
    <ModalLayer initialFocusId="history-close" onClose={onClose} slotClass="dialog-history">
      <div className="dialog-content" role="dialog" aria-modal="true" aria-labelledby="history-title">
        <header className="dialog-head">
          <div>
            <p className="eyebrow">DRAW ARCHIVE</p>
            <h2 id="history-title">抽取记录</h2>
            <p className="dialog-sub">{history.length ? `${history.length} 条记录 · 最新在前 · 仅保存在此设备` : '暂无记录'}</p>
          </div>
          <span className="dialog-index">02</span>
        </header>

        <div className="dialog-scroll history-body">
          {history.length === 0 ? (
            <div className="history-empty">
              <span className="placeholder-orbit" aria-hidden="true"><i /></span>
              <strong>还没有记录</strong>
              <p>每一次揭晓的结果都会保存在这里。</p>
            </div>
          ) : (
            <ol className="history-list">
              {history.map((entry, index) => (
                <li className="history-row" key={`${entry.timestamp ?? entry.timeLabel ?? ''}-${index}`}>
                  <div className="history-row-head">
                    <span className="history-time">{entry.timeLabel}</span>
                    <span className="history-request">{entry.requestLine}</span>
                  </div>
                  <div className="history-values">{entry.previewLine}</div>
                </li>
              ))}
            </ol>
          )}
        </div>

        <footer className="dialog-foot history-foot">
          {confirming ? (
            <div className="clear-confirm">
              <span>确认清空全部记录？</span>
              <GlassButton
                variant="dialog-ghost"
                tier={tier}
                calm={calm}
                id="clear-cancel"
                onClick={() => setConfirming(false)}
              >
                取消
              </GlassButton>
              <GlassButton
                variant="dialog-danger"
                tier={tier}
                calm={calm}
                id="clear-confirm"
                onClick={() => {
                  sendAction('clearHistory');
                  setConfirming(false);
                }}
              >
                清空
              </GlassButton>
            </div>
          ) : (
            <GlassButton
              variant="dialog-ghost"
              tier={tier}
              calm={calm}
              id="history-clear"
              disabled={history.length === 0}
              onClick={() => setConfirming(true)}
            >
              清空记录
            </GlassButton>
          )}
          <GlassButton
            variant="dialog-primary"
            tier={tier}
            calm={calm}
            id="history-close"
            onClick={onClose}
          >
            完成
          </GlassButton>
        </footer>
      </div>
    </ModalLayer>
  );
}

export function ResetDialog({ state, onClose, onConfirm }) {
  const tier = state.effectiveTier ?? 1;
  const calm = !!state.reduceMotion;
  return (
    <ModalLayer initialFocusId="reset-cancel" onClose={onClose} slotClass="dialog-reset">
      <div className="dialog-content" role="dialog" aria-modal="true" aria-labelledby="reset-title">
        <header className="dialog-head">
          <div>
            <p className="eyebrow">NEW ROUND</p>
            <h2 id="reset-title">重置本轮？</h2>
          </div>
          <span className="dialog-index">03</span>
        </header>
        <div className="dialog-scroll reset-copy">
          <p>将清空本轮已抽取的进度与当前结果，下一轮从完整范围重新开始。</p>
          <p className="reset-note">历史记录会保留。</p>
        </div>
        <footer className="dialog-foot">
          <GlassButton variant="dialog-ghost" tier={tier} calm={calm} id="reset-cancel" onClick={onClose}>
            取消
          </GlassButton>
          <GlassButton variant="dialog-primary" tier={tier} calm={calm} id="reset-confirm" onClick={onConfirm}>
            重置本轮
          </GlassButton>
        </footer>
      </div>
    </ModalLayer>
  );
}
