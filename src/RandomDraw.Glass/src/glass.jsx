import React from 'react';
import LiquidGlass from 'liquid-glass-react';

// The four materials are all rendered by the real liquid-glass-react component.
// Tiers change optical strength rather than replacing the library with a CSS fake.
const MATERIAL_BASE = {
  stage: { displacementScale: 46, blurAmount: 0.09, saturation: 138, aberrationIntensity: 2.2, elasticity: 0.12, cornerRadius: 28 },
  rail: { displacementScale: 36, blurAmount: 0.12, saturation: 130, aberrationIntensity: 2.0, elasticity: 0.1, cornerRadius: 26 },
  button: { displacementScale: 24, blurAmount: 0.07, saturation: 155, aberrationIntensity: 2.2, elasticity: 0.28, cornerRadius: 16 },
  thick: { displacementScale: 54, blurAmount: 0.17, saturation: 134, aberrationIntensity: 2.5, elasticity: 0.1, cornerRadius: 26 },
};

const TIER_GLASS = [
  { scale: 0.64, blur: 0.55, elastic: 0.2 },
  { scale: 0.8, blur: 0.74, elastic: 0.55 },
  { scale: 0.93, blur: 0.88, elastic: 0.85 },
  { scale: 1.06, blur: 1.0, elastic: 1 },
];

export function materialProps(material, tier = 2, calm = false) {
  const base = MATERIAL_BASE[material] ?? MATERIAL_BASE.stage;
  const k = TIER_GLASS[Math.max(0, Math.min(3, tier || 0))];
  return {
    ...base,
    displacementScale: Math.round(base.displacementScale * k.scale),
    blurAmount: Number((base.blurAmount * k.blur).toFixed(4)),
    elasticity: calm ? 0 : Number((base.elasticity * k.elastic).toFixed(3)),
  };
}

export function Backdrop() {
  return (
    <div className="atmosphere" aria-hidden="true">
      <div className="atmosphere-base" />
      <div className="halo halo-brass" />
      <div className="halo halo-steel" />
      <div className="orbit orbit-a" />
      <div className="orbit orbit-b" />
      <div className="ghost-mark">44</div>
      <div className="meridian" />
      <div className="meridian meridian-v" />
      <div className="ruler ruler-top" />
      <div className="ruler ruler-bottom" />
      <div className="dust" />
      <div className="vignette" />
    </div>
  );
}

/** A full-bleed glass surface. The wrapper gives the absolutely positioned library
 *  root a measurable box; the real LiquidGlass element fills it. */
export function GlassSurface({ slotClass = '', material = 'stage', tier = 2, calm = false, children }) {
  const props = materialProps(material, tier, calm);
  return (
    <div className={`glass-slot ${slotClass}`}>
      <LiquidGlass
        {...props}
        mode="standard"
        padding="0"
        style={{ position: 'absolute', top: '50%', left: '50%', width: '100%', height: '100%' }}
      />
      {/* Keep changing content outside the SVG-filtered element. In WebView2 the
          ancestor filter is re-rasterised whenever animated descendants change,
          which turns the real glass shell into a per-frame paint trap. */}
      <div className="glass-content glass-overlay">{children}</div>
    </div>
  );
}

export function GlassButton({
  children,
  onClick,
  disabled = false,
  variant = 'secondary',
  tier = 2,
  calm = false,
  id,
  autoFocus = false,
  ariaLabel,
  role,
  ariaChecked,
  ariaPressed,
  ariaExpanded,
  ariaHaspopup,
  title,
}) {
  const props = materialProps('button', tier, calm);
  // The library wrapper handles pointer click; the nested native <button> makes
  // keyboard activation and accessibility work. Its click bubbles once to the root.
  return (
    <div className={`glass-slot glass-button-slot btn-${variant}`} data-variant={variant}>
      <LiquidGlass
        {...props}
        mode="standard"
        padding="0"
        onClick={disabled ? undefined : onClick}
        style={{ position: 'absolute', top: '50%', left: '50%', width: '100%', height: '100%' }}
      >
        <button
          type="button"
          id={id}
          className={`hit-button hit-${variant}`}
          disabled={disabled}
          autoFocus={autoFocus}
          aria-label={ariaLabel}
          role={role}
          aria-checked={ariaChecked}
          aria-pressed={ariaPressed}
          aria-expanded={ariaExpanded}
          aria-haspopup={ariaHaspopup}
          title={title}
        >
          {children}
        </button>
      </LiquidGlass>
    </div>
  );
}
