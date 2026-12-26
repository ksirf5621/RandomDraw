import React, { useEffect, useRef, useState } from 'react';
import { sendAction } from './bridge.js';
import { GlassButton } from './glass.jsx';
import { ArrowIcon, CopyIcon, LockIcon } from './Icons.jsx';

const numberFormatter = new Intl.NumberFormat('en-US');

function formatValue(value) {
  return numberFormatter.format(value);
}

function cleanDigits(text) {
  return String(text ?? '').replace(/[^\d]/g, '').slice(0, 7);
}

function NumberInput({ id, label, value, disabled, invalid, onChange }) {
  return (
    <label className="number-field" htmlFor={id}>
      <span className="field-label">{label}</span>
      <input
        id={id}
        className="number-input"
        type="text"
        inputMode="numeric"
        pattern="[0-9]*"
        autoComplete="off"
        spellCheck={false}
        value={value ?? ''}
        disabled={disabled}
        aria-invalid={invalid || undefined}
        aria-describedby={invalid ? 'validation-text' : undefined}
        onChange={(event) => onChange(cleanDigits(event.target.value))}
        onFocus={(event) => event.currentTarget.select()}
      />
    </label>
  );
}

function ResultWell({ state }) {
  const { phase, currentResult: result } = state;
  const busy = phase === 'rolling' || phase === 'paused';
  const revealed = phase === 'revealed' && !!result;
  const [copied, setCopied] = useState(false);
  const timer = useRef(null);

  useEffect(
    () => () => {
      if (timer.current) window.clearTimeout(timer.current);
    },
    [],
  );

  useEffect(() => {
    setCopied(false);
  }, [result?.timestamp]);

  const onCopy = () => {
    sendAction('copy');
    setCopied(true);
    if (timer.current) window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => setCopied(false), 1600);
  };

  const values = result?.values ?? [];
  const count = result?.count ?? values.length;
  const shown = values.slice(0, 60);
  const hiddenCount = Math.max(0, count - shown.length);
  const firstRaw = values.length ? String(values[0]) : '';
  const heroClass = `len-${Math.min(7, Math.max(1, firstRaw.length))}`;
  const announcement = revealed
    ? `结果：${formatValue(values[0])}${count > 1 ? ` 等 ${count} 个数字` : ''}`
    : '';

  let placeholder = null;
  if (busy && !result) {
    placeholder = (
      <div className="result-placeholder">
        <span className="placeholder-orbit is-warm" aria-hidden="true"><i /></span>
        <strong>{phase === 'paused' ? '已暂停' : '正在揭晓…'}</strong>
        <p>{phase === 'paused' ? '可以继续，或直接揭晓已锁定的结果。' : '光路已锁定，结果正在显现。'}</p>
      </div>
    );
  } else if (!result || phase === 'idle') {
    placeholder = (
      <div className="result-placeholder">
        <span className="placeholder-orbit" aria-hidden="true"><i /></span>
        <strong>等待揭晓</strong>
        <p>结果会在这里安静地出现。</p>
      </div>
    );
  }

  return (
    <section
      className={`result-well${revealed ? ' is-revealed' : ''}${busy && result ? ' is-dimmed' : ''}`}
      aria-label="抽取结果"
    >
      <div className="result-head">
        <span className="result-label">{busy && result ? '上一轮结果' : '本次结果'}</span>
        <span className="result-meta">{revealed ? result.requestLine : busy ? '光路进行中' : ''}</span>
        {revealed ? (
          <button
            type="button"
            className={`copy-button${copied ? ' is-copied' : ''}`}
            aria-label="复制本次结果"
            onClick={onCopy}
          >
            <CopyIcon />
            <span>{copied ? '已复制' : '复制'}</span>
          </button>
        ) : null}
      </div>

      <div className="result-stage">
        {placeholder}
        {result && phase !== 'idle' && count === 1 ? (
          <div className={`result-single${busy ? ' is-pending' : ''}`} aria-hidden={busy || undefined}>
            <span className={`result-hero ${heroClass}`}>{formatValue(values[0])}</span>
            <span className="result-rule" aria-hidden="true" />
          </div>
        ) : null}
        {result && phase !== 'idle' && count > 1 ? (
          <div className={`result-multi-wrap${busy ? ' is-pending' : ''}`} aria-hidden={busy || undefined}>
            <div className="result-grid">
              {shown.map((value, index) => (
                <span className="result-cell" key={index}>{formatValue(value)}</span>
              ))}
            </div>
            {hiddenCount > 0 ? (
              <p className="result-note">另有 {formatValue(hiddenCount)} 个结果，复制可取全部。</p>
            ) : null}
          </div>
        ) : null}
      </div>
      <span className="sr-only" role="status" aria-live="polite" aria-atomic="true">{announcement}</span>
    </section>
  );
}

