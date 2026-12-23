---
name: Calm Security Architecture
colors:
  surface: '#f7f9fb'
  surface-dim: '#d8dadc'
  surface-bright: '#f7f9fb'
  surface-container-lowest: '#ffffff'
  surface-container-low: '#f2f4f6'
  surface-container: '#eceef0'
  surface-container-high: '#e6e8ea'
  surface-container-highest: '#e0e3e5'
  on-surface: '#191c1e'
  on-surface-variant: '#3d4947'
  inverse-surface: '#2d3133'
  inverse-on-surface: '#eff1f3'
  outline: '#6d7a77'
  outline-variant: '#bcc9c6'
  surface-tint: '#006a61'
  primary: '#00685f'
  on-primary: '#ffffff'
  primary-container: '#008378'
  on-primary-container: '#f4fffc'
  inverse-primary: '#6bd8cb'
  secondary: '#006a63'
  on-secondary: '#ffffff'
  secondary-container: '#99efe5'
  on-secondary-container: '#006f67'
  tertiary: '#545c72'
  on-tertiary: '#ffffff'
  tertiary-container: '#6c748b'
  on-tertiary-container: '#fefcff'
  error: '#ba1a1a'
  on-error: '#ffffff'
  error-container: '#ffdad6'
  on-error-container: '#93000a'
  primary-fixed: '#89f5e7'
  primary-fixed-dim: '#6bd8cb'
  on-primary-fixed: '#00201d'
  on-primary-fixed-variant: '#005049'
  secondary-fixed: '#9cf2e8'
  secondary-fixed-dim: '#80d5cb'
  on-secondary-fixed: '#00201d'
  on-secondary-fixed-variant: '#00504a'
  tertiary-fixed: '#dae2fd'
  tertiary-fixed-dim: '#bec6e0'
  on-tertiary-fixed: '#131b2e'
  on-tertiary-fixed-variant: '#3f465c'
  background: '#f7f9fb'
  on-background: '#191c1e'
  surface-variant: '#e0e3e5'
typography:
  display-lg:
    fontFamily: Plus Jakarta Sans
    fontSize: 3rem
    fontWeight: '700'
    lineHeight: 3.5rem
    letterSpacing: -0.025em
  headline-lg:
    fontFamily: Plus Jakarta Sans
    fontSize: 2rem
    fontWeight: '600'
    lineHeight: 2.5rem
    letterSpacing: -0.02em
  headline-lg-mobile:
    fontFamily: Plus Jakarta Sans
    fontSize: 1.5rem
    fontWeight: '600'
    lineHeight: 2rem
    letterSpacing: -0.015em
  headline-md:
    fontFamily: Plus Jakarta Sans
    fontSize: 1.5rem
    fontWeight: '600'
    lineHeight: 2rem
    letterSpacing: -0.015em
  headline-sm:
    fontFamily: Plus Jakarta Sans
    fontSize: 1.125rem
    fontWeight: '600'
    lineHeight: 1.625rem
    letterSpacing: -0.01em
  body-lg:
    fontFamily: Inter
    fontSize: 1.125rem
    fontWeight: '400'
    lineHeight: 1.75rem
    letterSpacing: 0em
  body-md:
    fontFamily: Inter
    fontSize: 0.9375rem
    fontWeight: '400'
    lineHeight: 1.5rem
    letterSpacing: 0em
  body-sm:
    fontFamily: Inter
    fontSize: 0.8125rem
    fontWeight: '400'
    lineHeight: 1.25rem
    letterSpacing: 0.01em
  code-md:
    fontFamily: JetBrains Mono
    fontSize: 0.875rem
    fontWeight: '500'
    lineHeight: 1.375rem
    letterSpacing: -0.01em
  code-sm:
    fontFamily: JetBrains Mono
    fontSize: 0.75rem
    fontWeight: '500'
    lineHeight: 1.125rem
    letterSpacing: 0em
  label-caps:
    fontFamily: Inter
    fontSize: 0.6875rem
    fontWeight: '600'
    lineHeight: 1rem
    letterSpacing: 0.05em
rounded:
  sm: 0.25rem
  DEFAULT: 0.5rem
  md: 0.75rem
  lg: 1rem
  xl: 1.5rem
  full: 9999px
spacing:
  gutter: 1.5rem
  gutter-mobile: 1rem
  margin: 2.5rem
  margin-mobile: 1rem
  space-xs: 0.25rem
  space-sm: 0.5rem
  space-md: 1rem
  space-lg: 1.5rem
  space-xl: 2.5rem
  space-2xl: 4rem
