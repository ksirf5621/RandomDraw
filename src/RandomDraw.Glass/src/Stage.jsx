import React, { useEffect, useState } from 'react';
import { subscribeFrames } from './bridge.js';

const PALETTE = [
  { top: '#3B434B', bottom: '#242B31', ink: '#ECEEF0', edge: '#0D1216' },
  { top: '#F5F2EB', bottom: '#DBD7CE', ink: '#17191B', edge: '#8C8579' },
  { top: '#98958C', bottom: '#76736A', ink: '#282825', edge: '#383632' },
];

function hexToRgb(hex) {
  const v = parseInt(hex.slice(1), 16);
  return [(v >> 16) & 255, (v >> 8) & 255, v & 255];
}

function mixHex(a, b, t) {
  const A = hexToRgb(a);
  const B = hexToRgb(b);
  const c = A.map((value, i) => Math.round(value + (B[i] - value) * t));
  return `#${c.map((value) => value.toString(16).padStart(2, '0')).join('')}`;
}

function normalizedTiles(state, frame) {
  const animating = state.phase === 'rolling' || state.phase === 'paused';
  if (animating && frame) {
    return frame.tiles.map((tile) => ({
      value: tile.v,
      from: tile.from,
      to: tile.to,
      blend: tile.blend,
      flip: tile.flip,
      lift: tile.lift,
      tick: tile.tick,
      live: true,
    }));
  }
  return state.staticTiles.map((tile) => ({
    value: tile.v,
    from: tile.s,
    to: tile.s,
    blend: 1,
    flip: 1,
    lift: tile.s === 1 ? 1 : 0,
    tick: tile.s === 1 ? 1 : 0,
    live: false,
  }));
}

function TileImpl({ tile, pad }) {
  const styleIndex = tile.blend >= 0.5 ? tile.to : tile.from;
  const styleFrom = PALETTE[tile.from] ?? PALETTE[0];
  const styleTo = PALETTE[tile.to] ?? PALETTE[0];
  const style = PALETTE[styleIndex] ?? PALETTE[0];
  const top = mixHex(styleFrom.top, styleTo.top, tile.blend);
  const bottom = mixHex(styleFrom.bottom, styleTo.bottom, tile.blend);
  const ink = mixHex(styleFrom.ink, styleTo.ink, tile.blend);
  const lift = Math.max(0, Math.min(1.06, tile.lift ?? 0));
  const flip = Math.max(0.015, Math.min(1, tile.flip ?? 1));
  const liftPx = lift * 9;
  const showText = flip > 0.56;
  const tick = Math.max(0, Math.min(1, tile.tick ?? 0));
  const band = styleIndex === 0 ? 0.26 : 0.5;
  let textClass = '';
  let textLabel = '';
  if (tile.value !== null && tile.value !== undefined) {
    textLabel = String(tile.value).padStart(pad, '0');
    if (textLabel.length === 3) textClass = ' len-3';
    else if (textLabel.length === 4) textClass = ' len-4';
    else if (textLabel.length > 4) textClass = ' len-long';
  }
  return (
    <div className="tile-bay">
      {tile.value !== null && tile.value !== undefined ? (
        <div
          className={`tile-move${styleIndex === 1 ? ' is-porcelain' : ''}${styleIndex === 2 ? ' is-ash' : ''}`}
          style={{
            transform: `translate3d(0, ${-liftPx}px, 0) scaleY(${flip})`,
            transition: tile.live ? 'none' : 'transform 220ms cubic-bezier(.2,.8,.2,1)',
            '--edge': style.edge,
          }}
        >
          <div
            className="tile-face"
            style={{
              backgroundImage: `linear-gradient(155deg, ${top} 0%, ${bottom} 100%)`,
              color: ink,
              boxShadow: `inset 0 1px 0 rgba(255,255,255,${band}), inset 0 -1px 0 rgba(0,0,0,.38), 0 ${2 + lift * 2}px 0 ${style.edge}, 0 ${4 + lift * 8}px ${8 + lift * 11}px rgba(0,0,0,${0.3 + lift * 0.2})`,
            }}
          >
            <span className={`tile-num${textClass}`} style={{ opacity: showText ? 1 : 0 }}>
              {textLabel}
            </span>
          </div>
        </div>
      ) : null}
      <span className="tile-tick" style={{ opacity: tick }} />
    </div>
  );
}

const Tile = React.memo(
  TileImpl,
  (prev, next) =>
    prev.pad === next.pad &&
    prev.tile.value === next.tile.value &&
    prev.tile.from === next.tile.from &&
    prev.tile.to === next.tile.to &&
    prev.tile.blend === next.tile.blend &&
    prev.tile.flip === next.tile.flip &&
    prev.tile.lift === next.tile.lift &&
    prev.tile.tick === next.tile.tick &&
    prev.tile.live === next.tile.live,
);

export default function StageContent({ state }) {
  const [frame, setFrame] = useState(null);

  useEffect(() => subscribeFrames(setFrame), []);

  const animating = state.phase === 'rolling' || state.phase === 'paused';
  const activeFrame = animating ? frame : null;
  const actualTiles = normalizedTiles(state, frame);
  const bays = Math.min(44, Math.max(11, Math.ceil(actualTiles.length / 11) * 11));
  const tiles = actualTiles.concat(
    Array.from({ length: Math.max(0, bays - actualTiles.length) }, () => ({
      value: null,
      from: 0,
      to: 0,
      blend: 1,
      flip: 1,
      lift: 0,
      tick: 0,
      live: false,
    })),
  );
  const pad = state.appliedMax <= 99 ? 2 : 0;
  const live = animating && activeFrame;

  return (
    <div className={`stage-content${live ? ' is-live' : ''}${state.reduceMotion ? ' is-calm' : ''}`}>
      <header className="stage-head">
        <div>
          <h2 className="stage-title">数字盘</h2>
          <p className="stage-sub">{state.stageMeta}</p>
        </div>
        <div className={`stage-status status-${state.phase}`}>
          <span className="status-dot" />
          <span>{state.stageStatus}</span>
        </div>
      </header>

      <div className="plate-wrap">
        <div className="tray">
          <div className="tile-field" aria-hidden="true">
            <div className="tile-grid">
              {tiles.map((tile, index) => (
                <Tile key={index} tile={tile} pad={pad} />
              ))}
            </div>
            {live && activeFrame?.ruleVisible ? (
              <span
                className="scan-line"
                style={{
                  left: `${Math.max(0, Math.min(1, activeFrame.ruleX || 0)) * 100}%`,
                  opacity: Math.max(0, Math.min(1, activeFrame.ruleOpacity || 0)),
                }}
              />
            ) : null}
          </div>
        </div>
      </div>

      <footer className="stage-foot">
        <div className="legend">
          <span><i className="legend-dot dot-porcelain" />本次选中</span>
          <span><i className="legend-dot dot-ash" />本轮已用</span>
        </div>
        <span className="stage-motto">先定结果 · 再演光路</span>
      </footer>
    </div>
  );
}