export default function Rail({ state, onSecondary }) {
  const disabled = !state.inputsEnabled;
  const invalid = !!state.validationMessage;
  const tier = state.effectiveTier ?? 1;
  const calm = !!state.reduceMotion;

  return (
    <div className="rail-content">
      <header className="rail-head">
        <h2 className="rail-title">抽取设置</h2>
        <span className="rail-seal">安全随机</span>
      </header>

      <div className="range-row">
        <NumberInput
          id="min-input"
          label="最小值"
          value={state.minText}
          disabled={disabled}
          invalid={invalid}
          onChange={(value) => sendAction('setMin', { value })}
        />
        <span className="range-divider" aria-hidden="true" />
        <NumberInput
          id="max-input"
          label="最大值"
          value={state.maxText}
          disabled={disabled}
          invalid={invalid}
          onChange={(value) => sendAction('setMax', { value })}
        />
      </div>

      <div className="count-row">
        <div className="count-copy">
          <span className="field-label">抽取数量</span>
          <span className="field-hint">1 – 10,000 个</span>
        </div>
        <div className="stepper">
          <GlassButton
            variant="stepper"
            tier={tier}
            calm={calm}
            ariaLabel="减少抽取数量"
            disabled={disabled || !state.canDecreaseCount}
            onClick={() => sendAction('stepCount', { delta: -1 })}
          >
            <span aria-hidden="true">−</span>
          </GlassButton>
          <input
            id="count-input"
            className="number-input count-input"
            type="text"
            inputMode="numeric"
            pattern="[0-9]*"
            autoComplete="off"
            spellCheck={false}
            aria-label="抽取数量"
            aria-invalid={invalid || undefined}
            aria-describedby={invalid ? 'validation-text' : undefined}
            value={state.countText ?? ''}
            disabled={disabled}
            onChange={(event) => sendAction('setCount', { value: cleanDigits(event.target.value) })}
            onFocus={(event) => event.currentTarget.select()}
          />
          <GlassButton
            variant="stepper"
            tier={tier}
            calm={calm}
            ariaLabel="增加抽取数量"
            disabled={disabled || !state.canIncreaseCount}
            onClick={() => sendAction('stepCount', { delta: 1 })}
          >
            <span aria-hidden="true">+</span>
          </GlassButton>
        </div>
      </div>

      <div
        id="validation-text"
        className={`validation${invalid ? ' is-error' : ''}`}
        role="status"
        aria-live="polite"
      >
        {state.validationMessage || '\u00A0'}
      </div>

      <GlassButton
        variant="switch"
        tier={tier}
        calm={calm}
        role="switch"
        ariaChecked={!state.allowDuplicates}
        ariaLabel="不重复抽取"
        disabled={disabled}
        onClick={() => sendAction('toggleUnique')}
      >
        <span className="switch-copy">
          <span className="switch-title">不重复抽取</span>
          <span className="switch-caption">
            {state.modeCaption
              || (state.allowDuplicates ? '每次独立抽取，结果可以重复。' : '已抽出的数字，本轮不会再次出现。')}
          </span>
        </span>
        <span className={`switch-track${state.allowDuplicates ? '' : ' is-on'}`} aria-hidden="true">
          <span className="switch-thumb" />
        </span>
      </GlassButton>

      <div className="rail-actions">
        <GlassButton
          variant="primary"
          tier={tier}
          calm={calm}
          id="primary-draw"
          disabled={!state.primaryEnabled}
          onClick={() => sendAction('primary')}
        >
          <span>{state.primaryLabel}</span>
          <ArrowIcon />
        </GlassButton>
        {state.secondaryVisible ? (
          <GlassButton
            variant="secondary"
            tier={tier}
            calm={calm}
            id="secondary-action"
            onClick={onSecondary}
          >
            <span>{state.secondaryLabel}</span>
          </GlassButton>
        ) : (
          <div className="trust-line">
            <LockIcon />
            <span>本地安全随机 · 不联网</span>
          </div>
        )}
      </div>

      <ResultWell state={state} />
      <p className="shortcuts">Ctrl ↵ 抽取 / 继续　·　Esc 直接揭晓　·　Ctrl H 记录</p>
    </div>
  );
}