---

## Brand & Style

This design system delivers an authorized continuous penetration testing and web security experience engineered around clarity, calm precision, and mutual trust. Unlike traditional Security Operations Center (SOC) environments that bombard operators with alarmist alerts, dense charts, and overwhelming tables, this interface uses generous whitespace, focused editorial composition, and calm authority.

The visual direction blends **Minimalism** with **Modern Enterprise Precision**:
- **Personality:** Methodical, dignified, transparent, and authoritative.
- **Tone:** Technical validation without panic. Findings are presented as structured engineering problems with definitive verification trails.
- **Target Audience:** Engineering leads, security consultants, infrastructure owners, and compliance auditors who demand immediate scope clarity and reproducible proof of concept.
- **Core Emotional Goal:** Relieve alert fatigue. Replace chaos with verified clarity and straightforward re-testing workflows.

## Colors

The palette establishes an open, hygienic environment where critical statuses stand out through high-clarity tokens rather than visual noise.

### Foundations & Canvas
- **Background (`#F8FAFC`):** Crisp off-white canvas preventing screen glare during prolonged review sessions.
- **Surface Surface-Elevated (`#FFFFFF`):** Pure white container backgrounds creating clear structural isolation against the slate canvas.
- **Borders & Dividers (`#E2E8F0`):** Hairline separation defining scopes and verified states.
- **Text Primary (`#0F172A`):** Deep ink-slate ensuring maximum contrast and editorial weight.
- **Text Secondary / Muted (`#64748B`):** Supporting metadata, timestamp, and label styling.

### Accent & Interaction
- **Primary Teal (`#0D9488`):** Authoritative, calm action color for verified states, primary triggers, and navigation markers.
- **Primary Hover (`#0B655E`):** Deeper saturation for active user intention.
- **Primary Subtle / Wash (`#F0FDFA`):** Low-contrast tinted fills for badges and active navigation indicators.

### Vulnerability Severity & State Tokens
- **Critical (`#E11D48` / Rose Red):** Used strictly for exploitable, high-risk vulnerabilities. Soft fill: `#FFF1F2`.
- **High (`#EA580C` / Vibrant Orange):** Major architectural exposure. Soft fill: `#FFF7ED`.
- **Medium (`#D97706` / Amber):** Configuration weaknesses and restricted vectors. Soft fill: `#FFFBEB`.
- **Low (`#2563EB` / Calm Blue):** Informational exposures and hardening advisories. Soft fill: `#EFF6FF`.
- **Clean / Verified (`#059669` / Emerald):** Cryptographically or manually confirmed remediations. Soft fill: `#ECFDF5`.
- **Regression (`#9333EA` / Purple):** Re-opened vulnerabilities detected during automated sweeps. Soft fill: `#FAF5FF`.

## Typography

Typography establishes an immediate boundary between conversational human narrative and technical targets:

1. **Plus Jakarta Sans (Headlines & Page Titles):** Friendly geometry that softens technical stress while retaining modern structural authority.
2. **Inter (Body & System Instructions):** Neutral, hyper-legible workhorse for descriptions, security guidance, and contextual explanations.
3. **JetBrains Mono (Technical Scope & Findings):** Strictly reserved for:
   - Target root domains, subdomains, CIDR ranges, and wildcards.
   - HTTP response codes, query parameters, header keys, and payload strings.
   - DNS TXT tokens and authorization hashes.
   - Never use monospace for conversational UI labels or primary navigation.

## Layout & Spacing

This platform deliberately avoids multi-tiered sidebars, collapsibles, and split dashboard panes. The layout adheres to a **centered, linear editorial container model**.

### Layout Structure
- **Navigation:** Single slim top navigation bar (64px height) locked to the maximum content constraint.
- **Canvas Width:** Central readable column constrained to a maximum width of `768px` for reading views and `1040px` for multi-item finding rosters.
- **Section Rhythm:**
  - Standard inter-card separation uses `space-lg` (1.5rem).
  - Scope boundaries and domain groups use `space-xl` (2.5rem).
  - Primary workflow transitions use `space-2xl` (4rem).

### Breakpoints & Fluidity
- **Desktop (>= 1024px):** Centered max-width column, `margin` at 2.5rem, full inline presentation of target status and re-test triggers.
- **Tablet (768px - 1023px):** Fluid column with `margin` at 2rem. Status badges stay inline with headers.
- **Mobile (< 768px):** Single-column stack, `margin` drops to 1rem. Meta attributes wrap below finding headers. Buttons expand to full width.

