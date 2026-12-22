# TweakLedger v2 — Visual design spec

Paste-ready C# tokens are in Appendix C. The data in every mock-up is invented.

Owner of: colors, typography, spacing, icons, component styling, page geometry, motion.
Not owner of: structure, flows, Spanish copy. Those are in `ux-spec.md` (same folder) and win on any question of content. This file maps every component of ux-spec Appendix B (see 5.0).
Rendering target: WinForms, .NET Framework 4.8, C# 5, GDI+ only, dark theme only, no image assets.

**Direction in one sentence:** a near-black instrument panel built from hairlines and alignment, where neutral grays carry everything, one indigo accent marks only what TweakLedger is doing or about to do, and semantic color appears only on exceptions.

All pixel values are at 100% DPI (96). Multiply by `dpi/96` and round (`S(v)`); hairlines stay 1 physical px up to 150%. Fonts are given in pt and scale by themselves.

---

## 1. Principles and critique

### 1.1 Principles (5)

1. **Structure by hairline and alignment, not by fill.** One left edge and one right edge per page. Containers are a 1 px outline over a fill that is barely lighter than the page. No borderless filled cards.
2. **Quiet by default; color is a signal.** Normal states have no color and often no label. Green, amber, red and blue exist only for results and exceptions, and never as body text.
3. **One accent, one meaning.** Indigo = "TweakLedger acts here": switch on, staged change, the single primary button, selection, focus. At most one accent-filled button on screen.
4. **The control is the explanation.** Switch = live state, checkbox = include, segmented = choose one. No legends in headers, no state columns, no detail panes; text is one line and the rest expands in place.
5. **Fixed rhythm, no decoration.** Two row heights, three button heights, four radii, seven text roles. No gradients, glows, shadows-as-style, caps, or motion longer than 150 ms.

### 1.2 Critique of v1 and what to delete

| # | Problem in v1 | Verdict |
|---|---|---|
| 1 | The brightest pixels on screen are bugs: a pure white selected row with black text (stock ListView) and white native scrollbar tracks on every page. | Delete every native ListView, TextBox scrollbar, CheckBox and MessageBox. Nothing system-colored may remain. |
| 2 | Green means brand, primary action, "Seguro", "Aplicado", "Mantener" and the reclaimable total at once. Orange means severity, big sizes, "Desactivar" advice and "Parcial". Blue text looks like links and is not. | Delete all colored body text. Color only in tags, notes, icons, the switch and the primary button. |
| 3 | Every toolbar has 3 to 5 equal bordered buttons at two different heights (34 and 40 px), one of them green with dark text. | One primary per page. Everything else is secondary, ghost, link or icon. Three fixed heights. |
| 4 | Columns print non-information: "Riesgo: Seguro" x33, "Reinicio: No" x33, "Estado: Pendiente" x30. | Delete the columns. Absence is the default; a tag appears only for the exception. |
| 5 | Master-detail wastes ~150 px on a panel that usually says "Selecciona un elemento...", while the list truncates the descriptions it has ("...navegadores y apps. Solo s..."). | Delete all bottom detail panels. Details expand inline in the row. |
| 6 | Optimizar has two navigation rails (sidebar 224 px + category list 210 px): 36% of the window before any content. | Delete the category rail. Levels are tabs, topics are section headers. |
| 7 | Legends compensate for wrong controls: "(marcado = activo)", "(marcada = se cierra)", "(selecciona y elige)". | Delete the legends; use the right control. |
| 8 | Shouting: "ACTIVAR GAME BOOST", "Revertir TODO", "IMPORTANTE", "NO recomendado", "PROCESADOR". | No ALL CAPS anywhere. Sentence case only. |
| 9 | Dead chrome: two-tone logo plus tagline, a 30 px status strip that says "Listo", a title bar repeating name, version and tagline. | Delete tagline and status strip. One-color wordmark. Title bar text: `TweakLedger`. |
| 10 | Six heavy navy hardware cards with uppercase captions and raw WMI strings take the best 180 px of the dashboard. | Delete. Hardware becomes a collapsed key-value list ("Tu equipo"). |
| 11 | Findings are cards with a colored stripe + caps tag + bold title + paragraph: four competing signals, three items visible. | Delete stripes and caps tags. A finding is a list row with a small sentence-case severity word. |
| 12 | Misalignment everywhere: title x=264, subtitle x=263, toolbar and cards x=258, section label x=262; right edges 1186 / 1146 / scrollbar. | One column: every block starts and ends on the same two x coordinates. |
| 13 | Empty states are accidents: a list row saying "Todavía no se ha aplicado nada", a blank gray log box, a monospace textbox used for a friendly tip. | Designed empty, loading and error states (5.27). Mono only for technical values. |
| 14 | A red "Sin permisos de administrador" pinned to the sidebar looks like a permanent failure; a 4 px green progress line floats with no anchor. | Banner only when it applies; progress lives in the activity bar. |

---

## 2. Color tokens

One palette. Hex values are exact. "A" values are alpha 0-255 for `Color.FromArgb(A, r, g, b)` painted over whatever is beneath.

### 2.1 Surfaces and hairlines

| Token | C# name | Value | Used for |
|---|---|---|---|
| bg.base | `BgBase` | `#0B0B0D` | Sidebar, log well |
| bg.canvas | `BgCanvas` | `#101013` | Content area, track of the boxed segmented control, detail wells inside rows and dialogs |
| bg.surface | `BgSurface` | `#16161A` | Containers (lists, cards, hero, strips), text fields |
| bg.raised | `BgRaised` | `#1D1D22` | Row hover, selected nav item, secondary button, page bar, activity bar, toast, dialog, menu |
| fill.hover | `FillHover` | `#25252B` | Hover of anything raised, row pressed, tooltip, skeleton bars |
| fill.pressed | `FillPressed` | `#2D2D34` | Pressed secondary button, neutral segment thumb |
| border.subtle | `BorderSubtle` | `#27272E` | Row dividers, sidebar edge, tab baseline, wells |
| border.default | `BorderDefault` | `#303038` | Outline of containers, fields, secondary buttons, segmented track |
| border.strong | `BorderStrong` | `#42424C` | Hover outlines; outline of floating surfaces (page bar, toast, dialog, menu, tooltip); top edge of the activity bar |
| border.control | `BorderControl` | `#70707C` | Checkbox, radio and switch-off outlines (3:1 or better on every surface) |

Four surface levels (base, canvas, surface, raised) plus two interaction fills. Never invent a fifth gray.

### 2.2 Text

| Token | C# name | Value | Used for |
|---|---|---|---|
| text.primary | `TextPrimary` | `#EDEDF0` | Titles, row titles, values, button labels |
| text.secondary | `TextSecondary` | `#A8A8B3` | Subtitles, second lines, section labels, ghost button labels |
| text.tertiary | `TextTertiary` | `#8E8E99` | Captions, counters, neutral notes, placeholders, idle icons |
| text.disabled | `TextDisabled` | `#5A5A64` | Disabled labels only |
| text.onAccent | `TextOnAccent` | `#FFFFFF` | Label on accent or danger-solid fills, switch knob (on) |

### 2.3 Accent (indigo) — the only accent

| Token | C# name | Value | Used for |
|---|---|---|---|
| accent | `Accent` | `#5E5CE6` | Primary button fill, switch on, checkbox and radio checked, nav indicator, tab underline, progress |
| accent.hover | `AccentHover` | `#6664EA` | Hover of the above |
| accent.pressed | `AccentPressed` | `#5250D2` | Pressed of the above |
| accent.text | `AccentText` | `#9896FF` | Links, staged notes and markers, focus ring, badge dot, spinner arc |
| accent.tint | `AccentTint` | accent, A=20 (8%) | Fill overlay of the "active" hero and state card, selected radio card |
| accent.subtle | `AccentSubtle` | accent, A=41 (16%) | Accent tag fill, nav count badge |
| accent.thumb | `AccentThumb` | accent, A=61 (24%) | Thumb of a segment that makes TweakLedger act (Cerrar, Limitar) |
| accent.staged | `AccentStaged` | accent, A=77 (30%) | Track of a switch staged to turn on |
| accent.border | `AccentBorder` | accent, A=128 (50%) | Outline of the active hero / state card and the selected radio card |
| selection | `Selection` | accent, A=89 (35%) | Text selection in fields and log |

### 2.4 Semantic

| Token | C# name | Value | Subtle fill (A=36, 14%) | Used for |
|---|---|---|---|---|
| success | `Success` | `#3FCF8E` | on surface `#1C302A` | Result icon and line, "Liberado" notes |
| warning | `Warning` | `#F2B544` | on surface `#352C20` | "Riesgo medio" tag, "Importante", warning notes, restart pill, not-elevated banner |
| danger | `Danger` | `#FF6B6B` | on surface `#372225` | "Riesgo alto" tag, "Crítico", row error line, danger button label |
| info | `Info` | `#5EB0EF` | on surface `#202C38` | Info icon in the details dialog and log only |
| danger.solid | `DangerSolid` | `#CC3035` | hover `#D63A3F`, pressed `#B8272C` | Fill of the confirming button in danger dialogs, nowhere else |

Subtle fill = the semantic color at A=36 over the surface beneath (precomputed on canvas: success `#172B24`, warning `#30271A`, danger `#321D1F`, info `#1B2732`). Banner fill = warning at A=26 (10%) over canvas = `#272118`. Danger outline = danger at A=102 (40%).

### 2.5 Overlays and effects

| Token | C# name | Value | Used for |
|---|---|---|---|
| overlay.hover | `HoverOverlay` | white, A=15 (6%) | Hover of ghost and icon buttons, nav items, menu items, link rows, neutral tag fill |
| overlay.press | `PressOverlay` | white, A=26 (10%) | Pressed of the same |
| scrim | `Scrim` | black, A=153 (60%) | Behind dialogs, over the whole client area |
| shadow | `Shadow1/2/3` | black, A=70 / 36 / 14 | Three 1 px strokes at 1, 2 and 3 px outside a floating surface (the only shadow in the app) |
| scroll.thumb | `ScrollThumb` | white, A=36 idle / 61 hover / 87 drag | Custom scrollbar |

### 2.6 Contrast (WCAG 2.1 relative luminance; body text needs 4.5:1, non-text 3:1)

Text on plain surfaces:

| Text color | on base | on canvas | on surface | on raised | on fill.hover | on fill.pressed |
|---|---|---|---|---|---|---|
| text.primary `#EDEDF0` | 16.83 | 16.26 | 15.44 | 14.37 | 13.04 | 11.70 |
| text.secondary `#A8A8B3` | 8.35 | 8.07 | 7.66 | 7.13 | 6.47 | 5.80 |
| text.tertiary `#8E8E99` | 6.07 | 5.86 | 5.57 | 5.18 | 4.70 | 4.22 (never placed there) |
| accent.text `#9896FF` | 7.62 | 7.36 | 7.00 | 6.51 | 5.91 | 5.30 |
| success `#3FCF8E` | 9.86 | 9.52 | 9.05 | 8.41 | 7.64 | 6.85 |
| warning `#F2B544` | 10.74 | 10.37 | 9.85 | 9.17 | 8.32 | 7.46 |
| danger `#FF6B6B` | 7.09 | 6.84 | 6.50 | 6.05 | 5.49 | 4.93 |
| info `#5EB0EF` | 8.36 | 8.08 | 7.68 | 7.14 | 6.48 | 5.81 |
| text.disabled `#5A5A64` | 2.89 | 2.79 | 2.65 | 2.46 | n/a | n/a |

text.disabled is below AA on purpose (WCAG exempts disabled controls). It is never used for text the user must read: rows that are unavailable or protected use text.tertiary.

Text on tinted fills:

| Pair | Ratio |
|---|---|
| white on accent / accent.hover / accent.pressed | 5.06 / 4.59 / 6.11 |
| white on danger.solid / hover / pressed | 5.20 / 4.63 / 6.24 |
| accent.text on accent.subtle over base / canvas / surface / raised | 6.72 / 6.41 / 6.04 / 5.60 |
| text.primary on accent.thumb over canvas (`#232245`) | 12.97 |
| text.primary / secondary / tertiary / accent.text on accent.tint over surface (`#1C1B2A`) | 14.50 / 7.19 / 5.23 / 6.57 |
| success on its subtle fill over base / canvas / surface / raised | 7.88 / 7.48 / 6.99 / 6.42 |
| warning on its subtle fill over base / canvas / surface / raised | 8.44 / 8.02 / 7.48 / 6.86 |
| danger on its subtle fill over base / canvas / surface / raised | 5.98 / 5.68 / 5.34 / 4.92 |
| info on its subtle fill over base / canvas / surface / raised | 6.85 / 6.46 / 6.04 / 5.55 |
| text.primary on the banner fill (`#272118`) | 13.65 |

Non-text: border.control on canvas / surface / raised = 3.89 / 3.69 / 3.44. Accent fill on base / canvas / surface / raised = 3.89 / 3.75 / 3.57 / 3.32. Focus ring (accent.text) is 5.3 or better everywhere. Container hairlines (1.2 to 1.9:1) are decorative separators and carry no information alone.

---

## 3. Type ramp (7 roles)

| Role | C# name | Font | Size | Default color | Case | Line box |
|---|---|---|---|---|---|---|
| Page title | `FontTitle` | Segoe UI Semibold | 15 pt (20 px) | text.primary | Sentence | 28 |
| Section label | `FontLabel` | Segoe UI Semibold | 9 pt (12 px) | text.secondary | Sentence | 16 |
| Row title | `FontRow` | Segoe UI (Regular) | 9.75 pt (13 px) | text.primary | Sentence | 18 |
| Body | `FontBody` | Segoe UI (Regular) | 9 pt (12 px) | text.secondary | Sentence | 16 |
| Caption | `FontCaption` | Segoe UI (Regular) | 8.25 pt (11 px) | text.tertiary | Sentence | 16 |
| Mono | `FontMono` | Consolas (Regular) | 9 pt (12 px) | text.secondary | As is | 16 |
| Hero numeric | `FontHero` | Segoe UI Semibold | 24 pt (32 px) | text.primary | Digits | 44 |

Rules

- **No ALL CAPS and no letter-spacing, anywhere.** Acronyms keep their own case (CPU, GPU, RAM, DNS, FPS, BIOS, Hz).
- Only two weights exist: Regular and Semibold. No Bold, Light, Italic or underline (links underline on hover only).
- Segoe UI digits are tabular: right-align every number column and never pad with spaces.
- Where each role is also used:
  - Page title: hero and state-card headline, dialog title, big sentence of the summary strip.
  - Section label: topic/group headers, tab labels, label of primary and danger-solid buttons, toast action.
  - Row title: nav labels, dialog body (in text.secondary), option labels, disclosure lines.
  - Body: page subtitle, second line of rows, intro lines, label of secondary / ghost / danger buttons, field text, tooltip (in text.primary), toast text (in text.primary), activity bar text (in text.primary).
  - Caption: tags, notes, counters, helper lines, footnotes, segment labels of the boxed segmented control, version.
  - Mono: registry paths, commands, saved values, log lines. Never for prose.
  - Hero numeric: the score numeral and the size figure of the summary strip. Its unit or suffix ("GB", "para liberar") is set in Page title font, text.tertiary, on the same baseline, 6 px after the number.
- One exception outside the ramp: the wordmark "TweakLedger" in the sidebar, Segoe UI Semibold 10.5 pt (14 px), text.primary (`FontBrand`).
- Text that does not fit ends in an ellipsis (`EndEllipsis`) and gets a tooltip with the full string. Titles are never truncated by design (40 characters by UX rule); second lines may be.

---

## 4. Metrics

### 4.1 Scales

| Scale | Values |
|---|---|
| Spacing | 2, 4, 6, 8, 12, 16, 20, 24, 32 px. Nothing else. |
| Radius | 4 (checkbox, tag, segment thumb, skeleton bar) · 6 (buttons, fields, nav item, segmented track, tooltip, wells) · 10 (containers, cards, banner, page bar, toast, menu) · 12 (dialog) · full (switch, radio, dots, badges, scrollbar thumb) |
| Hairline | 1 px, always. Accent underline of tabs and progress line: 2 px. Focus ring: 2 px. |
| Row height | 40 (one line) · 56 (two lines). Disclosure line 36. Section header 32. |
| Control height | Button S 28 · M 32 · L 40. Field 32. Boxed segmented 26. Switch 36x20. Checkbox and radio 16. Tag 20. |
| Icon size | 12 (chevrons, close, tag-sized) · 16 (everything else) · 24 (empty and error states) |

Hit targets are at least 32 px high: a 28 px button, a 26 px segmented control, a switch or a checkbox keep their visual size but their click rectangle is inflated to 32 px.

### 4.2 Window frame (client area 1204 x 761 at the default 1220 x 800 window)

| Region | Geometry |
|---|---|
| Sidebar | x 0-207, width 208, fill bg.base, 1 px border.subtle on its right edge (x=207). Never collapses. |
| Content area | x 208 to the right edge, fill bg.canvas |
| Page padding | 32 px left and right (24 px when the content area is narrower than 900 px), so the column is x 240-1171 (932 px) at the default size |
| Column max width | 1040 px, centered in the content area when there is room (ux-spec 1.3). Header, tabs, containers, page bar, banner and toast all use the column. |
| Header | y 0-95 (96 px), fixed: title box at y=24 (28 high), subtitle at y=54 (18 high), right-aligned controls 32 px high at y=32 |
| Tabs (pages that have them) | y 88-123, fixed. The scrolling viewport starts right under the tab baseline (y=124) and its content has 12 px of top padding, so the first block sits at y=136 and scrolled content slides under the baseline. |
| Body | Starts at y=96 (y=136 with tabs). The only scrolling region of a page. Bottom padding 20. |
| Page bar region | 76 px high, docked under the body while it has something to show (5.20) |
| Activity bar | 44 px high, docked at the very bottom of the content area, full bleed, only while a task runs or reports (5.22) |
| Scrollbar lane | 6 px thumb, 3 px from the right edge of the content area. It overlays the page padding and never shifts content. |

Vertical rhythm inside the body: block to block 20 px; section header (32) sits directly on its container; container to next section header 20 px; intro line to what follows 4 px.

At the minimum window (1020 x 660, client 1004 x 621): content area 796, padding 24, column x 232-979 (748 px, above the 744 px the UX spec lays out for). Per-page changes are listed in section 7.

---

## 5. Components

### 5.0 Map from ux-spec Appendix B

| ux-spec component | Section here | ux-spec component | Section here |
|---|---|---|---|
| Switch (off, on, staged, disabled) | 5.5 | Page bar | 5.20 |
| Segmented control: level tabs, page tabs | 5.8 (tab variant) | Banner | 5.21 |
| Segmented control: Cerrar/Limitar/Ignorar, Automático/Manual, log filter | 5.9 (boxed variant) | Activity bar | 5.22 |
| Checkbox | 5.6 | Toast | 5.23 |
| Radio card | 5.7 | Dialog | 5.24 |
| Expandable row | 5.11, variants in 5.12 | Overflow menu | 5.25 |
| Tag / note | 5.10 | Skeleton row, empty state, error state | 5.27 |
| Section header | 5.13 | Sidebar item (count badge, dot badge, footer pill) | 5.2 |
| Disclosure line | 5.14 | Search field | 5.28 |
| Hero / state card | 5.16, 5.17 | Summary strip | 5.18 |

Also specified: page header and icon button 5.3, buttons and links 5.4, intro line and footnote 5.15, key-value grid ("Tu equipo", the stat tile) 5.19, tooltip 5.26, scrollbar 5.29, log view 5.30.

Two styling decisions that differ from the ASCII sketches in ux-spec (structure is unchanged): the row chevron sits at the far right, after the control (5.11); and the "segmented control" has two looks, underline tabs for switching views and a boxed control for choosing a value (5.8, 5.9).

### 5.1 Rules shared by every control

- **Hover and pressed are instant** (no fade). Cursor is `Hand` over anything clickable.
- **Focus** is shown only for keyboard focus: a 2 px ring in accent.text, 2 px outside the control (ring outer edge = bounds + 4), radius = control radius + 3. Rows draw it inside (inset 2, radius 6). Fields do not use a ring: their outline turns accent.text.
- **Disabled**: label text.disabled, fill removed, outline border.subtle, no hover, default cursor. Controls disabled because a task is running also show the tooltip from ux-spec 9.10.
- **Busy**: a 16 px spinner (5.22) takes the place of the control or precedes the label; the control is disabled.
- **Selected** never uses a system highlight. Each component below states its own selected look.

### 5.2 Sidebar