## Elevation & Depth

Visual hierarchy uses **low-contrast delicate outlines and ambient micro-shadows** rather than deep 3D planes. The aesthetic stays grounded, calm, and readable.

- **Surface Plane (`Level 0`):** The `#F8FAFC` base application canvas.
- **Card Plane (`Level 1`):** Pure white (`#FFFFFF`) backed by a delicate `1px solid #E2E8F0` border and an ultra-soft ambient shadow: `0 1px 3px 0 rgba(15, 23, 42, 0.03), 0 1px 2px -1px rgba(15, 23, 42, 0.02)`.
- **Card Hover / Focused Target:** Subtle elevation adjustment: border transitions to `#CBD5E1` with shadow expanding to `0 4px 6px -1px rgba(15, 23, 42, 0.04), 0 2px 4px -2px rgba(15, 23, 42, 0.02)`.
- **Modals & Verification Drawers (`Level 2`):** Elevated over a softened scrim (`rgba(15, 23, 42, 0.25)` blur 4px), bordered with `#E2E8F0`, and finished with `0 20px 25px -5px rgba(15, 23, 42, 0.05), 0 8px 10px -6px rgba(15, 23, 42, 0.03)`.

## Shapes

The system relies on balanced rounded geometry (`roundedness: 2` = 0.5rem base) that feels clean, modern, and human without appearing overly casual:

- **Cards & Scope Blocks:** `12px` (0.75rem) to establish a distinct, contained boundary.
- **Buttons, Form Inputs & Verification Fields:** `8px` (0.5rem) for consistent, accessible click surfaces.
- **Severity & Status Badges:** `6px` (0.375rem) compact rounded corners to preserve high line density.
- **Monospace Code Pills / Tokens:** `4px` (0.25rem) subtle rounding that retains the structural box profile of technical data.

## Components

### Buttons
- **Primary Action ("Request re-test", "Initiate Scan"):** Solid Teal `#0D9488` background, `#FFFFFF` text, `font-medium`, 8px border radius. Hover: `#0B655E`. Active: `#0F766E`. Padding: 10px 20px.
- **Secondary / Scoping Action:** Pure white background, 1px border `#E2E8F0`, `#0F172A` text. Hover: `#F8FAFC` background, `#CBD5E1` border.
- **Strict Prohibition:** Under no circumstances will any component display an "Auto-fix" button. Remediations are strictly handled by authorized engineers, verified via "Request re-test".

### Severity & Status Badges
- Displayed as a pairing of low-opacity tinted background and high-contrast solid text.
- Form factor: Height 24px, 6px radius, padding 2px 8px, font: `label-caps` or `code-sm`.
- Formats:
  - `Critical`: Background `#FFF1F2`, text `#E11D48`, border `1px solid #FFE4E6`.
  - `High`: Background `#FFF7ED`, text `#EA580C`, border `1px solid #FFEDD5`.
  - `Medium`: Background `#FFFBEB`, text `#D97706`, border `1px solid #FEF3C7`.
  - `Low`: Background `#EFF6FF`, text `#2563EB`, border `1px solid #DBEAFE`.
  - `Verified Clean`: Background `#ECFDF5`, text `#059669`, border `1px solid #D1FAE5`.
  - `Regression`: Background `#FAF5FF`, text `#9333EA`, border `1px solid #F3E8FF`.

### DNS & Authorization Verification Cards
- Pre-flight authorization components must display ownership validation clearly.
- Render target verification records inside dedicated white cards:
  - Protocol label (`TXT`, `CNAME`, or `HTTP Header`) in `code-sm` uppercase.
  - Verification host and token string set in `JetBrains Mono` (`code-md`), accompanied by a single-click copy action.
  - Active authorization status indicator (live pulsing `#059669` dot for confirmed, `#D97706` for awaiting propagation).

### Cards & Finding Details
- Single-purpose layout with generous `space-lg` internal padding.
- Finding card header features severity badge, finding title, and affected asset in monospace.
- Body content presents structured steps to reproduce, raw payload in code block, and verified audit timestamps.
- Card footers feature verification history and the primary action: `Request re-test`.

### Input Fields & Technical Parameters
- Background `#FFFFFF`, border `1px solid #E2E8F0`, 8px radius, text `#0F172A`.
- Target entry fields (domains, IP ranges) default to `JetBrains Mono` font.
- Focus state: Border transitions to `#0D9488` with a 2px outer ring in `rgba(13, 148, 136, 0.15)`.