Geometry (x from the window's left edge; `H` = client height)

| Part | Spec |
|---|---|
| Brand mark | 20 x 20 at (16, 18): rounded square, radius 6, fill accent. Inside, two white parallelograms (`FillPolygon`, anti-aliased): (20,33) (23,33) (27,23) (24,23) and (25,33) (28,33) (32,23) (29,23). The same drawing at 16/32/48 px is the window icon (render to a bitmap, `Icon.FromHandle`). |
| Wordmark | "TweakLedger", `FontBrand`, text.primary, x=46, vertically centered on y=28. One color. No tagline. |
| Nav item | x=8, width 192, height 34, radius 6, 2 px apart. Top edges: Inicio 60 · Game Boost 96 · Optimizar 132 · Limpieza 168 · Arranque 204 · Apps 240 · divider · Historial 291 |
| Divider | 1 px border.subtle, x 16-191, y=282 |
| Item content | Icon 16 px at x=20, top+9. Label `FontRow` at x=46, vertically centered. Badge right-aligned 10 px from the item's right edge. |
| Version | `FontCaption`, text.tertiary, x=16, box y=H-32 to H-16 |
| Language | S icon button with glyph E774 16 px, right edge at x=192, centered on the version's line |
| Restart pill | Only when a restart is pending: x=16, y=H-68, 176 x 28, radius 6, fill warning A=36; glyph E777 12 px (warning) at x+10; "Reinicio pendiente" `FontCaption` warning at x+28. Hover fill A=56, pressed A=46, focus ring. |

Nav item states

| State | Fill | Icon | Label | Indicator |
|---|---|---|---|---|
| Default | none | text.tertiary | text.secondary | none |
| Hover | overlay.hover | text.secondary | text.primary | none |
| Pressed | overlay.press | text.secondary | text.primary | none |
| Selected (current page) | bg.raised | text.primary | text.primary | 3 x 16 pill, radius 1.5, accent, at the item's left edge (x=8), top+9 |
| Focused | as its state + focus ring (radius 9) | | | |

- Count badge (Optimizar, staged changes): height 18, min-width 18, padding-x 5, radius 9, fill accent.subtle, number in `FontCaption` accent.text, centered; the badge is vertically centered in the item.
- Dot badge (Game Boost active): 6 px circle, accent.text, its center 13 px from the item's right edge.
- No other badges, no footer hairline, no admin indicator, no status text.

### 5.3 Page header and icon button

- Title: `FontTitle`, text.primary, at (column left, 24). Subtitle: `FontBody`, text.secondary, at (column left, 54), one line with ellipsis.
- Right slot (right-aligned to the column, y=32): the search field (Optimizar) or one icon button (Inicio: "Más opciones", glyph E712; Limpieza: "Analizar de nuevo", glyph E72C). Nothing else lives in the header. (The "Más opciones" of Historial sits on the first row of its Cambios tab, see 7.7.)
- When the body is scrolled (offset > 0) draw a 1 px border.subtle line across the content area at y=95. On pages with tabs the tab baseline already does this.
- **Icon button**: 32 x 32 (S: 28 x 28), radius 6, glyph 16 px centered, text.secondary. Hover: overlay.hover fill, glyph text.primary. Pressed: overlay.press. Disabled: glyph text.disabled. Focus ring. Always has a tooltip.

### 5.4 Buttons and links

| Size | Height | Padding-x | Used for |
|---|---|---|---|
| S | 28 | 10 | Inside rows, section headers, banner, activity bar |
| M | 32 | 14 | Default: intro lines, page bar, dialogs |
| L | 40 | 20 | The one button of the hero, state card and summary strip |

Radius 6. Width = measured label + 2 x padding, minimum 64 (88 in dialogs). Text buttons carry no icon. A busy button shows a 16 px spinner 8 px before its label and is disabled.

| Variant | Default | Hover | Pressed | Disabled | Label font |
|---|---|---|---|---|---|
| Primary | fill accent, label white | fill accent.hover | fill accent.pressed | no fill, 1 px border.subtle, label text.disabled | `FontLabel` |
| Secondary | fill bg.raised, 1 px border.default, label text.primary | fill fill.hover, border.strong | fill fill.pressed, border.strong | no fill, 1 px border.subtle, label text.disabled | `FontBody` |
| Ghost | no fill, no outline, label text.secondary | overlay.hover, label text.primary | overlay.press, label text.primary | label text.disabled | `FontBody` |
| Danger | as Secondary but label danger | fill bg.raised + danger A=36, outline danger A=102 | fill bg.raised + danger A=46, outline danger A=102 | as Secondary disabled | `FontBody` |
| Danger solid | fill danger.solid, label white | fill `#D63A3F` | fill `#B8272C` | as Primary disabled | `FontLabel` |

All variants: focus ring per 5.1.

Usage (one answer each)

- **Primary**: at most one visible at a time. It is the hero / state card / summary strip button, "Aplicar recomendados" while nothing is staged, "Revisar y aplicar" in the page bar, "Aplicar cambio" in Office, and the action of standard dialogs. When the page bar is showing, any other primary on the page drops to Secondary.
- **Secondary**: every other button with a border: "Cancelar", "Desactivar" (Game Boost active), "Seleccionar sugeridas", "Desactivar sugeridos", "Reintentar", "Ver en Optimizar", banner and activity bar actions.
- **Ghost**: low-weight actions next to something stronger: "Descartar", "Revertir" (row), "Más tarde", "Copiar registro", "Abrir carpeta".
- **Danger**: entry points of one-way or sweeping actions: "Revertir todo", "Desinstalar Office", "Quitar {n} apps" in the page bar.
- **Danger solid**: only the action button of danger dialogs (D3 to D8). Red fill means "this click does it".
- **Link**: text-only action inside a block ("Ver ajustes", "Usar sugerencias", "Aplicar de nuevo", "Ver detalles", "Reintentar", "Copiar pasos", "y {n} más", toast "Deshacer"). `FontBody` (toast: `FontLabel`), accent.text, no padding. Hover: underline. Pressed: underline, text.primary. Disabled: text.disabled. Focus ring radius 4. Click rectangle 32 px high.

### 5.5 Switch

36 x 20, radius 10 (pill). Click rectangle 48 x 32.

| State | Track | Knob (center x, diameter, color) |
|---|---|---|
| Off | no fill, 1 px border.control | 10, 12 px, text.secondary |
| On | fill accent, no outline | 26, 14 px, white |
| Staged to on | fill accent.staged (A=77), 1 px accent.text outline | 26, 14 px, white |
| Staged to off | no fill, 1 px accent.text outline | 10, 12 px, accent.text |
| Hover | Off: outline text.tertiary, knob text.primary. On: fill accent.hover. Staged: unchanged plus knob text.primary / white | |
| Pressed | Off: overlay.press fill. On: accent.pressed | |
| Disabled off | 1 px border.strong | 10, 12 px, text.disabled |
| Disabled on | fill `#33326C` (accent 40% over surface) | 26, 14 px, text.tertiary |
| Focused | focus ring, radius 13 | |

- The staged look shows the **target** position with an outlined, translucent track, so it can never be confused with a real "on". A staged row also carries the row marker and an accent note (5.11).
- Transition between any two states: 120 ms ease-out. Interpolate knob x, knob diameter, knob color, fill alpha and outline color.
- The switch slot (36 x 20, right-aligned in the row's control slot) can hold instead: a check mark for a native setting (glyph E73E 16 px, text.tertiary, tooltip "Ya estaba así en tu Windows"); a lock for protected items (glyph E72E 16 px, text.tertiary, tooltip "Protegido"); a 16 px spinner while that row is being processed; or nothing (unavailable).

### 5.6 Checkbox

16 x 16, radius 4. Click rectangle: the whole row where it lives in a list; otherwise box + label, 32 px high.

| State | Box | Mark |
|---|---|---|
| Unchecked | no fill, 1 px border.control | none |
| Checked | fill accent | white polyline (4.2,8.4) (7,11.2) (12,5.4), 1.6 px, round caps and joins |
| Hover | Unchecked: outline text.secondary. Checked: fill accent.hover | |
| Pressed | Unchecked: overlay.press fill. Checked: accent.pressed | |
| Disabled unchecked | 1 px border.strong | none |
| Disabled checked | fill border.strong (`#42424C`) | text.tertiary |
| Focused | focus ring, radius 7 | |

No animation. Label 8 px to the right: `FontRow` text.primary. Optional helper line under the label: `FontCaption` text.tertiary. (A mixed state is not needed: ux-spec has no "select all" checkbox.)

### 5.7 Radio card (Office levels)

- **Radio**: 16 px circle. Unselected: 1 px border.control. Selected: fill accent with a 6 px white dot. Hover: outline text.secondary / fill accent.hover. Disabled: border.strong / fill border.strong with text.tertiary dot.
- **Card**: column width, min-height 64, radius 10, padding 16. Radio at (16, 16). Label `FontRow` text.primary at x=44, y=14. Line `FontBody` text.secondary at x=44, y=36, wraps; each extra line adds 16 px. Tags right-aligned on the label line (y=13), 6 px apart, 16 px from the right edge. Cards stack 8 px apart.

| State | Fill | Outline |
|---|---|---|
| Default | bg.surface | 1 px border.default |
| Hover | bg.surface | 1 px border.strong |
| Selected | bg.surface + accent.tint | 1 px accent.border |
| Disabled | bg.surface, texts text.tertiary | 1 px border.subtle |
| Focused | focus ring around the card, radius 13 | |

The whole card is the click target. "Selected" (radio filled, tinted card) is the user's choice; "current" is marked only by the accent tag "Actual". When they differ, "Aplicar cambio" (primary M, right-aligned, 16 px below the last card) is enabled.

### 5.8 Segmented control — tab variant (level tabs, page tabs)

Used for: Optimizar levels; Arranque, Apps and Historial page tabs. Same data and keyboard model as 5.9 (segments, optional count, Left/Right), different look.

- Strip height 36: label box 34 high, then a 2 px underline row. A 1 px border.subtle baseline spans the column at the strip's last pixel row.
- Segment: label `FontLabel`; optional count `FontCaption` text.tertiary 6 px after the label ("17/19", "12"); 24 px between segments; first segment starts at the column's left edge. No boxes, no fills.

| State | Label | Underline |
|---|---|---|
| Default | text.tertiary | none |
| Hover | text.secondary | none |
| Pressed | text.primary | none |
| Selected | text.primary | 2 px, accent, radius 1, as wide as label + count, drawn over the baseline |
| Dimmed (Optimizar while a search query is active) | text.disabled, count hidden, not clickable | none |
| Focused | focus ring around the label box, radius 4 | |

The underline slides to the new segment in 120 ms (x and width). Content switches instantly.

### 5.9 Segmented control — boxed variant (choose a value)

Used for: Cerrar / Limitar / Ignorar, Automático / Manual, the log filter.

- Height 26, radius 6, fill bg.canvas, 1 px border.default, 2 px inner padding. Click rectangle 32 px high.
- Segments have equal width = widest label + 24 (minimum 56): 60 for Cerrar/Limitar/Ignorar (control 184 wide), 84 for Automático/Manual (control 172 wide). Label `FontCaption`, centered. Optional count in text.tertiary after the label.
- Thumb (selected segment): height 22, radius 4.

| State | Thumb fill | Label |
|---|---|---|
| Unselected | none | text.tertiary |
| Unselected hover | overlay.hover | text.primary |
| Unselected pressed | overlay.press | text.primary |
| Selected, neutral segment (Ignorar, Automático, Todo, Avisos y errores) | fill.pressed `#2D2D34` | text.primary |
| Selected, action segment (Cerrar, Limitar, Manual) | accent.thumb (A=61) | text.primary |
| Disabled | selected thumb border.subtle fill | text.disabled |
| Focused | focus ring around the whole control, radius 9 | |

An accent thumb therefore marks every row where TweakLedger will do something; a column of gray thumbs means "nothing happens here". The thumb slides in 120 ms.

### 5.10 Tag and note

Both are text only (no icons, no caps), `FontCaption`.

- **Tag**: height 20, radius 4, padding-x 7, no outline.
- **Note**: plain text, no fill, vertically centered in the row.

| Role | Tag fill / text | Note text |
|---|---|---|
| Neutral | overlay.hover (white A=15) / text.secondary | text.tertiary |
| Accent | accent.subtle / accent.text | accent.text |
| Warning | warning A=36 / warning | warning |
| Danger | danger A=36 / danger | danger |
| Success (note only) | n/a | success |

Assignment of every label in ux-spec 9.5

| Label | Component, role |
|---|---|
| Riesgo medio · Riesgo alto | Tag warning · Tag danger |
| Requiere reinicio · Se activa al reiniciar | Tag neutral |
| Recomendado · Opcional · Experimental (search results) | Tag neutral |
| Actual · Reversible | Tag accent · Tag neutral |
| BIOS · Driver · Hardware · Router | Tag neutral |
| Ya no está activo | Tag warning |
| Se activará · Se revertirá · Se completará | Note accent (with the row marker) |
| Ya estaba así · Sin verificar · No disponible · Vacío · Omitido · Sin cambios · Cerrada · Limitada · En ejecución · Detenido · Calculando… · Aplicando… · Revirtiendo… | Note neutral |
| Se desactivó · Parcial | Note warning |
| No se pudo cerrar · No se pudo limitar | Note danger |
| Liberado {tamaño} | Note success |
| Crítico · Importante | Not a tag: a word inside the title line (5.12, row 9) |

At most two per row, right-aligned before the control slot, 6 px apart, priority as in ux-spec 2.4. "Riesgo bajo" and every other default state render nothing.

### 5.11 Container and expandable row

**Container** (every list and card): fill bg.surface, 1 px border.default, radius 10. Rows are separated by 1 px border.subtle lines that run edge to edge inside the outline. Row backgrounds (hover, pressed) are clipped to the container's rounded shape. A container never has a title bar, a header row or a column header.

**Row, two lines (56 px)** — measured from the container's inner edges:

```
|16|[cb 16]|12| Title (FontRow, y=10, box 18)        |>=16| tags/notes |16| control |12|chev 12|16|
              | Second line (FontBody, y=30, box 16) |
```

- Leading checkbox only in Limpieza and Apps (box at x=16, y=20; text starts at x=44). Otherwise text starts at x=16.
- Title: text.primary, never truncated by design. Second line: text.secondary, one line, ellipsis: the expanded row shows it whole. A row that cannot be expanded grows by one text line instead and writes it in two.
- From the right: 16 padding, chevron slot 12 (glyph E70D collapsed, E70E expanded, 12 px, text.tertiary), 12 gap, control slot (right-aligned: switch 36, boxed segmented 172 or 184, S button, or a size figure 96 wide), 16 gap, then tags and notes.
- Rows that cannot expand leave the chevron slot empty so controls stay in one column.
- If the text block would get narrower than 200 px, drop tags (lowest priority first), never the control.

**Row, one line (40 px)**: title vertically centered; optional meta in `FontCaption` text.tertiary 10 px after the title.

| State | Look |
|---|---|
| Default | no fill (bg.surface shows through) |
| Hover | fill bg.raised on the row's first 56 px; chevron text.secondary |
| Pressed | fill fill.hover |
| Focused (keyboard) | 2 px accent.text ring inside the row, inset 2, radius 6 |
| Expanded | chevron up; detail block below; no fill change |
| Staged (Optimizar) | 3 x 20 pill, radius 1.5, accent, at the row's left inner edge, vertically centered in the first 56 px; note in accent role; switch in a staged look |
| Busy | spinner in the control slot, neutral note ("Aplicando…") |
| Failed | the second line is replaced by the error line in danger (`FontBody`), followed 12 px later by the link "Reintentar" |
| Unavailable / protected | title and second line text.tertiary; control slot holds a lock or nothing; no hover |

**Expanded detail** (inline, one open row per list, instant): starts at y=58, aligned with the title's left edge, max width 640, 16 px bottom padding. Elements, 8 px apart, each optional:

| Element | Style |
|---|---|
| Heading + paragraph ("Qué hace") | Heading `FontCaption` text.tertiary; paragraph 4 px below, `FontBody` text.secondary, wraps |
| Facts line | `FontCaption` text.tertiary, parts joined with " · "; "Riesgo medio" in warning, "Riesgo alto" in danger |
| State sentence, dates | `FontBody` text.secondary |
| Key-value lines (Origen, Comando, service name, path) | Key `FontCaption` text.tertiary in a 72 px column; value `FontMono` text.secondary, wraps |
| Well (saved original values) | fill bg.canvas, 1 px border.subtle, radius 6, padding 8 x 12; `FontMono`, 16 px lines; keys text.tertiary, values text.secondary |
| Numbered steps (manual findings) | Numeral `FontBody` text.tertiary in a 20 px column; text `FontBody` text.secondary, wraps; 6 px between steps |
| Links | 5.4 link style, 16 px apart |

### 5.12 Row variants

| # | Row | Height | Leading | Text | Control slot | Tags / notes |
|---|---|---|---|---|---|---|
| 1 | Tweak (Optimizar) | 56 | none | title, benefit line | switch, or check mark / spinner / nothing (5.5) | up to 2 |
| 2 | Startup program (Arranque) | 56 | none | name, advice line | switch (instant); lock glyph when protected | none |
| 3 | Service (Arranque) | 56 | none | display name, advice line (the Office Click-to-Run row has no control and its second line is a link) | boxed segmented Automático / Manual (172) | note "En ejecución" or "Detenido" |
| 4 | Open app (Game Boost) | 56 | none | app name; "{n} procesos · {memoria}" with the memory part in text.primary from 1 GB up | boxed segmented Cerrar / Limitar / Ignorar (184); while Game Boost is active the control is replaced by a result note | none |
| 5 | Cleanup target (Limpieza) | 56 | checkbox | name, one line | size, `FontRow` text.primary, right-aligned in 96 px; or a note (Calculando…, Vacío, Liberado, Omitido) | none |
| 6 | App (Apps) | 56 | checkbox | app name, one line | size when known, as row 5 | none |
| 7 | Change (Historial) | 56 | none | short title; "{hora o fecha} · {n} valores guardados" | ghost S button "Revertir" | Se activa al reiniciar, Ya no está activo |
| 8 | Next step (Inicio) | 40 | none | title; the fact in `FontBody` text.secondary right-aligned before the chevron | chevron slot holds E76C (points right); whole row is a link, does not expand | none |
| 9 | Manual item (Inicio) | 56 | none | title line = severity word in `FontRow` ("Crítico" danger, "Importante" warning) + " · " in text.tertiary + title; then one line | none | place tag (BIOS, Driver, Hardware, Router) |
| 10 | Advice (Inicio, Consejos) | 56 | none | title, one line | none, no chevron | none |
| 11 | Passed check (Inicio) | 40 | glyph E73E 16 px, success, at x=16; text at x=44 | title only | none, no chevron | none |
| 12 | Read-only item (protected lists, saved rules) | 40 | none | title in text.tertiary; optional meta | none (saved rules: boxed segmented + ghost S "Olvidar") | none |
| 13 | Dialog list item | 28 | none | `FontBody` text.primary, padding-x 12 | none | optional tag at the right |

### 5.13 Section header

Height 32, on the page background, directly above its container; 20 px above it when it follows another block.

- Label: `FontLabel`, text.secondary, at the column's left edge, vertically centered. Sentence case.
- Optional count right after the label (8 px gap): `FontCaption`, text.tertiary.
- Optional right side, right-aligned to the column: a counter in `FontCaption` text.tertiary ("2 de 3 activos", "TweakLedger no puede hacerlo por ti"), or a link, or one S button, or one S icon button (refresh). Never more than a link plus an icon button.
- Not collapsible, not clickable, no line under it.

### 5.14 Disclosure line

A one-line toggle that reveals a hidden group ("{n} ajustes no disponibles en este equipo", "Consejos ({n})", "Tu equipo", protected lists, small processes).

- Height 36, column width. Chevron 12 px at the column's left edge (E76C collapsed, E70D expanded), text.tertiary. Label `FontRow`, text.secondary, 8 px after the chevron (x = left + 20). The count is part of the label.
- Hover: label and chevron text.primary. Pressed: same. Focus ring around chevron + label, radius 6.
- Expanded: its content (a container with rows, or the key-value grid) appears 4 px below, instantly; the next block follows 12 px after it.
- Placement: 16 px below the last container of the page; consecutive disclosure lines stack with no gap.

### 5.15 Intro line and footnote

- **Intro line**: a 32 px row under the tabs or the header. One sentence, `FontBody`, text.secondary, vertically centered; wraps to two lines (row becomes 48) only at the minimum width. It may hold one right-aligned control (an M button or a link). 4 px to the next block.
- **Footnote**: `FontCaption`, text.tertiary, wraps, 16 px below the last block of the page.

### 5.16 Hero (Inicio)

Container (5.11), min-height 184, padding 24. Three columns: score, text, actions. Coordinates from the container's top-left corner.

| Part | Spec |
|---|---|
| Score ring | Box 96 x 96 at (36, 24). Stroke 6 px: track = full circle in border.default; value = arc in accent, round caps, starting at 12 o'clock (-90°), clockwise, sweep = 360 x (active / available). No gradient, no glow, no tick marks. |
| Numeral | The count of active tweaks, `FontHero`, centered horizontally in the ring, box top at ring top + 19 |
| "de {y}" | `FontCaption` text.tertiary, centered, box top at ring top + 58 |
| Label | "ajustes recomendados activos", `FontCaption` text.tertiary, centered in a 120 px wide box at (24, 128), two lines |
| Headline | `FontTitle` text.primary at x=176; up to 2 lines |
| Supporting line | 4 px below, `FontBody` text.secondary, up to 2 lines |
| "Lo más importante: …" | 10 px below, `FontBody`, the whole paragraph in text.tertiary (one color, so it can wrap with plain `WordBreak`); up to 2 lines |
| Text block | Vertically centered in the container; width = what the actions leave, minus 24 |
| Actions | Right-aligned 24 px from the edge, vertically centered: optional link, 16 px, then one L button |

| Look | When (ux-spec 3.3) | Differences |
|---|---|---|
| Idle | states 3, 4, 5 | As above. Button: primary L. |
| Busy | states 0, 2 | The value arc is replaced by a 90° accent.text arc rotating on the track (5.22). State 0: numeral and "de {y}" are replaced by one skeleton bar 40 x 12, radius 4. Button disabled. |
| Active | state 1 (Game Boost on) | Container: accent.tint over bg.surface, outline accent.border. Button: secondary L (the active state must not look like a call to action). |

The ring shows the pair, not a grade: never print a percentage, never recolor it by threshold.

### 5.17 State card (Game Boost)

Container, height 104 (grows 16 px per extra summary line), padding 24.

| Part | Spec |
|---|---|
| State icon | Circle 40 x 40 at (24, 32). Idle: 1 px border.control outline, glyph E7FC 16 px text.secondary. Busy: 2 px ring in border.default with a rotating 90° accent.text arc, no glyph. Active: fill accent, glyph white. |
| Headline | `FontTitle` text.primary at (80, 24) |
| Summary line | `FontBody` text.secondary at (80, 56), wraps; a trailing link ("Ver detalles") follows the text |
| Button | Right-aligned 24 px from the edge, vertically centered. Idle: primary L "Activar Game Boost". Busy: the same button disabled with a spinner. Active: secondary L "Desactivar", preceded by the link "Aplicar de nuevo" (16 px gap). |
| Active look | accent.tint over bg.surface, outline accent.border |
| Line under the card (active only) | `FontCaption` text.tertiary, 8 px below, wraps |

### 5.18 Summary strip (Limpieza) and inline card

Container, height 104, padding 24. **Pinned**: it stays under the header while the list scrolls (this is the "sticky selection" of ux-spec 1.3 for Limpieza; the page has no bottom bar).

| Part | Spec |
|---|---|
| Big text, a size | Number and unit in `FontHero` text.primary at (24, 18); the words after it ("para liberar", "liberados") in `FontTitle` text.tertiary, same baseline, 6 px after |
| Big text, a sentence | `FontTitle` text.primary at (24, 26). While scanning or cleaning, a 16 px spinner precedes it (8 px gap). |
| Caption | `FontBody` text.secondary at (24, 64). When there is no caption the big text is vertically centered. |
| Button | L, right-aligned 24 px from the edge, vertically centered. Primary for "Limpiar {tamaño}" and "Ejecutar mantenimiento"; secondary for "Analizar de nuevo" and "Reintentar". |

**Inline card** (the hibernation cross-link; also the one-way Office action): a container 56 px high, padding-x 16, text `FontBody` text.secondary vertically centered, in two lines when it does not fit in one (Office: label `FontRow` + line `FontBody`, as a two-line row), one button right-aligned 12 px from the edge (secondary S "Ver en Optimizar"; danger M "Desinstalar Office").

### 5.19 Key-value grid ("Tu equipo")

Replaces the six hardware cards. A container with two equal columns; one cell is the app's only "stat tile".

- Cell: 52 px high, padding-x 16. Label `FontCaption` text.tertiary at y=9. Value `FontRow` text.primary at y=26, one line, ellipsis + tooltip.
- 1 px border.subtle between rows and between the two columns. No icons, no fills per cell.
- Items in order, left to right then down: Procesador, Tarjeta gráfica, Memoria, Monitores, Red, Discos, Windows, Plan de energía, Fortnite, Valorant. Missing data: omit the cell.

### 5.20 Page bar (pending changes, selection)

- **Region**: 76 px high (12 + 52 + 12), fill bg.canvas, docked directly under the body. The list's viewport ends above it; nothing scrolls behind it.
- **Bar**: column width, 52 high, radius 10, fill bg.raised, 1 px border.strong, shadow (2.5).
- Left (16 px padding): main text `FontRow` text.primary ("3 cambios pendientes", "4 apps seleccionadas"); then, 8 px after, detail in `FontCaption` text.tertiary (" · 2 por activar · 1 por revertir").
- Right (10 px padding), M buttons 4 px apart: Optimizar = ghost "Descartar" + primary "Revisar y aplicar". Apps = danger "Quitar {n} apps".
- While a task runs the buttons are disabled.
- The region appears and disappears instantly; the bar itself fades in while rising 8 px (120 ms).

### 5.21 Banner

Sits under the header, above tabs and body, and pushes them down by its height + 12.

- Column width, min-height 44, radius 10, padding-x 14. Glyph 16 px at x=14; text `FontBody` text.primary at x=40, wraps to two lines (height 60); one secondary S button right-aligned 8 px from the edge. No close button.

| Role | Fill | Outline | Glyph |
|---|---|---|---|
| Warning (not elevated, every page) | warning A=26 over the canvas (`#272118`) | warning A=77 | EA18, warning |
| Neutral (restart pending, Inicio) | bg.raised | 1 px border.strong | E777, text.secondary |

### 5.22 Activity bar, progress line, spinner

- **Bar**: 44 px high, spans the whole content area (sidebar edge to window edge), docked at the bottom, visible only while a task runs or reports. Fill bg.raised. Content is aligned to the column: status glyph 16 px at the column's left edge; text `FontBody` text.primary 8 px after it, one line or, if it does not fit, two; right-aligned to the column: up to two S buttons (first secondary, second ghost) and, in the result state only, an S icon button with glyph E711 12 px ("Cerrar").
- **Line**: the bar's top edge is a 2 px line across its full width.

| Look | Glyph | Top line |
|---|---|---|
| Running, determinate | spinner | border.strong track; accent from the left up to i/N. It jumps per step, no tween. |
| Running, indeterminate | spinner | border.strong track; a segment 30% wide (min 120 px) with soft ends (linear gradient accent A=0, accent.text, accent A=0) travels left to right in 1100 ms, linear, looping |
| Result: success | E930, success | full width, success |
| Result: warning | E7BA, warning | full width, warning |
| Result: danger | EA39, danger | full width, danger |

The bar's fill and text never change color: the glyph and the line carry the result. It appears and disappears instantly.

- **Spinner**: a ring track in border.default plus a 90° arc in accent.text with round caps, rotating clockwise, one turn per 900 ms, linear. Sizes: 16 px box with 2 px stroke (rows, buttons, activity bar, summary strip); 40 px with 2 px stroke (state card); 96 px with 6 px stroke (hero ring). It is the only looping animation besides the indeterminate line.

### 5.23 Toast

One at a time; a new one replaces the current one.

- Height 40, radius 10, fill bg.raised, 1 px border.strong, shadow. Padding-x 16. Text `FontBody` text.primary, one line; a text that does not fit takes two and the toast grows by one line. Optional action: a link in `FontLabel` accent.text 16 px after the text. No icon, no close button.
- Width = content, min 200, max 520.
- Position: centered on the column, 16 px above the bottom edge of the body (so it sits above the page bar and the activity bar when they are visible).
- 4 s (6 s with an action); the timer pauses while the pointer is over it. Never used for errors.

### 5.24 Dialog

- **Scrim**: black A=153 over the whole client area, sidebar included.
- **Card**: width 520 (24 px minimum margin to the window), radius 12, fill bg.raised, 1 px border.strong, shadow with A=90 / 50 / 22. Padding 24. Centered horizontally; vertical center 16 px above the client center. No close button, no icon, no own title bar.

| Part (top to bottom) | Spec | Gap above |
|---|---|---|
| Title | `FontTitle` text.primary, up to 2 lines | — |
| Body | `FontRow` text.secondary, wraps | 8 |
| List box (optional) | fill bg.canvas, 1 px border.subtle, radius 6, vertical padding 6. Group heading: 28 px row, `FontLabel` text.secondary, padding-x 12. Items: row 13 of 5.12, indented 12 more. "y {n} más": a link row. Max height 232, then it scrolls inside with the thin scrollbar. | 16 |
| Notices (optional) | One per line: a 4 px dot in text.tertiary (or glyph E7BA 12 px in warning for a warning notice), text `FontBody` text.secondary 14 px in, wraps; 6 px between notices | 12 |
| Checkbox (optional) | 5.6 with label `FontRow` text.primary and helper `FontCaption` text.tertiary | 16 |
| Buttons | M, right-aligned, 8 px apart: "Cancelar" (secondary), then the action | 24 |

| Variant | Action button | Initial focus | Enter |
|---|---|---|---|
| Standard (D1, D2b, D9) | Primary | on the action | triggers it |
| Danger (D3 to D8, D2a) | Danger solid | on "Cancelar" | does nothing on the action |
| Informative (D10, D11, D12) | Secondary "Cerrar" / "Entendido"; extra actions are ghost buttons to its left | on the secondary | triggers it |

Details dialog (D12) list items are 44 px rows: status glyph 16 px (E930 success, E7BA warning, EA39 danger, E946 info) at x=12, short title `FontBody` text.primary at x=36, reason `FontCaption` text.tertiary under it.

### 5.25 Overflow menu

Opens 4 px under the "Más opciones" icon button, right-aligned to it. It never leaves the window, and a button that is not at the right edge of its page (a game card, 5.31) keeps its menu inside the page column: the menu slides right until its left edge meets the column's, instead of covering the sidebar.

- Min-width 220, radius 10, fill bg.raised, 1 px border.strong, shadow, padding 4.
- Item: height 32, radius 6, padding-x 12, `FontBody` text.primary, left-aligned. Hover or keyboard highlight: overlay.hover. Pressed: overlay.press. Disabled: text.disabled. Plain text only: no icons, no shortcuts. Only a menu that chooses one of several (the language) marks the current one, with a check mark (E73E) at its right.
- Appears instantly; closes on click outside, Esc, or after a choice.

### 5.26 Tooltip

Fill fill.hover, 1 px border.strong, radius 6, padding 6 x 10, `FontBody` text.primary, max width 280 (wraps). 500 ms delay, 6 px below the anchor (above if there is no room), shown and hidden instantly, no arrow.

### 5.27 Skeleton, empty and error states

- **Skeleton row**: a 56 px row inside the real container with three bars in fill.hover, radius 4: 180 x 10 at (16, 14), 320 x 8 at (16, 34), and 36 x 20 with radius 10 in the control slot. Static: no shimmer, no pulse. Row count as ux-spec says (6 in Optimizar, 4 in Game Boost, 5 elsewhere).
- **Empty state**: a container 200 px high (or as tall as the free viewport when the page has nothing else). Centered stack: glyph 24 px in text.tertiary (the page's nav glyph; E756 for the log; E721 for "no results"), 12 px, the sentence in `FontBody` text.secondary, centered, max width 380, up to 2 lines, then 16 px and an optional secondary M button ("Borrar búsqueda").
- **Error state**: same layout; glyph E7BA 24 px in warning; sentence in text.primary; one secondary M button ("Reintentar", "Abrir carpeta").

### 5.28 Search field

Width 240 (200 at the minimum window), height 32, radius 6, fill bg.surface, 1 px border.default. Glyph E721 16 px, text.tertiary, at x=10. Text starts at x=34: placeholder `FontBody` text.tertiary; value `FontBody` text.primary; caret text.primary; selection = `Selection`. A clear button (glyph E711 12 px, text.tertiary, 24 x 24 click area, 6 px from the right) appears only when there is text.

| State | Outline |
|---|---|
| Default | border.default |
| Hover | border.strong |
| Focused | accent.text (no ring) |
| Disabled | border.subtle, glyph and text text.disabled |

### 5.29 Scrollbar

Custom, thin, never the system one. Thumb 6 px wide, radius 3, 3 px from the right edge of what it scrolls, minimum length 32. Color: white A=36; hover A=61; dragging A=87. No track, no arrows. Visible only when content overflows; it does not auto-hide. Clicking the lane above or below the thumb pages. The lane (12 px wide click area) overlays padding, so content width never changes when it appears. Mouse wheel: 112 px per notch, instant.

### 5.30 Log view (Historial › Registro técnico)

- Above it, one 32 px row: the boxed segmented filter "Todo | Avisos y errores" at the left; ghost S buttons "Copiar registro" and "Abrir carpeta" at the right.
- The log is a container with fill bg.base (darker than the page, so it reads as a well), 1 px border.default, radius 10, filling the rest of the page (minimum 240 px), vertical padding 8, with its own thin scrollbar.
- Day header: 28 px row, `FontCaption` text.tertiary, x=16 ("Hoy", "Ayer", a date).
- Entry: 22 px line. Time `FontMono` text.tertiary at x=16 ("HH:mm:ss"). Level slot 12 px at x=84: empty for information, glyph E7BA in warning, glyph EA39 in danger. Message `FontMono` text.secondary at x=104 (text.primary for errors); long messages wrap with a hanging indent at x=104.
- No hover fill, no zebra stripes, no selection highlight per row.

### 5.31 Game card and game view (Juegos, added in 3.3)

**Grid.** Cards fill the page column. Columns: as many as fit with a cover at least 160 wide and a 20 px gap; the covers then stretch to share the line evenly. 24 px between lines of cards.

**Card**, top to bottom:

- **Cover**: portrait 3:4 (height = width x 4/3), radius 10, 1 px border.default. The image is a file already on disk, scaled to cover the card and cropped evenly. A game without a poster shows its program icon, at most half the card's width and never enlarged, over a vertical gradient of bg.surface tinted with the icon's average color (42 % at the top, 12 % at the bottom). A game with no image at all: bg.surface with the Juegos nav glyph, up to 40 px, text.disabled. While the image is being read: a static skeleton block (5.27). TweakLedger ships no game art and downloads none.
- 8 px, then a 28 px **title line**: the game's name in `FontRow` text.primary, ellipsized; at its right, the "Más opciones" icon button (S, glyph E712 16 px).
- An 18 px **caption** in `FontCaption` text.tertiary: "{n} de {m} activos", "Sin ajustes disponibles" or "No instalado". With pending changes: "{n} cambios pendientes" in accent.text.

| State | Cover |
|---|---|
| Hover | white A=30 veil, outline text.tertiary |
| Pressed | white A=14 veil, outline text.tertiary |
| Keyboard focus | focus ring around the cover |

The veil is white, not overlay.hover: on bright art the usual 6 % overlay is invisible. The whole card (cover, title and caption) opens the game. The icon button and a right-click on the card open the overflow menu (5.25); a right-click menu is born at the pointer. Arrow keys move between cards, and up and down jump a whole line of cards.

**Game view.** A 32 px line with the link "‹ Todos los juegos" (accent.text); 4 px; then a header container, padding 16: the cover as a 72 x 96 thumbnail (radius 6, 1 px border.default), the name in `FontTitle`, the install folder in `FontBody` text.tertiary, the status ("{n} de {m} ajustes activos") in `FontBody` text.secondary, and the "Más opciones" icon button (M) at the top right. Below it, the sections "En el juego", "En el driver de NVIDIA" and "En Windows" (5.13) with ordinary rows (5.11).

**Read-only table** (what the game has now; the driver's profile): a container whose first line is a 32 px header in `FontCaption` text.tertiary, followed by rows separated by hairlines, padding-x 16; a row is 32 px and grows when a cell wraps. Cells are `FontBody`: first column text.secondary, the others text.primary; a last-column cell that only says nothing needs changing ("Ya está así", "Configuración global") is text.tertiary. An optional last line in `FontCaption` text.tertiary says where the values were read from. The table sits 8 px under the row it explains, closer than two unrelated blocks (20 px), so the two read as one.

---

## 6. Icon map

Font: **Segoe MDL2 Assets** (`C:\Windows\Fonts\segmdl2.ttf`, version 1.79 on Windows 10, 1,726 mapped codepoints). Every codepoint below was checked against that version with `GlyphTypeface.CharacterToGlyphMap.ContainsKey(...)` (all return True) and then rendered with GDI+ and inspected, so the "draws" column is what the glyph really looks like in it. Do not use a codepoint that is not in this table without repeating both checks: names found online do not always match this font version (for example U+EB95 is not an info icon in it).

| Use | Draws | Codepoint | Size (px) |
|---|---|---|---|
| Nav: Inicio | House outline | U+E80F | 16 |
| Nav: Game Boost; state card icon; empty state | Game controller | U+E7FC | 16 (24 empty state) |
| Nav: Optimizar | Three horizontal sliders | U+E9E9 | 16 |
| Nav: Limpieza | Broom | U+EA99 | 16 |
| Nav: Arranque; empty state | Power symbol | U+E7E8 | 16 (24) |
| Nav: Apps; empty state | 2 x 2 grid of squares | U+F0E2 | 16 (24) |
| Nav: Historial; empty state | Clock with a counter-clockwise arrow | U+E81C | 16 (24) |
| "Más opciones" | Three dots | U+E712 | 16 |
| "Analizar de nuevo", "Actualizar lista" | Clockwise circular arrow | U+E72C | 16 |
| Search field; "no results" empty state | Magnifier | U+E721 | 16 (24) |
| Clear search; close activity bar | Thin X | U+E711 | 12 |
| Row chevron (collapsed); disclosure line (expanded) | Chevron down | U+E70D | 12 |
| Row chevron (expanded) | Chevron up | U+E70E | 12 |
| Disclosure line (collapsed); next-step row | Chevron right | U+E76C | 12 |
| Native setting ("Ya estaba así"); passed check | Check mark | U+E73E | 16 |
| Protected item | Padlock | U+E72E | 16 |
| Result: success | Circle with a check | U+E930 | 16 |
| Result or notice: warning; error state | Triangle with "!" | U+E7BA | 16 (12 in notices and log, 24 in error states) |
| Result: failure | Circle with an X | U+EA39 | 16 (12 in log) |
| Details dialog: information | Circle with "i" | U+E946 | 16 |
| Restart pending (sidebar pill, banner) | Counter-clockwise circular arrow | U+E777 | 12 (pill), 16 (banner) |
| Not elevated (banner) | Shield outline | U+EA18 | 16 |
| Empty log | Terminal window | U+E756 | 24 |
| Language (sidebar) | Globe | U+E774 | 16 |

That is the whole set: 23 glyphs. Text buttons, tags, toasts, menu items, section headers and the key-value grid have no icons.

Drawn as vectors, not glyphs: brand mark, switch, checkbox mark, radio dot, spinner, score ring, dots and badges, staged marker, nav indicator, list bullets.

How to draw a glyph: `new Font("Segoe MDL2 Assets", S(size), FontStyle.Regular, GraphicsUnit.Pixel)`, `Graphics.DrawString` with `StringFormat.GenericTypographic` at the integer top-left corner of a size x size box, `TextRenderingHint.AntiAliasGridFit`. Never scale a glyph with a transform. Glyph color follows the state tables (default text.tertiary for passive glyphs, text.secondary for icon buttons).

---

## 7. Page layouts

All coordinates are client pixels for the default window (1220 x 800, client 1204 x 761), no banner, no activity bar unless shown. Page list and order follow ux-spec: Inicio · Game Boost · Optimizar · Limpieza · Arranque · Apps · (divider) · Historial. Copy in the wireframes is sample text from ux-spec.

### 7.0 Frame (every page)

```
x=0          208  240                                                              1172   1204
+-------------+---+------------------------------------------------------------------+-----+ y=0
| [//] TweakLedger |  Page title (y=24, 20 px)                      [right slot 32 px] |     |
|             |   |  Subtitle (y=54, 12 px)                              at y=32      |     |
| Inicio      |   +------------------------------------------------------------------+     | y=96
| Game Boost .|   |  [banner 44, only when it applies; pushes the rest down 56]      |     |
| Optimizar  3|   |  [tabs 36 at y=88..123 on tabbed pages; body then starts at 136] |  s  |
| Limpieza    |   |                                                                  |  c  |
| Arranque    |   |  BODY: the only scrolling region.                                |  r  |
| Apps        |   |  Blocks are 932 px wide, x=240..1172.                            |  o  |
| ----------- |   |                                                                  |  l  |
| Historial   |   |                                  [toast, centered, 16 above]     |  l  |
|             |   +------------------------------------------------------------------+     | y=685 *
| [Reinicio   |   |  [page bar 52 at y=697, only Optimizar and Apps]                 |     |
|  pendiente] |   +------------------------------------------------------------------+-----+ y=717 *
| v1.1.0      |  [activity bar 44, full bleed from x=208, only while a task runs or reports] |
+-------------+----------------------------------------------------------------------------+ y=761
  nav items 192 x 34 at x=8, tops 60/96/132/168/204/240, divider y=282, Historial 291
  * with the activity bar hidden, the page bar region is y=685..761; with both, the body ends at y=641.
```

### 7.1 Inicio

```
y=24   Inicio                                                                    [...] 32x32 at x=1140
y=54   El estado de tu PC para jugar Fortnite y Valorant
y=96   +-- hero, 932 x 184 --------------------------------------------------------------------+
       |   .--.     17 ajustes recomendados por aplicar                                        |
       |  ( 2  )    Son reversibles: TweakLedger guarda el valor       Ver ajustes  [ Aplicar   |
       |   de 19    original de cada cambio.                                       recomendados ]|
       |  ajustes   Lo más importante: Monitores a su frecuencia                   L button, 40 |
       | recomend.  máxima · Mouse sin aceleración · y 15 más                                  |
y=280  +---------------------------------------------------------------------------------------+
        ring 96 at x=276,y=120 | text block from x=416 | actions right edge x=1148, centered on y=188
y=300  Siguientes pasos                                                  (section header, 32)
y=332  +---------------------------------------------------------------------------------------+
       | Revisa qué arranca con Windows                  5 programas que conviene desactivar  > | 40
       | Libera espacio en disco                                        12,5 GB recuperables  > | 40
       | Quita apps que no usas                               7 apps preinstaladas sugeridas  > | 40
y=452  +---------------------------------------------------------------------------------------+
y=472  Por hacer a mano                                      TweakLedger no puede hacerlo por ti
y=504  +---------------------------------------------------------------------------------------+
       | Importante · La RAM funciona a 2133 MHz y admite 3600 MHz                   [BIOS]   v | 56
       | Activa el perfil DOCP o XMP en la BIOS. Mejora moderada en los FPS mínimos.            |
       | Importante · La tarjeta de red usa un driver genérico de 2018             [Driver]   v | 56
       | Instala el driver oficial del fabricante y vuelve a aplicar los ajustes de Red.        |
y=616  +---------------------------------------------------------------------------------------+
y=632  > Consejos (5)                                                    (disclosure lines, 36 each)
y=668  > Comprobaciones correctas (6)
y=704  > Tu equipo                         expanded: key-value grid, 2 columns x 5 rows of 52
y=740  (20 px bottom padding; everything fits without scrolling in this state)
```

Hierarchy: the ring and the headline are the only large elements; the primary button is the only accent fill. With the restart banner the body starts 56 px lower and scrolls.

### 7.2 Game Boost

```
y=24   Game Boost
y=54   Prepara el PC antes de jugar y déjalo como estaba al terminar
y=96   +-- state card, 932 x 104 --------------------------------------------------------------+
       |  ( o )   Game Boost está desactivado                                                  |
       |   40     Al activarlo: cerrará 2 apps, limitará 6 y usará          [ Activar Game Boost ]|
       |          el plan de alto rendimiento.                                   L button, 40  |
y=200  +---------------------------------------------------------------------------------------+
        icon circle at x=264,y=128 | headline x=320,y=120 | summary x=320,y=152 | button right x=1148
y=220  Opciones
y=252  +-- 932 x 64, three cells of 310 / 311 / 311, hairlines between --------------------------+
       | [x] Plan de alto rendimiento al jugar | [x] Vaciar la caché DNS     | [ ] Liberar RAM de apps… |
       |     Vuelve a tu plan al desactivar…   |     Ayuda si un juego no…   |     Útil con 16 GB o…    |
y=316  +---------------------------------------------------------------------------------------+
        per cell: checkbox at (16,14), label FontRow at (40,12), helper FontCaption at (40,34)
y=336  Apps abiertas  14                                              Usar sugerencias   [r] 28x28
y=368  +---------------------------------------------------------------------------------------+
       | Google Chrome                                     [ Cerrar | LIMITAR | Ignorar ]     v | 56
       | 18 procesos · 2,40 GB                                                                  |
       | Discord                                           [ Cerrar | Limitar | IGNORAR ]     v | 56
       | 5 procesos · 1,10 GB                                                                   |
       | ... (7 rows visible)                                                                   |
       +---------------------------------------------------------------------------------------+
       > Mostrar 8 procesos pequeños                              (16 below the list; 36 each)
       > 3 reglas guardadas para apps que no están abiertas
       > 20 procesos protegidos que Game Boost nunca toca
       Fortnite, Valorant, Vanguard y Easy Anti-Cheat nunca se tocan.          (footnote, 16 below)
```

Active state: the card gets the accent tint and outline, the icon circle fills with accent, the button becomes secondary "Desactivar" with the link "Aplicar de nuevo" before it, a caption line appears 8 px under the card (the blocks below move down 32), the option checkboxes are disabled, and each row's segmented control is replaced by its result note. The nav item shows the dot.

### 7.3 Optimizar

```
y=24   Optimizar                                                   [ o  Buscar ajuste          ] 240x32
y=54   Ajustes reversibles de Windows, la GPU y la red                               at x=932,y=32
y=88   Recomendados 17/19     Opcionales 2/14     Experimentales 0/8          (tabs, 36)
y=123  ________________________________________________________________________________________
y=136  Los que conviene tener activos en este PC. Todos se pueden revertir.  [Aplicar recomendados]
                                                                    (intro line 32, M button)
y=172  Energía y CPU                                                           2 de 3 activos
y=204  +---------------------------------------------------------------------------------------+
       | Plan de energía para juegos                                               (  o)      v | 56
       | Evita que la CPU aparque núcleos y que los USB entren en ahorro de energía.            |
       |] Menos CPU reservada para segundo plano                    Se activará    ( *o)      v | 56
       | Reserva 10% de CPU para tareas de fondo en lugar de 20%.                               |
       | Relojes del sistema por defecto                           Ya estaba así     v/       v | 56
       | Quita relojes forzados por guías antiguas.                                             |
y=372  +---------------------------------------------------------------------------------------+
y=392  Red                                                                     0 de 3 activos
y=424  +---------------------------------------------------------------------------------------+
       | Red sin agrupar interrupciones                         [Riesgo medio]     (o  )      ^ | 56
       | La tarjeta avisa de cada paquete al instante.                                          |
       |   Qué hace                                                    (detail from y+58,       |
       |   <full description, wraps, max 640 px>                        aligned with the title) |
       |   Riesgo medio · Impacto bajo · No requiere reinicio                                   |
       |   Inactivo.                                                                            |
       +---------------------------------------------------------------------------------------+
       > 2 ajustes no disponibles en este equipo
y=685  ......................................................................... (body ends)
y=697  +-- page bar, 932 x 52 -----------------------------------------------------------------+
       | 3 cambios pendientes  · 2 por activar · 1 por revertir      Descartar  [Revisar y aplicar]|
y=749  +---------------------------------------------------------------------------------------+
```

`]` = staged marker (3 x 20 accent pill). `( *o)` = switch staged to on. `v/` = check mark in the switch slot. While the page bar is visible "Aplicar recomendados" is drawn as a secondary button; when every recommended tweak is active it is hidden. During a search the tabs are dimmed and each row gets its level as a neutral tag.

### 7.4 Limpieza

```
y=24   Limpieza                                                                    [r] 32x32 at x=1140
y=54   Libera espacio sin tocar tus partidas, configuraciones ni archivos
y=96   +-- summary strip, 932 x 104, pinned ---------------------------------------------------+
       |  12,5 GB para liberar                                                                 |
       |  8 categorías seleccionadas                                       [ Limpiar 12,5 GB ]  |
y=200  +---------------------------------------------------------------------------------------+
        figure x=264,y=114 | caption x=264,y=160 | L button right edge x=1148, y=128
       (the scrolling body starts here, y=200, with 20 px top padding)
y=220  Seguro de borrar
y=252  +---------------------------------------------------------------------------------------+
       | [x] Archivos temporales                                             10,20 GB         v | 56
       |     Instaladores, navegadores y apps. Solo los que nadie está usando.                  |
       | [x] Volcados de memoria                                              1,50 GB         v | 56
       | ...                                                                                    |
       +---------------------------------------------------------------------------------------+
       Con precaución                                             (20 above, header 32)
       +---------------------------------------------------------------------------------------+
       | [ ] Papelera de reciclaje                                            2,40 GB         v |
       |     Vacía la papelera de todas las unidades. Es permanente.                            |
       +---------------------------------------------------------------------------------------+
       Mantenimiento del disco
       +---------------------------------------------------------------------------------------+
       | [x] Optimizar las unidades SSD (TRIM)                                                v |
       +---------------------------------------------------------------------------------------+
       +-- inline card, 56 (20 above) ----------------------------------------------------------+
       | ¿Necesitas más espacio? Quitar la hibernación libera unos 12 GB.   [ Ver en Optimizar ] |
       +---------------------------------------------------------------------------------------+
       Prefetch no se limpia: borrarlo empeora los tiempos de carga.           (footnote, 16 below)
```

Sizes form one right-aligned column (right edge 40 px from the container edge). A target that is "Vacío" is a disabled row at the end of its group. No size is ever colored.

### 7.5 Arranque

```
y=24   Arranque
y=54   Elige qué se inicia junto con Windows
y=88   Programas 12     Servicios 15                                           (tabs, 36)
y=123  ________________________________________________________________________________________
y=136  Los cambios se aplican al instante y se notan en el próximo arranque de Windows.  (intro, 32)
y=172  Conviene desactivar                                              [ Desactivar sugeridos ] S
y=204  +---------------------------------------------------------------------------------------+
       | Steam                                                                     (  o)      v | 56
       | Ábrelo solo cuando vayas a jugar.                                                      |
       | ...                                                                                    |
       +---------------------------------------------------------------------------------------+
       Activos                                                    (20 above, header 32)
       +-- rows, switch on ---------------------------------------------------------------------+
       Desactivados
       +-- rows, switch off --------------------------------------------------------------------+
       Protegidos
       +---------------------------------------------------------------------------------------+
       | Riot Vanguard                 (texts in text.tertiary)                     [lock]       | 56
       | Lo necesita Valorant para arrancar.                                                    |
       +---------------------------------------------------------------------------------------+

Tab Servicios: same frame; intro line; one container of service rows:
       | Brave Update Service                              Detenido   [ Automático | MANUAL ]  v | 56
       | Actualizador: en manual se actualizará al abrir el navegador.                          |
       then the disclosure line "{n} servicios protegidos: drivers, audio, seguridad y anti-cheat."
```

### 7.6 Apps

```
y=24   Apps
y=54   Quita apps preinstaladas y decide cuánto trabaja Office de fondo
y=88   Preinstaladas 32     Office                                             (tabs, 36)
y=123  ________________________________________________________________________________________
y=136  Quitar una app no se puede deshacer desde TweakLedger. Puedes instalarla de nuevo desde
       Microsoft Store.                                                        (intro, 32)
y=172  Sugeridas para quitar  7                                         [ Seleccionar sugeridas ] S
y=204  +---------------------------------------------------------------------------------------+
       | [ ] Solitaire Collection                                               212 MB        v | 56
       |     Juego promocional de Microsoft.                                                    |
       | ...                                                                                    |
       +---------------------------------------------------------------------------------------+
       Opcionales  25                                             (20 above, header 32)
       +-- rows -------------------------------------------------------------------------------+
       > 4 apps protegidas: Xbox y Gaming Services, que los juegos de Microsoft Store necesitan.
y=697  +-- page bar, only with a selection ----------------------------------------------------+
       | 4 apps seleccionadas                                                  [ Quitar 4 apps ] |
y=749  +---------------------------------------------------------------------------------------+

Tab Office:
y=136  Microsoft 365 · versión 2409                                            (intro, 32)
y=172  Estado de Office
y=204  +-- radio card -------------------------------------------------------------------------+
       | ( ) Normal                                                                   [Actual] | 64
       |     Office funciona como siempre, con su servicio y sus tareas siempre activos.       |
y=276  +-- radio card, selected: accent tint + accent outline ----------------------------------+
       | (o) En reposo                                                            [Reversible] | 80
       |     Office funciona, pero su servicio y sus tareas dejan de estar activos todo el     |
       |     tiempo. Puede tardar un poco más en abrir y se actualiza cuando lo usas.          |
y=364  +-- radio card -------------------------------------------------------------------------+
       | ( ) Desactivado                                                          [Reversible] | 64
       |     Las apps de Office no abren hasta que lo reactives. Tus documentos no se tocan.   |
y=428  +---------------------------------------------------------------------------------------+
y=444                                                                         [ Aplicar cambio ] M
y=500  ________________________________________ divider, 1 px border.subtle, 24 above and below
y=524  +-- inline card, 56 --------------------------------------------------------------------+
       | Desinstalar Office                                              [ Desinstalar Office ] |
       | Abre el desinstalador oficial de Microsoft. TweakLedger no puede deshacerlo.           |
       +---------------------------------------------------------------------------------------+
```

The list header of ux-spec 5B is folded into existing elements: its count is the tab count and its button sits on the first group header, the same place as "Desactivar sugeridos" in Arranque. The tab strip is hidden when Office is not installed; the body then starts at y=96.

### 7.7 Historial

```
y=24   Historial
y=54   Todo lo que TweakLedger cambió en tu PC, listo para revertir
y=88   Cambios 4     Registro técnico                                          (tabs, 36)
y=123  ________________________________________________________________________________________
y=136  4 cambios activos                                          [ Revertir todo ]  [...] 28x28
        text in FontRow text.primary; danger S button; "Más opciones" S icon button      (row, 32)
y=168  TweakLedger guarda el valor original antes de cada cambio. Revertir lo restaura.
        FontBody text.tertiary, 20 px row
y=192  Hoy                                                        (section header, 32)
y=224  +---------------------------------------------------------------------------------------+
       | Plan de energía para juegos             [Se activa al reiniciar]      Revertir       v | 56
       | 14:33 · 3 valores guardados                                                            |
       | Mouse sin aceleración                                                 Revertir       v | 56
       | 14:33 · 2 valores guardados                                                            |
       +---------------------------------------------------------------------------------------+
       Ayer                                                       (20 above, header 32)
       +-- rows -------------------------------------------------------------------------------+

Tab Registro técnico:
y=136  [ Todo | Avisos y errores ]                              Copiar registro   Abrir carpeta
        boxed segmented, 26 high, centered in a 32 px row; ghost S buttons at the right
y=176  +-- log well, fill bg.base, down to y=741 ------------------------------------------------+
       | Hoy                                                                                    |
       | 14:33:42  (x)  No se pudo aplicar: Red sin agrupar interrupciones. Acceso denegado.    |
       | 14:33:41       Plan de energía para juegos: aplicado. 3 valores guardados.             |
       | 14:32:10  /!\  La tarjeta de red usa un driver genérico de 2018.                       |
       +---------------------------------------------------------------------------------------+
```

Empty Cambios: the row at y=136 and the intro are hidden; one empty-state container (5.27) at y=136 with the Historial glyph.

### 7.8 What changes at the minimum window (1020 x 660, client 1004 x 621)

Sidebar stays 208. Content area 796, padding 24, column x=232..979 (748). Header stays 96. Body height 525.

| Element | Change |
|---|---|
| Subtitle, second lines, intro lines | Ellipsis (subtitle, second lines) or wrap to two lines (intro: row becomes 48) |
| Search field | 200 px wide |
| Inicio hero | Actions leave the right column and sit in a bottom row, right-aligned, 16 px under the text block; text block gets the full width; hero grows to about 232 |
| Game Boost options | Two columns. When a text of the current language does not fit in its cell, the cells stack as 52 px rows |
| Game Boost state card | Summary wraps to two lines (card 120) |
| Rows | Tags are dropped (lowest priority first) when the text block would fall under 200 px; controls never move or shrink |
| Page bar | The detail caption is dropped if it does not fit; buttons never wrap |
| Radio cards, key-value grid, dialogs, toast | Unchanged (dialog stays 520, grid stays 2 columns) |
| Everything else | Same sizes; the body scrolls sooner |

### 7.9 Wide windows

The column stops growing at 1040 px and is centered in the content area (at 1920 x 1080 maximized: content area 1712, margins 336). Header, banner, tabs, blocks, page bar and toast follow the column. The sidebar, the activity bar and the scrollbar lane stay at the window edges. Nothing else scales: no bigger fonts, no extra columns.

---

## 8. Motion

Motion exists only to show that a control moved from one state to another. Everything else is instant.

| # | Transition | Duration | Easing | What interpolates |
|---|---|---|---|---|
| 1 | Switch changes state (off, on, staged) | 120 ms | ease-out | knob x, knob diameter, knob color, track fill alpha, outline color |
| 2 | Boxed segmented: thumb moves | 120 ms | ease-out | thumb x; thumb fill if the role changes |
| 3 | Tabs: underline moves | 120 ms | ease-out | x and width |
| 4 | Sidebar: indicator moves to the new page | 120 ms | ease-out | y |
| 5 | Page bar appears | 120 ms | ease-out | bar alpha 0 to 1 and y +8 to 0 (the 76 px region itself appears instantly) |
| 6 | Toast | in 150 ms ease-out, out 100 ms linear | | alpha; on enter also y +8 to 0 |
| 7 | Dialog appears | 120 ms | linear | alpha of scrim and card together; closing is instant |
| 8 | Spinner | 900 ms per turn | linear, loops | arc angle |
| 9 | Indeterminate progress line | 1100 ms per pass | linear, loops | segment x |

- Ease-out = `1 - (1 - t)^3`. Drive `t` from a `Stopwatch`, not from tick counts; one shared 15 ms timer; invalidate only the rectangle that changes. An interrupted transition restarts from its current value.
- If Windows has client-area animations turned off (`SPI_GETCLIENTAREAANIMATION` is false), transitions 1 to 7 take 0 ms; 8 and 9 keep running because they carry information.
- In screenshot mode every duration is 0 and the spinner is drawn at a fixed angle, so `DrawToBitmap` never captures a half-way frame.

**Must not animate**

- Page changes and tab content changes.
- Any layout change: row expand and collapse, banner, page bar region, activity bar, disclosure lines, rows entering or leaving a list.
- Hover, pressed, focus, disabled.
- Checkbox and radio marks.
- Numbers: no count-up of the score, sizes or counters; the score ring is drawn at its value.
- Determinate progress: the line jumps to i/N at each step.
- Scrolling: no inertia, no smooth wheel.
- Menus and tooltips (instant); skeletons (no shimmer); rows never move while the pointer is over the list (ux-spec).
- Nothing loops except 8 and 9. Nothing pulses, glows, bounces or scales.

---

## 9. Checklist for reviewing screenshots

Each line is a yes/no check against a screenshot at 1220 x 800.

**Color**

1. DO: every pixel of the client area comes from section 2. DON'T: any white, light gray or system-colored element (native scrollbar, selection highlight, checkbox, focus rectangle, MessageBox, tooltip).
2. DO: at most one accent-filled button on screen. DON'T: two primaries, or a primary next to a danger-solid button outside a dialog.
3. DO: accent appears only on switch-on, staged marks, the primary button, checked boxes and radios, tab underline, nav indicator and badges, links, focus and progress. DON'T: accent headings, accent icons in rows, accent borders on ordinary containers.
4. DO: green, amber, red and blue appear only in tags, notes, result glyphs, the result line of the activity bar, the restart pill and the banner. DON'T: colored body text, colored sizes, colored rows, a column where every row is green.
5. DO: rows in their default state show no tag and no note. DON'T: "Riesgo bajo", "No", "Listo", "Seguro" or "Inactivo" printed on every row.
6. DON'T: gradients (except the soft ends of the indeterminate line), glows, drop shadows on containers, colored left stripes, zebra rows.

**Type**

7. DO: only Segoe UI Regular and Semibold, Consolas for technical values, at the seven sizes of section 3. In Chinese, Microsoft YaHei UI (its bold, as it has no semibold) and in Japanese, Yu Gothic UI: Segoe UI lacks those characters. DON'T: bold, italic, light, other sizes.
8. DON'T: any ALL CAPS word that is not an acronym; any letter-spaced text.
9. DO: titles complete; second lines end in "…" when they do not fit. DON'T: clipped text, overlapping text, "(s)" plurals, text touching a container edge (minimum 16 px).
10. DO: sizes and counts right-aligned in one column per list, Spanish number format ("12,5 GB").

**Alignment and rhythm**

11. DO: page title, subtitle, tabs, intro line, section labels, containers, page bar and banner all start at the same x (240 at the default size) and end at the same x (1172). DON'T: any block 1 to 6 px off those two lines.
12. DO: inside containers every title starts 16 px from the left edge (44 px after a checkbox); every chevron is 16 px from the right edge; every control ends 40 px from the right edge.
13. DO: list rows on pages are 56 px (two lines) or 40 px (one line), nothing in between. The only exception is a row that cannot be expanded and whose second line does not fit: it grows by one text line. Buttons are 28, 32 or 40 px high.
14. DO: radii are 4, 6, 10 or 12 only; all container outlines are 1 px in border.default; all dividers are 1 px in border.subtle and run edge to edge.
15. DO: 20 px between blocks, section header glued to its container. DON'T: stacked empty space above 32 px, or two blocks closer than 12 px.

**Components**

16. DO: the sidebar shows mark + one-color wordmark, seven items with glyphs in the order Inicio, Game Boost, Optimizar, Limpieza, Arranque, Apps, divider, Historial; selected item = raised fill + 3 px accent pill. DON'T: tagline, admin indicator, status text, hairline above the version.
17. DO: a switch that is on is solid accent with a white knob; a staged switch is outlined in accent.text with a translucent track, and its row has the accent pill and an accent note. DON'T: any staged row that could be mistaken for a real on.
18. DO: page tabs are text with a 2 px accent underline on a hairline; value choices are boxed segments. DON'T: boxed page tabs, underlined value choices.
19. DO: tags are text-only pills 20 px high; notes are plain text. DON'T: icons inside tags, outlined tags, more than two per row.
20. DO: floating surfaces (page bar, toast, dialog, menu, tooltip) use bg.raised (tooltip fill.hover) with a border.strong outline. DON'T: a floating surface without outline, a dialog with a system title bar or close button.
21. DO: the activity bar appears only while a task runs or reports, with a 2 px line on its top edge. DON'T: an idle status strip, "Listo", a progress bar anywhere else.
22. DO: every list has designed skeleton, empty and error states. DON'T: an empty container, a sentence rendered as a list row, a blank log box.
23. DO: glyphs only from section 6, at 12, 16 or 24 px. DON'T: icons on text buttons, emoji, glyphs used as decoration.
24. DO: the scrollbar is a 6 px translucent thumb in the right padding. DON'T: tracks, arrows, a scrollbar that changes the content width, horizontal scrollbars.

---

## Appendix A — GDI+ rules that make the above look right

1. **Buffering.** Every custom control: `SetStyle(AllPaintingInWmPaint | OptimizedDoubleBuffer | UserPaint | ResizeRedraw, true)`. Paint the known background color first; never rely on control transparency.
2. **Crisp shapes.** `SmoothingMode.AntiAlias` + `PixelOffsetMode.Half`. Fill on integer rectangles. Stroke a 1 px outline on the same rectangle inset by 0.5 (`x+0.5, y+0.5, w-1, h-1`). Straight hairlines are `FillRectangle(x, y, w, 1)`, never an anti-aliased `DrawLine`.
3. **Rounded rectangle.** A `GraphicsPath` of four arcs of diameter 2r (clamp r to half the smaller side) plus `CloseFigure`. Pills use r = height / 2. Circles and dots: `FillEllipse`.
4. **Text.** `TextRenderer.DrawText(g, text, font, rect, color, flags)` for everything up to 15 pt, with `NoPadding | NoPrefix | SingleLine | EndEllipsis | VerticalCenter` (or `WordBreak` when wrapping) and `PreserveGraphicsClipping` when a clip is set. Measure with `TextRenderer.MeasureText(g, ...)` on the same `Graphics` with the same flags. Never hardcode a text width: every button, tag, tab and badge is sized from its measured label. The 24 pt numeral and all glyphs use `Graphics.DrawString` with `TextRenderingHint.AntiAliasGridFit` and `StringFormat.GenericTypographic`.
5. **Baselines.** When two fonts share a line (hero figure + suffix, tab label + count, title + meta), align baselines using `FontFamily.GetCellAscent`, not box centers.
6. **Alpha tokens.** Paint `Color.FromArgb(A, r, g, b)` over what is already drawn. Use the precomputed solids only where section 2 gives them.
7. **Shadow.** Before the surface, stroke three 1 px rounded outlines: bounds inflated by 1 (A=70, r+1), by 2 (A=36, r+2), by 3 (A=14, r+3). A child control cannot paint outside its bounds, so a floating control is 4 px larger than its surface on every side and paints that margin with the color beneath it (bg.canvas for the page bar region).
8. **Dialogs.** Capture the client area (`DrawToBitmap`), show a borderless owned form over the client rectangle that paints that bitmap, the scrim and the card in one surface (perfect corners and shadow), and fade it with `Form.Opacity`. Toast, menu and tooltip can be child controls brought to front (margin rule of point 7) or the same owned-form technique.
9. **Clipping.** `g.SetClip(containerPath)` before painting row hover fills, `ResetClip()` after, then draw the outline on top so first and last rows respect the rounded corners.
10. **Lists.** One virtual-painted control per list: rows, switches, segments, tags and chevrons are painted and hit-tested by rectangle, not child controls. The only hosted native control is the borderless `TextBox` inside the search field (BackColor bg.surface, ForeColor text.primary, `FontBody`, placeholder painted by the host).
11. **Resources.** Token colors, fonts, brushes and pens are static and created once; glyph fonts are cached per size. No per-paint allocations of fonts.
12. **DPI.** All metrics go through `S(v) = (int)Math.Round(v * dpi / 96f)`; hairlines stay 1 px; check 125% and 150%.
13. **Title bar.** Dark via `DwmSetWindowAttribute` (attribute 20, fallback 19). On Windows 10 the active title bar is black, which is why the sidebar (bg.base) is the darkest surface.


## Appendix B — Proof renders

Every look above was checked with off-screen renders drawn with GDI+ from the tokens and geometry of this spec. They are not part of the repository. To see the real screens, run `TweakLedger.exe --screenshots folder`.

## Appendix C — Tokens as C# 5 (paste-ready; same values as sections 2 and 3)

```csharp
// Surfaces and hairlines
public static readonly Color BgBase        = Color.FromArgb(0x0B, 0x0B, 0x0D);
public static readonly Color BgCanvas      = Color.FromArgb(0x10, 0x10, 0x13);
public static readonly Color BgSurface     = Color.FromArgb(0x16, 0x16, 0x1A);
public static readonly Color BgRaised      = Color.FromArgb(0x1D, 0x1D, 0x22);
public static readonly Color FillHover     = Color.FromArgb(0x25, 0x25, 0x2B);
public static readonly Color FillPressed   = Color.FromArgb(0x2D, 0x2D, 0x34);
public static readonly Color BorderSubtle  = Color.FromArgb(0x27, 0x27, 0x2E);
public static readonly Color BorderDefault = Color.FromArgb(0x30, 0x30, 0x38);
public static readonly Color BorderStrong  = Color.FromArgb(0x42, 0x42, 0x4C);
public static readonly Color BorderControl = Color.FromArgb(0x70, 0x70, 0x7C);
// Text
public static readonly Color TextPrimary   = Color.FromArgb(0xED, 0xED, 0xF0);
public static readonly Color TextSecondary = Color.FromArgb(0xA8, 0xA8, 0xB3);
public static readonly Color TextTertiary  = Color.FromArgb(0x8E, 0x8E, 0x99);
public static readonly Color TextDisabled  = Color.FromArgb(0x5A, 0x5A, 0x64);
public static readonly Color TextOnAccent  = Color.FromArgb(0xFF, 0xFF, 0xFF);
// Accent
public static readonly Color Accent        = Color.FromArgb(0x5E, 0x5C, 0xE6);
public static readonly Color AccentHover   = Color.FromArgb(0x66, 0x64, 0xEA);
public static readonly Color AccentPressed = Color.FromArgb(0x52, 0x50, 0xD2);
public static readonly Color AccentText    = Color.FromArgb(0x98, 0x96, 0xFF);
public static readonly Color AccentTint    = Color.FromArgb(20,  0x5E, 0x5C, 0xE6);
public static readonly Color AccentSubtle  = Color.FromArgb(41,  0x5E, 0x5C, 0xE6);
public static readonly Color AccentThumb   = Color.FromArgb(61,  0x5E, 0x5C, 0xE6);
public static readonly Color AccentStaged  = Color.FromArgb(77,  0x5E, 0x5C, 0xE6);
public static readonly Color Selection     = Color.FromArgb(89,  0x5E, 0x5C, 0xE6);
public static readonly Color AccentBorder  = Color.FromArgb(128, 0x5E, 0x5C, 0xE6);
public static readonly Color SwitchOnDisabled = Color.FromArgb(0x33, 0x32, 0x6C);
// Semantic
public static readonly Color Success = Color.FromArgb(0x3F, 0xCF, 0x8E);
public static readonly Color Warning = Color.FromArgb(0xF2, 0xB5, 0x44);
public static readonly Color Danger  = Color.FromArgb(0xFF, 0x6B, 0x6B);
public static readonly Color Info    = Color.FromArgb(0x5E, 0xB0, 0xEF);
public static readonly Color DangerSolid        = Color.FromArgb(0xCC, 0x30, 0x35);
public static readonly Color DangerSolidHover   = Color.FromArgb(0xD6, 0x3A, 0x3F);
public static readonly Color DangerSolidPressed = Color.FromArgb(0xB8, 0x27, 0x2C);
public static Color Alpha(int a, Color c) { return Color.FromArgb(a, c.R, c.G, c.B); }
// Alpha(36, semantic) = tag fill and restart pill; Alpha(26, Warning) = banner fill; Alpha(77, Warning) = banner outline;
// Alpha(36, Danger) / Alpha(46, Danger) = danger button hover / pressed fill; Alpha(102, Danger) = its outline;
// Alpha(56, Warning) / Alpha(46, Warning) = restart pill hover / pressed.
// Overlays and effects
public static readonly Color HoverOverlay     = Color.FromArgb(15,  255, 255, 255);
public static readonly Color PressOverlay     = Color.FromArgb(26,  255, 255, 255);
public static readonly Color Scrim            = Color.FromArgb(153, 0, 0, 0);
public static readonly Color Shadow1          = Color.FromArgb(70,  0, 0, 0);   // dialogs use 90 / 50 / 22
public static readonly Color Shadow2          = Color.FromArgb(36,  0, 0, 0);
public static readonly Color Shadow3          = Color.FromArgb(14,  0, 0, 0);
public static readonly Color ScrollThumb      = Color.FromArgb(36,  255, 255, 255);
public static readonly Color ScrollThumbHover = Color.FromArgb(61,  255, 255, 255);
public static readonly Color ScrollThumbDrag  = Color.FromArgb(87,  255, 255, 255);
// Type
public static readonly Font FontTitle   = new Font("Segoe UI Semibold", 15f);
public static readonly Font FontLabel   = new Font("Segoe UI Semibold", 9f);
public static readonly Font FontRow     = new Font("Segoe UI", 9.75f);
public static readonly Font FontBody    = new Font("Segoe UI", 9f);
public static readonly Font FontCaption = new Font("Segoe UI", 8.25f);
public static readonly Font FontMono    = new Font("Consolas", 9f);
public static readonly Font FontHero    = new Font("Segoe UI Semibold", 24f);
public static readonly Font FontBrand   = new Font("Segoe UI Semibold", 10.5f);   // wordmark only
```
