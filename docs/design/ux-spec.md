# TweakLedger v2 — UX / interaction spec

Scope: information architecture, interaction model, flows, feedback patterns and Spanish microcopy.
Out of scope (owned by the visual-design spec): colors, typography, spacing, icon set, component styling.
Where this file names a visual role it uses semantic words only: *accent, neutral, muted, warning, danger*.

Conventions used in this file

- Prose is in English. **Every Spanish string is final UI copy** and can be pasted as is. Spanish is the source language: the texts in the other ones are translations of it and live in `src/Lang`.
- `{braces}` are runtime placeholders. Always implement singular and plural forms; never print "(s)".
- "FF-applied" = the tweak is active and `Backup.HasEntries(id)` is true. "Native" = active, no backup.
- A "task" = any background operation that changes the system (apply, revert, clean, remove, Office, Boost).

---

## 0. Decisions at a glance

| # | Question | Decision | Why |
|---|---|---|---|
| 1 | Navigation | 7 pages: Inicio, Game Boost, Optimizar, Limpieza, Arranque, Apps, Historial. Restaurar + Registro merge into Historial. Office and app removal live in Apps. | Ordered by how often each is used after setup; the two freed slots pay for Apps. |
| 2 | Optimizar | Switches that **stage** changes, one pending bar, one review dialog. Three level tabs (Recomendados, Opcionales, Experimentales). Details expand inline. | A switch shows real state; one batch means one restore point, one network cut, one restart. |
| 3 | Inicio | One primary button that changes with state (apply recommended, re-apply, or activate Game Boost). The score is "X de Y ajustes recomendados activos". | The dashboard always answers "what should I do now" with exactly one action. |
| 4 | Game Boost | State card + three options + app list with a 3-way control. Unknown apps default to Ignorar. Protected processes are hidden behind one line. | Never touch what the user did not choose; never list what the user cannot act on. |
| 5 | Limpieza / Apps | Limpieza: auto-scan, safe items pre-checked, always one confirm. Apps: nothing pre-checked, "Seleccionar sugeridas", always one confirm. Office: three reversible levels plus a separate uninstall action. | Deleting is permanent, so it is never silent; reversible Office states are kept apart from the one-way action. |
| 6 | Arranque | Instant switches grouped by recommendation; locked items shown last with a lock and a reason; locked services collapsed. | Same mechanism as Task Manager: instant and trivially reversible needs no ceremony. |
| 7 | Historial | Tab "Cambios": one row per change TweakLedger can still undo. Revert one, or revert all. Tab "Registro técnico": the log. | Both answer "what did TweakLedger do", so they share a page. |
| 8 | Feedback | Modal only for: cannot be undone, interrupts something in use, commits a batch of system tweaks, or leaving with unapplied changes. Progress and results live in one bottom activity bar. Toasts only for instant actions. | Minimal interruption, never silent about loss. |
| 9 | Microcopy | Calm, concrete, "tú", verb-first buttons, no exclamation marks. Titles describe the end state, never "Desactivar X". | A switch next to "Desactivar X" reads as a double negative. |
| 10 | Rename table | 35 existing + 10 new tweaks, 3 Office levels, 3 Boost options, 14 cleaner targets. | Sections 10.2 to 10.5. |

### Design principles (apply when this spec is silent)

1. **One primary action per page.** Everything else is a secondary button, a link or an icon.
2. **The control is the state.** A switch that is on means "this is active on your PC right now".
3. **One line by default, the rest on demand.** Technical detail lives behind an expand, never in columns.
4. **Show a label only when it carries information.** No "Seguro", "No" or "Listo" repeated on every row.
5. **Quiet for reversible, explicit for permanent.** Reversible actions never interrupt; permanent ones always ask once.
6. **Honest numbers.** Counts and sizes that TweakLedger measured; never a promised FPS gain.

### Term choices (use consistently)

| Concept | Use | Avoid |
|---|---|---|
| A single tweak | ajuste | optimización, tweak |
| Turn a tweak on / commit a batch | activar / aplicar | — |
| Restore the original value | revertir | deshacer (reserved for toast undo), restaurar |
| Remove a Store app | quitar | eliminar, desinstalar |
| Delete junk files | limpiar | borrar (allowed inside explanations) |
| Programs that start with Windows | arranque, "arranca con Windows" | inicio (collides with the page name and the Start menu) |
| Windows Start menu / Fast Startup | menú Inicio / Inicio rápido | — |
| Stutter | tirones | lag, stuttering |
| Lowest frame rates | FPS mínimos | 1% lows |
| Hardware words | mouse, PC, driver, app, archivo | ratón, ordenador, controlador, fichero |

---

## 1. Navigation and information architecture

**Decision.** Seven flat items, in this order, with one divider before the last:

`Inicio · Game Boost · Optimizar · Limpieza · Arranque · Apps · ── · Historial`

**Why.** After the first session the user opens TweakLedger mostly to turn Game Boost on, so it sits next to Inicio; the rest follows frequency of use; Historial is the safety net and is set apart.

**Restaurar and Registro merge: yes**, into Historial (tabs "Cambios" and "Registro técnico").
**Office and app removal: page Apps** (tabs "Preinstaladas" and "Office"). They are the only features with one-way actions, so they are kept away from the reversible switches of Optimizar.

### 1.1 Pages

| # | Página | Subtítulo | Primary action |
|---|---|---|---|
| 1 | Inicio | El estado de tu PC para jugar Fortnite y Valorant | State-dependent hero button (section 3.3) |
| 2 | Game Boost | Prepara el PC antes de jugar y déjalo como estaba al terminar | Activar Game Boost / Desactivar |
| 3 | Optimizar | Ajustes reversibles de Windows, la GPU y la red | Revisar y aplicar (pending bar) |
| 4 | Limpieza | Libera espacio sin tocar tus partidas, configuraciones ni archivos | Limpiar {tamaño} |
| 5 | Arranque | Elige qué se inicia junto con Windows | None: switches apply instantly |
| 6 | Apps | Quita apps preinstaladas y decide cuánto trabaja Office de fondo | Quitar {n} apps / Aplicar cambio |
| 7 | Historial | Todo lo que TweakLedger cambió en tu PC, listo para revertir | None: Revertir per row |

Page title = nav label. Window title: `TweakLedger` only. Drop the tagline under the logo.

### 1.2 Where every feature lives

| Feature | Location |
|---|---|
| PC analysis, findings | Inicio (hero, "Por hacer a mano", "Consejos", "Comprobaciones correctas") |
| Hardware summary (6 cards today) | Inicio › "Tu equipo", collapsed to one row |
| Apply recommended in one click | Inicio hero and Optimizar › Recomendados, same button, same review dialog |
| Analizar de nuevo, Guardar informe | Inicio › overflow menu "Más opciones"; F5 also re-analyzes |
| All 35 existing tweaks | Optimizar, by level tab and topic (table 10.2) |
| New 1: animations off, shadows and transparency off | Optimizar › Interfaz de Windows |
| New 2: menu delay 0, no startup-app delay | Optimizar › Interfaz de Windows |
| New 3: hide Noticias e intereses, Reunirse ahora, search highlights | Optimizar › Interfaz de Windows |
| New 4: disable OneDrive, Cortana, Windows Error Reporting | Optimizar › Segundo plano (level Opcionales) |
| New 5: junk scheduled tasks, svchost regroup | Optimizar › Segundo plano |
| New 5: hibernation off | Optimizar › Energía y CPU; cross-link card at the bottom of Limpieza |
| New 6: Office levels and uninstall | Apps › Office |
| New 7: preinstalled apps removal | Apps › Preinstaladas |
| New 8: per-app Cerrar / Limitar / Ignorar, RAM trim, power plan, DNS | Game Boost |
| Restore point checkbox | Inside the review dialog (section 2.8); manual creation in Historial › overflow |
| Refrescar estados | Automatic on page show and after every task; F5. No button |
| Revertir (toolbar button in Optimizar today) | The row switch (staged) or Historial |
| Cleaner targets, TRIM, DISM | Limpieza |
| Startup programs | Arranque › Programas |
| Third-party services | Arranque › Servicios. The Office Click-to-Run service row links to Apps › Office instead of offering a control |
| Revert one / revert all | Historial › Cambios |
| Live log, log folder, backup folder | Historial › Registro técnico; backup folder in Historial › overflow |
| "Liberar memoria standby" option | Not surfaced. If the engine keeps it, it runs under "Liberar RAM de apps en segundo plano" |
| Admin indicator | Hidden when elevated. Banner on every page when not elevated |

### 1.3 Shell (same on every page, top to bottom)

```
+------------+---------------------------------------------------+
| logo       | Título de página                    [search/more] |
|            | Subtítulo                                         |
| Inicio     | [banner: only when it applies]                    |
| Game Boost.| ................................................. |
| Optimizar 3|  page content, scrolls                            |
| Limpieza   | ................................................. |
| Arranque   |                                                   |
| Apps       | [page bar: pending changes / selection]           |
| ---------- |                 [toast]                           |
| Historial  | [activity bar: only while a task runs or reports] |
|            |                                                   |
| Reinicio pendiente                                             |
| v1.1.0     |                                                   |
+------------+---------------------------------------------------+
```

- **Sidebar badges.** Optimizar: count of staged changes. Game Boost: a dot while active. Nothing else.
- **Sidebar footer.** Pill "Reinicio pendiente" (only when true, click opens the restart dialog), then the version and, on the same line, a globe that opens the language menu. The same menu opens from the first row of Preferencias.
- **Banner slot** (top of content, pushes content down, not dismissible while true): not elevated; restart pending (Inicio only).
- **Page bar** (sticky bottom of the page): pending changes in Optimizar, selection in Limpieza and Apps.
- **Activity bar** (bottom of the window, hidden when idle): progress and results of tasks. Replaces today's status strip; the idle text "Listo" is removed.
- **Content width.** Lay out for 744 px (window at its 1020 px minimum) and cap the content column near 1040 px on wide windows so switches never drift far from their titles.

### 1.4 Cross-links (the only places one page sends you to another)

| From | To | Trigger |
|---|---|---|
| Inicio › Siguientes pasos | Arranque, Limpieza, Apps | Row click |
| Inicio hero "Ver ajustes" | Optimizar › Recomendados | Link |
| Limpieza bottom card | Optimizar, row "Sin hibernación" expanded and scrolled into view | Ver en Optimizar |
| Arranque › Servicios, Office row | Apps › Office | Row click |
| Apps › Preinstaladas, Cortana row detail | Optimizar, row "Cortana desactivada" | Text link |
| Any result in the activity bar | Details dialog, then Historial › Registro técnico | Ver detalles, Abrir registro |

### 1.5 Four flows the model must make short

| Flow | Path | Clicks |
|---|---|---|
| First optimization | Inicio › Aplicar recomendados › Aplicar 17 cambios | 2 |
| Before every session | Inicio › Activar Game Boost | 1 (2 the first time an app will be closed) |
| Monthly cleanup | Limpieza › Limpiar 12,5 GB › confirm | 2 |
| Undo one change | Historial › Revertir | 1 (2 if it cuts the network) |

---

## 2. Optimizar

**Decision.** Every tweak is a row with a switch. Flipping a switch **stages** the change; nothing touches the system until the user presses "Revisar y aplicar" in the pending bar and confirms in the review dialog.

**Why.** A switch shows the real state, and one batch means one restore point, one network cut, one restart prompt and one result.

Rejected alternatives

- *Checkboxes + Apply (today):* the checkbox means "selected", the state is a separate column and revert needs its own button: three concepts on one row.
- *Instant-apply switches:* one click would start a 0.1 to 20 s system change that may cut the network or need a restart, with no room for a restore point and no protection against a misclick.

### 2.1 Page outline (top to bottom)

1. Header: title, subtitle. Right: search field "Buscar ajuste" (Ctrl+F).
2. Level tabs (segmented) with counts *active/available*: `Recomendados 17/19 · Opcionales 2/14 · Experimentales 0/8`.
3. Tab intro line (one sentence). On Recomendados only: button "Aplicar recomendados" at the right.
4. List: topic header ("Energía y CPU", right: "2 de 3 activos"), then rows. Topics with no rows in the tab are omitted.
5. Footer disclosure, collapsed: "{n} ajustes no disponibles en este equipo".
6. Pending bar (sticky, only while something is staged).

Primary action: "Revisar y aplicar" in the pending bar. While nothing is staged and recommended tweaks are pending, "Aplicar recomendados" takes the primary style; otherwise the page has no primary button.

```
Optimizar                                             [ Buscar ajuste     ]
Ajustes reversibles de Windows, la GPU y la red

[ Recomendados 17/19 | Opcionales 2/14 | Experimentales 0/8 ]
Los que conviene tener activos en este PC. Todos se pueden revertir.   [Aplicar recomendados]

ENERGÍA Y CPU                                                  2 de 3 activos
 > Plan de energía para juegos                                        (on )
   Evita que la CPU aparque núcleos y que los USB entren en ahorro...
 > Menos CPU reservada para segundo plano            Se activará      (on*)
   Reserva 10% de CPU para tareas de fondo en lugar de 20%...
 > Relojes del sistema por defecto                   Ya estaba así      ✓
   Quita relojes forzados por guías antiguas...
RED                                                            0 de 3 activos
 v Red sin agrupar interrupciones                    Riesgo medio     (off)
   La tarjeta avisa de cada paquete al instante...
     Qué hace   <full technical description>
     Riesgo medio · Impacto bajo · No requiere reinicio
     Inactivo.
 2 ajustes no disponibles en este equipo  >
-----------------------------------------------------------------------------
 3 cambios pendientes · 2 por activar · 1 por revertir   Descartar  [Revisar y aplicar]
```

### 2.2 Row anatomy

- **Collapsed (two lines).** Chevron, title, benefit line (muted; this line may truncate with an ellipsis, the title never does). Right side: at most two notes or tags, then the control.
- **Expanded (inline, one row open at a time).**
  - "Qué hace": the full technical description (today's `Description`).
  - Facts line, always all three: `Riesgo bajo · Impacto medio · No requiere reinicio`.
  - State sentence (table 2.3).
  - If FF-applied: `Activado por TweakLedger el {fecha}. {n} valores originales guardados.`
  - If the last attempt failed: the error line and "Reintentar".
- **Click targets.** The switch stages or un-stages. Anywhere else on the row expands or collapses. The switch never expands; the row never toggles.

**Details are revealed by inline expand.** Not a side panel (costs a third of the width at the minimum window size and brings back the three-pane layout) and not a tooltip (cannot hold five lines, invisible to keyboard users).

### 2.3 Control and state

| Live state | FF backup | Control | Note on the row | State sentence in details | Click on the control |
|---|---|---|---|---|---|
| Applied | yes | Switch on | none | Activo. Lo activó TweakLedger y se puede revertir. | Stages a revert |
| Applied | no | Check mark, no switch | Ya estaba así | Tu Windows ya estaba configurado así. TweakLedger no cambió nada. | Nothing |
| NotApplied | no | Switch off | none | Inactivo. | Stages an apply |
| NotApplied | yes | Switch off | Se desactivó | TweakLedger lo activó el {fecha}, pero ya no está activo. Actívalo de nuevo. | Stages an apply |
| Partial | any | Switch off | Parcial | Solo una parte está activa. Actívalo para completarlo. | Stages an apply |
| Unknown | any | Switch off | Sin verificar | No se pudo leer el estado actual. Puedes activarlo igual. | Stages an apply |
| NotAvailable | n/a | None | No disponible | No disponible en este equipo: {motivo}. | Nothing; the row lives in the collapsed footer |

- **"Already like this" vs "changed by TweakLedger".** The difference is the control itself: a switch exists only where TweakLedger has (or can make) a change it can undo; a native setting shows a check mark and "Ya estaba así". Native settings count toward the score and never appear in Historial.
- **Staged rows.** The switch shows the target position, the row gets the accent marker, and the note becomes `Se activará`, `Se revertirá` or `Se completará` (replacing any other note). Clicking again un-stages. If a re-check finds the live state already equals the target, the row is un-staged silently.
- **After apply.** A row whose change needs a restart shows the tag `Se activa al reiniciar` until Windows has restarted (compare the apply timestamp with the last boot time).

### 2.4 How each attribute is shown without clutter

| Attribute | Collapsed row | Expanded | Also shown in |
|---|---|---|---|
| Risk Seguro | nothing | Riesgo bajo | — |
| Risk Moderado | tag "Riesgo medio" (warning) | Riesgo medio | review dialog |
| Risk Avanzado | tag "Riesgo alto" (danger) | Riesgo alto | review dialog |
| Needs restart | tag "Requiere reinicio" (neutral) | Requiere reinicio | review dialog, activity bar |
| Impact | nothing | Impacto alto, medio or bajo | Inicio hero lists the top three pending by impact |
| Native | check mark + "Ya estaba así" | sentence | score |
| FF-applied | switch on | date and saved values | Historial |
| Unavailable | not in the list | reason | collapsed footer of the tab |
| Side effects (network cut, screen flicker, close Fortnite) | nothing | inside "Qué hace" | review dialog notices |

Priority when more than two notes compete: staged note, state note, risk, restart.

### 2.5 Levels and topics

Level decides the tab. Derivation: `Recommended` is true: Recomendados. Was in "Avanzado (pruébalo A/B)" and not recommended: Experimentales. Everything else: Opcionales.

| Tab | Intro line | Bulk action |
|---|---|---|
| Recomendados | Los que conviene tener activos en este PC. Todos se pueden revertir. | Aplicar recomendados |
| Opcionales | Dependen de cómo uses el PC. Lee cada uno antes de activarlo. | None, on purpose |
| Experimentales | Sin beneficio comprobado. Activa uno a la vez y mide el resultado. | None, on purpose |

Topics, in fixed order: **Energía y CPU, Pantalla y GPU, Mouse y teclado, Red, Interfaz de Windows, Segundo plano, Juegos.** The category "Avanzado" disappears as a topic: each of its tweaks gets a real topic (table 10.2).

Default tab on open: Recomendados while any recommended tweak is pending; otherwise the last tab used.

### 2.6 Presets

- Exactly one preset: **Aplicar recomendados.** It stages every recommended tweak that is available and not active, then opens the review dialog. Cancelling leaves them staged so the user can adjust individual switches. Same label and behavior on Inicio.
- No preset and no "select all" for Opcionales or Experimentales: those are decisions to take one at a time.
- "Descartar" clears everything staged (toast "Cambios descartados" with Deshacer). "Revertir todo" lives in Historial.

### 2.7 Search and filtering

- Placeholder "Buscar ajuste". Matches title, benefit, description, topic and id; ignores case and accents.
- While the query isn't empty: the tabs are dimmed, the list is flat across all levels, and each row carries its level as a tag. Esc clears the query.
- No other filter controls. Tabs + topic headers + search cover about 45 rows.

### 2.8 Pending bar and review dialog

**Pending bar** (sticky bottom of the page)

`{N} cambios pendientes · {a} por activar · {r} por revertir` — `Descartar` — `Revisar y aplicar`

Omit parts that are zero; singular "1 cambio pendiente". Staged changes survive navigation (the nav item shows the count). Closing the window with staged changes opens dialog D9.

**Review dialog** — the single commit point for system tweaks. Reached from the pending bar, from "Aplicar recomendados" / "Volver a aplicar" on Inicio, and from "Revertir todo" in Historial.

```
Aplicar 5 cambios
TweakLedger guarda el valor original de cada ajuste antes de cambiarlo.

Se activará (4)
   Plan de energía para juegos
   Tarjeta de red sin ahorro de energía
   Red sin agrupar interrupciones                     Riesgo medio
   Menús y arranque sin esperas
Se revertirá (1)
   Repetición de teclado más rápida

 · La conexión de red se cortará unos segundos.

[x] Crear un punto de restauración de Windows antes
    Recomendado para cambios grandes. Tarda de 1 a 2 minutos.

                                      Cancelar   [Aplicar 5 cambios]
```

- Each group lists up to 6 rows, then "y {n} más" (click expands; the list scrolls inside the dialog).
- Notices appear only when true (strings in 9.7, D1).
- **Restore point checkbox default:** checked when the batch has 5 or more changes, or any change with Riesgo medio or alto, or any that needs a restart. Unchecked otherwise. Unchecked with the caption "Ya hay un punto de restauración de hoy." if TweakLedger created one in the last 24 hours. Hidden for revert-only batches. The choice isn't remembered.
- Fortnite running and the batch includes the Fortnite tweak: show the warning notice; skip that tweak at run time if the game is still open and report it as skipped.
- Execution order: reverts first, then applies in catalog order, with the tweaks that restart the network adapter last so the connection drops once.
- After "Aplicar": the dialog closes, the activity bar shows progress, rows update live (spinner, then the switch in its new real position or an inline error).

### 2.9 States

| State | What the page shows |
|---|---|
| Loading (analysis running) | Six skeleton rows, tabs without counts, search disabled |
| Task running | Switches disabled; the row being processed shows a spinner and "Aplicando…" or "Revirtiendo…" |
| A row failed | The row returns to its real state with a danger line "No se pudo aplicar: {motivo}" and "Reintentar" (stages it again) |
| Search without results | Ningún ajuste coincide con “{texto}”. Button: Borrar búsqueda |
| All recommended active | Intro line becomes "Todos los ajustes recomendados están activos." The preset button is hidden |
| Catalog could not be read | No se pudieron leer los ajustes. Button: Reintentar |
| Not elevated | Banner (9.9); switches disabled |

---

## 3. Inicio

**Decision.** A status hero with exactly one primary button whose meaning follows the state of the PC, then what to do next inside the app, then what only the user can do by hand. Hardware specs are collapsed.

**Why.** The dashboard has one job: say where the PC stands and offer the single next step.

### 3.1 What the score means

- **Score = recommended tweaks that are active ÷ recommended tweaks available on this PC.** Active means `Applied`, FF-applied or native alike. `Partial` and `Unknown` count as not active. `NotAvailable` is left out of both numbers.
- Shown as the pair, never as a percentage or a grade: **"17 de 19"** with the label "ajustes recomendados activos".
- It measures configuration, not performance. Never call it "puntuación" or "rendimiento". Manual items (BIOS, drivers) are not part of it; they have their own list.

### 3.2 Layout (top to bottom)

1. Banner slot: not elevated; restart pending.
2. **Hero** — the primary region. Score, headline, one supporting line, optional "Lo más importante" line, one primary button, at most one secondary link.
3. **Siguientes pasos** — only when it has rows, three at most. Things worth doing now inside TweakLedger. Row = title, a measured fact, chevron; the whole row links to the page.
4. **Por hacer a mano** — only when something is detected. Caption at the right of the header: "TweakLedger no puede hacerlo por ti". Expandable rows.
5. Three disclosure rows, collapsed: `Consejos ({n})`, `Comprobaciones correctas ({n})`, `Tu equipo`.
6. Header overflow "Más opciones": Analizar de nuevo; Guardar informe…

Above the fold at 1220×800: hero, Siguientes pasos and the first two manual items.

```
Inicio                                                              [...]
El estado de tu PC para jugar Fortnite y Valorant

+------------------------------------------------------------------------+
|  2 de 19        17 ajustes recomendados por aplicar                    |
|  ajustes        Son reversibles: TweakLedger guarda el valor original   |
|  recomendados   de cada cambio.                                        |
|  activos        Lo más importante: Monitores a su frecuencia máxima ·  |
|                 Fortnite en pantalla completa sin VSync · Mouse sin    |
|                 aceleración · y 14 más                                 |
|                                    Ver ajustes  [Aplicar recomendados] |
+------------------------------------------------------------------------+
SIGUIENTES PASOS
  Revisa qué arranca con Windows    5 programas que conviene desactivar  >
  Libera espacio en disco           12,5 GB recuperables                 >
  Quita apps que no usas            7 apps preinstaladas sugeridas       >
POR HACER A MANO                       TweakLedger no puede hacerlo por ti
> Importante · La RAM funciona a 2133 MHz y admite 3600 MHz          BIOS
  Activa el perfil DOCP o XMP en la BIOS. Mejora moderada en los FPS mínimos.
> Importante · La tarjeta de red usa un driver genérico de 2018    Driver
  Instala el driver oficial del fabricante y vuelve a aplicar los ajustes de Red.
> Consejos (5)     > Comprobaciones correctas (6)     > Tu equipo
```

### 3.3 Hero states (evaluate in order; first match wins)

| # | Condition | Headline | Supporting line | Primary button | Secondary link |
|---|---|---|---|---|---|
| 0 | Analysis running | Analizando tu PC… | Hardware, Windows, red y juegos. | Disabled | none |
| 1 | Game Boost is active | Game Boost está activo | Desde las {hora} · {c} apps cerradas · {l} limitadas | Desactivar Game Boost | none |
| 2 | A task is applying tweaks | Aplicando ajustes… | {i} de {N} · {título} | Disabled | none |
| 3 | First run: TweakLedger has never applied anything and recommended tweaks are pending | {N} ajustes recomendados por aplicar | Son reversibles: TweakLedger guarda el valor original de cada cambio. | Aplicar recomendados | Ver ajustes |
| 4 | Drift: a tweak TweakLedger applied is no longer active | {N} ajustes recomendados se desactivaron | Puede pasar tras actualizar Windows o un driver, o al reconectar un dispositivo. | Volver a aplicar | Ver ajustes |
| 5 | Otherwise: ready | Todo listo para jugar | {x} de {y} ajustes recomendados activos. | Activar Game Boost | Ver {n} ajustes sin activar (only when x is lower than y) |

- States 3 and 4 add `Lo más importante: {t1} · {t2} · {t3} · y {n} más`: the three pending recommended tweaks with the highest impact, by short title.
- **State 5 never nags.** A user who deliberately leaves a recommended tweak off still gets Game Boost as the primary action, plus a quiet link. "First run" ends after the first successful batch (persist a flag) or after the user opens Optimizar and stages anything.
- "Aplicar recomendados" and "Volver a aplicar" open the review dialog (2.8). "Activar Game Boost" follows 4.4.
- Singular forms: "1 ajuste recomendado por aplicar", "1 ajuste recomendado se desactivó", "Ver 1 ajuste sin activar".

### 3.4 First run vs returning

| | First run | Returning |
|---|---|---|
| Hero | State 3 | State 5; state 1 while playing; state 4 after drift |
| Siguientes pasos | Usually three rows: Arranque, Limpieza, Apps | Hidden unless something new appeared (space to free, a new startup program) |
| Por hacer a mano | Whatever the analyzer detects | Same, until it is no longer detected |
| Onboarding | None. No welcome dialog, no tour: the hero and Siguientes pasos are the guide | n/a |

**Siguientes pasos rows** — shown when the condition holds, in this priority, three at most. The data is computed in the background after the analysis; a row appears when its number is ready (no placeholders).

| Row title | Fact | Condition | Goes to |
|---|---|---|---|
| Revisa qué arranca con Windows | {n} programas que conviene desactivar | At least one enabled startup program advised "desactivar" | Arranque |
| Libera espacio en disco | {tamaño} recuperables | Default cleanup selection is 1 GB or more | Limpieza |
| Quita apps que no usas | {n} apps preinstaladas sugeridas | At least one | Apps |
| Office trabaja siempre de fondo | Puedes dejarlo en reposo | Click-to-Run Office installed, level Normal | Apps › Office |

### 3.5 Manual recommendations vs automatable ones

- **Automatable findings are not separate to-dos.** They are tweaks: they appear in the hero's "Lo más importante" line and the hero button fixes them. No per-finding "Corregir" buttons; they would compete with the primary action.
- **Findings solved elsewhere in the app** (disk space, startup programs) are Siguientes pasos rows. "Heavy apps open" is not listed: Game Boost is already the hero action.
- **Manual findings** go to "Por hacer a mano". Row = severity label, title, one line, a tag naming where it is done (`BIOS`, `Driver`, `Hardware`, `Router`), chevron. Expanded: numbered steps, caveat, how to verify, and the text button "Copiar pasos" (BIOS steps cannot be read while inside the BIOS). No button pretends to automate. The row disappears when the analyzer stops detecting the problem.
- **Advice the analyzer cannot verify** goes to "Consejos", collapsed.
- **Passed checks** go to "Comprobaciones correctas", collapsed, title only.
- Severity: a small text label before the title, only "Crítico" or "Importante". Suggestions carry no label. No caps, no colored stripes.

**Findings: classification and new copy**

| Analyzer finding | Goes to | Title | One line |
|---|---|---|---|
| RAM below its rated speed | Por hacer a mano · BIOS · Importante | La RAM funciona a {actual} MHz y admite {nominal} MHz | Activa el perfil DOCP o XMP en la BIOS. Mejora moderada en los FPS mínimos. |
| Generic NIC driver | Por hacer a mano · Driver · Importante | La tarjeta de red usa un driver genérico de {año} | Instala el driver oficial del fabricante y vuelve a aplicar los ajustes de Red. |
| Wi-Fi in use | Por hacer a mano · Hardware · Importante | El PC está conectado por Wi-Fi | Un cable Ethernet reduce el ping y, sobre todo, sus picos. |
| Game installed on an HDD | Por hacer a mano · Hardware · Crítico | {Juego} está instalado en un disco duro | Muévelo al SSD: carga más rápido y con menos tirones. |
| Monitor below its maximum Hz | Hero (tweak refresh-max) | n/a | n/a |
| Fortnite in windowed mode | Hero (tweak fortnite-ini) | n/a | n/a |
| Low free space on C: | Siguientes pasos › Limpieza | Libera espacio en disco | Queda {n}% libre en C:. Deja al menos 15%. |
| Many startup programs | Siguientes pasos › Arranque | Revisa qué arranca con Windows | {n} programas que conviene desactivar |
| Heavy apps open | Not listed (Game Boost) | n/a | n/a |
| BIOS two or more years old | Consejos | La BIOS es de {año} | Una versión más nueva puede mejorar la estabilidad de la RAM. Búscala en la web del fabricante. |
| VBS on | Consejos | La integridad de memoria está activa | Cuesta algo de rendimiento. TweakLedger no la desactiva porque Valorant puede exigirla. |
| Windows 10 | Consejos | Windows 10 ya no recibe soporte general | Tu PC es compatible con Windows 11. No es urgente, pero tenlo en cuenta. |
| X3D processor | Consejos | Curve Optimizer para el {procesador} | Un undervolt desde la BIOS baja la temperatura y sostiene la frecuencia. Opcional y avanzado. |
| Peripherals and router | Consejos | Mouse a 1000 Hz y router con SQM | Conecta el mouse a un USB trasero y activa SQM o QoS en el router. |
| In-game settings | Consejos | Ajustes dentro de los juegos | Reflex activado, VSync apagado y pantalla completa en Fortnite y Valorant. |
| RAM at rated speed | Comprobaciones correctas | RAM a {n} MHz, su velocidad nominal | none |
| Primary monitor at maximum | Comprobaciones correctas | Monitor principal a {hz} Hz, su máximo | none |
| Game on an SSD | Comprobaciones correctas | {Juego} está en un SSD | none |
| VBS off | Comprobaciones correctas | Integridad de memoria desactivada | none |

Expanded steps for two of the manual items, as examples (the long explanations of the findings move here and into Consejos):

*RAM*
1. Reinicia el PC y pulsa Supr o F2 al encender.
2. Busca el perfil de memoria (XMP, DOCP o EXPO, según la marca de la placa) y elige el de {nominal} MHz.
3. Guarda y sal con F10.
- Caveat: {nominal} MHz no está garantizado con todas las combinaciones de módulos. Si el PC no arranca o da errores, prueba una velocidad más baja.
- Verify: Comprueba la estabilidad con TestMem5 u OCCT durante 30 a 60 minutos.

*Driver de red*
1. Descarga el driver de {adaptador} desde la web de su fabricante o la de tu placa.
2. Instálalo y reinicia el PC.
3. Abre TweakLedger y aplica de nuevo los ajustes de Red.

### 3.6 What is cut from today's Panel

| Today | Now |
|---|---|
| Six hardware cards above the fold | One collapsed row "Tu equipo": a two-column list (Procesador, Tarjeta gráfica, Memoria, Monitores, Red, Discos, Windows, Plan de energía, Fortnite, Valorant) |
| Buttons "Analizar de nuevo" and "Guardar informe" | Overflow menu; the analysis runs by itself at launch |
| Bar "Optimización recomendada aplicada: 2 de 19" | Merged into the hero score |
| Caps badges (IMPORTANTE) and colored stripes | A small sentence-case label, only for Crítico and Importante |
| "OK" findings mixed in the list | Collapsed under "Comprobaciones correctas" |
| Paragraph-long findings | One line; steps on expand |
| Status strip "Listo", admin indicator | Removed; a banner appears only when not elevated |

### 3.7 States

| State | What the page shows |
|---|---|
| Loading | Hero state 0 with a skeleton score; the other sections appear as their data arrives |
| Analysis failed | Hero: "No se pudo analizar el equipo." Button: Reintentar. The other pages keep working |
| Some data missing | Show what exists. Never print "desconocido" rows |

---

## 4. Game Boost

**Decision.** One state card with the on/off button, one line of three options, and a list of open apps where each app has a 3-way control: Cerrar, Limitar, Ignorar. Apps TweakLedger does not know default to Ignorar. Protected processes are hidden behind one line.

**Why.** Game Boost is pressed before every session: the page must show at a glance what will happen and must never touch anything the user did not choose.

### 4.1 Page outline (top to bottom)

1. Header.
2. **State card** — the primary region: state icon, headline, summary line, the button.
3. **Opciones**: three checkboxes on one line (they wrap on a narrow window), each with a short helper.
4. **Apps abiertas · {n}**: header with the link "Usar sugerencias" and a refresh icon (tooltip "Actualizar lista"). Then the rows.
5. Two collapsed lines: saved rules for apps that aren't open; protected processes.
6. Footnote: "Fortnite, Valorant, Vanguard y Easy Anti-Cheat nunca se tocan."

Removed from today's page: the disabled checkbox, the separate "Desactivar" and "Actualizar lista" buttons, the "Nota" column, the log box, the tip text.

```
Game Boost
Prepara el PC antes de jugar y déjalo como estaba al terminar

+------------------------------------------------------------------------+
| ( )  Game Boost está desactivado                                       |
|      Al activarlo: cerrará 2 apps, limitará 6 y usará el plan de       |
|      alto rendimiento.                          [Activar Game Boost]   |
+------------------------------------------------------------------------+
OPCIONES  [x] Plan de alto rendimiento al jugar   [x] Vaciar la caché DNS
          [ ] Liberar RAM de apps en segundo plano
APPS ABIERTAS · 14                                  Usar sugerencias  (r)
  Google Chrome         18 procesos · 2,40 GB    [ Cerrar | LIMITAR | Ignorar ]
  Visual Studio Code    12 procesos · 1,60 GB    [ Cerrar | LIMITAR | Ignorar ]
  Discord                5 procesos · 1,10 GB    [ Cerrar | Limitar | IGNORAR ]
  Roblox                 1 proceso · 350 MB      [ CERRAR | Limitar | Ignorar ]
> Mostrar 8 procesos pequeños
> 3 reglas guardadas para apps que no están abiertas
> 20 procesos protegidos que Game Boost nunca toca
Fortnite, Valorant, Vanguard y Easy Anti-Cheat nunca se tocan.
```

### 4.2 States

| State | Card headline | Summary line | Button | App list |
|---|---|---|---|---|
| Inactive | Game Boost está desactivado | Al activarlo: cerrará {c} apps, limitará {l} y usará el plan de alto rendimiento. | Activar Game Boost (primary) | Editable |
| Activating | Activando Game Boost… | The current step, for example "Cerrando Roblox…" | Disabled, with spinner | Locked; each row shows a spinner, then its result |
| Active | Game Boost está activo | Desde las {hora} · {c} apps cerradas · {l} limitadas · plan de alto rendimiento | Desactivar (neutral style, so the active state does not look like a call to action); link "Aplicar de nuevo" | Locked; each row shows its result |
| Active with problems | Game Boost está activo, con {n} avisos | Same, plus the link "Ver detalles" | Same | Failed rows show the reason |
| Deactivating | Desactivando Game Boost… | none | Disabled | Locked |

- **Inactive summary** is composed from what will really happen. Start with "Al activarlo: " and join only the parts that apply: `cerrará {c} apps`, `limitará {l}`, `usará el plan de alto rendimiento`, `vaciará la caché DNS`, `liberará RAM`. If nothing applies: "Al activarlo no cambiará nada. Elige una acción para alguna app o marca una opción." and the button is disabled.
- **While active**, muted text under the card: "Al desactivarlo vuelve tu plan de energía y las apps limitadas recuperan su prioridad. Las apps cerradas no se abren de nuevo."
- **Persistence.** If TweakLedger is closed while Game Boost is active, the next launch opens in the Active state ("Desde ayer a las {hora}"), here and in the Inicio hero.
- **Aplicar de nuevo** re-runs the saved rules for apps opened since activation.
- The nav item shows a dot while active.

### 4.3 The 3-way control and its defaults

Row = app name (the file description when there is one, for example "Google Chrome"; otherwise the process name), second line `{n} procesos · {memoria}` (emphasize memory from 1 GB up), then the segmented control.

| Action | Effect | Tooltip |
|---|---|---|
| Cerrar | Closes the app when Game Boost turns on | Cierra la app al activar Game Boost. Guarda tu trabajo antes. |
| Limitar | Lowers its CPU priority and confines it to the last cores; undone on deactivation | La deja abierta con prioridad baja y en los últimos núcleos. El juego usa el resto. |
| Ignorar | Nothing | Game Boost no la toca. |

**Defaults** the first time an app is seen. After that, the user's choice per process name is remembered.

| Default | Applies to | Reason |
|---|---|---|
| Cerrar | Only the short list already in settings: Roblox, OneDrive, Tu Teléfono, Skype, Teams | Another game competes for the GPU; sync and chat clients wake up mid-match |
| Limitar | Known heavy background apps: browsers (chrome, msedge, firefox, brave, opera), development tools (Code, node, MongoDBCompass, docker), launcher helpers (steam, steamwebhelper, EpicWebHelper) | They keep working; the game gets the other cores |
| Ignorar | Everything else: voice, audio, capture, overlay and VPN apps (Discord, Spotify, OBS, NVIDIA Broadcast, NordVPN) and **every unknown app** | Limiting them can break voice, audio or the connection. Never touch what we do not know |

- "Usar sugerencias" resets all rows to these defaults (toast "Sugerencias aplicadas" with Deshacer).
- Sorted by memory, descending. A row does not move when its action changes.
- Listed: apps that have a window or use 150 MB or more. The rest sit behind "Mostrar {n} procesos pequeños".
- While active, the control is replaced by the result: `Cerrada`, `Limitada`, `Sin cambios`; in danger style `No se pudo cerrar` or `No se pudo limitar`, with the reason on expand.

### 4.4 Protected processes

- **Hidden.** They aren't rows. One collapsed line under the list: "{n} procesos protegidos que Game Boost nunca toca". Expanded, it is a plain read-only list grouped by reason (Juegos y anti-cheat, Sistema de Windows, Drivers y audio, Seguridad) with no controls.
- The footnote names the four the user cares about.
- Rules saved for apps that aren't running: second collapsed line "{n} reglas guardadas para apps que no están abiertas"; expanded, each rule can be changed or forgotten.

### 4.5 Options

| Checkbox | Helper | Default |
|---|---|---|
| Plan de alto rendimiento al jugar | Vuelve a tu plan al desactivar Game Boost. | On |
| Vaciar la caché DNS | Ayuda si un juego no conecta. No baja el ping. | On |
| Liberar RAM de apps en segundo plano | Útil con 16 GB o menos. | On with 16 GB of RAM or less; otherwise off |

Saved the moment they change; no apply button. Locked while active.

### 4.6 Confirmation

- No dialog when nothing will be closed.
- Dialog D7 **only when Game Boost is about to close an app it has never closed before**: the first activation, or after the user sets a new app to Cerrar. The dialog lists every app that will be closed. Confirming remembers them; later activations with the same apps are silent. No "do not ask again" checkbox and nothing to manage in settings.
- The same rule applies when activating from the Inicio hero.

### 4.7 Other states

| State | What the page shows |
|---|---|
| List loading | Four skeleton rows |
| No other apps open | No hay otras apps abiertas. Game Boost solo aplicará las opciones marcadas. |
| List could not be read | No se pudo leer la lista de apps. Button: Reintentar |
| An action failed | Card in "con avisos" state; the failed rows show the reason; nothing is retried by itself |
| Not elevated | Banner; the button is disabled |

---

## 5. Limpieza and Apps

### 5A. Limpieza

**Decision.** The page scans by itself, pre-checks only what is safe, shows one total and one button. Cleaning always asks once.

**Why.** Deleting files is permanent, so it is never silent; nothing before that step needs a decision.

**Outline (top to bottom)**

1. Header; refresh icon (tooltip "Analizar de nuevo").
2. **Summary strip** — the primary region: the total of the current selection, a caption, the primary button.
3. List in three groups. Row = checkbox, name, one line, size at the right. Expand shows what is included (folders, age rule).
4. Cross-link card, only while hibernation is on: "¿Necesitas más espacio? Quitar la hibernación libera unos {tamaño}." Button: Ver en Optimizar.
5. Footnote: "Prefetch no se limpia: borrarlo empeora los tiempos de carga."

**Groups and defaults** (names and lines in table 10.5)

| Group | Targets | Default |
|---|---|---|
| Seguro de borrar | temp-user, temp-win, wu-cache, do-cache, wer, dumps, game-logs, cbs-logs | Checked |
| Con precaución | thumbs, dx-shaders, nv-shaders, recycle | Unchecked; the row line states the consequence |
| Mantenimiento del disco | trim (checked), dism (unchecked) | They have no size and do not add to the total |

Inside a group, sort by size, descending. A target with nothing to clean shows "Vacío", is unchecked and disabled, and goes to the end of its group.

**Summary strip states**

| State | Big text | Caption | Button |
|---|---|---|---|
| Scanning | Calculando espacio… | none | Disabled |
| Ready | {tamaño} para liberar | {n} categorías seleccionadas | Limpiar {tamaño} |
| Only maintenance selected | Sin archivos que borrar | Solo tareas de mantenimiento | Ejecutar mantenimiento |
| Nothing selected | Nada seleccionado | none | Disabled |
| Running | Limpiando… | none | Disabled; rows update live |
| Done | {tamaño} liberados | Se omitieron {n} archivos en uso (only if any) | Returns after the automatic re-scan |
| Nothing worth cleaning (under 100 MB) | Tu disco ya está limpio | No hay nada que valga la pena borrar. | Analizar de nuevo (secondary) |
| Scan failed | No se pudo calcular el espacio. | none | Reintentar |

**Flow.** Open the page (scan starts) → adjust checks if wanted → "Limpiar {tamaño}" → dialog D3, always → activity bar `Limpiando {i} de {N} · {nombre}`, each finished row shows `Liberado {tamaño}` → result in the strip and in the activity bar → automatic re-scan.

**Confirmation.** D3 every time. It adds one notice per sensitive item selected: Papelera de reciclaje, shader caches, component cleanup.

### 5B. Apps

**Decision.** Two tabs, "Preinstaladas" and "Office". In Preinstaladas nothing is pre-checked; "Seleccionar sugeridas" checks the recommended ones; removing always asks once. Office offers three reversible levels as radio cards, and uninstalling is a separate action below a divider.

**Why.** TweakLedger cannot undo a removal, so the selection is the user's; and Office's reversible states must not look like its one-way action.

The tab bar is hidden when Click-to-Run Office isn't installed.

**Preinstaladas — outline**

1. Intro line: "Quitar una app no se puede deshacer desde TweakLedger. Puedes instalarla de nuevo desde Microsoft Store."
2. List header: "{n} apps instaladas". Button: Seleccionar sugeridas.
3. Groups: "Sugeridas para quitar" (promotional games, Bing apps, Mixed Reality, Skype and the like) and "Opcionales" (useful to some people). Row = checkbox, app name, one line saying what it is, size when known.
4. Collapsed line: "{n} apps protegidas: Xbox y Gaming Services, que los juegos de Microsoft Store necesitan." Expanded = read-only list.
5. Selection bar (sticky, only with a selection): `{n} apps seleccionadas` — button `Quitar {n} apps` in danger style. This is the page's primary action.

**Flow.** List loads → user selects → "Quitar {n} apps" → dialog D4, always → activity bar `Quitando {i} de {N} · {app}` → removed rows leave the list → result "{n} apps quitadas". A row that failed stays, with "No se pudo quitar: {motivo}".

The Cortana row adds in its detail: "Si solo quieres que deje de ejecutarse, usa el ajuste Cortana desactivada en Optimizar." (link).

| State | What the tab shows |
|---|---|
| Loading | Buscando apps instaladas… with skeleton rows |
| Nothing left to remove | No quedan apps preinstaladas que convenga quitar. |
| List could not be read | No se pudo leer la lista de apps. Button: Reintentar |

**Office — outline**

1. The detected product, one line: for example "Microsoft 365 · versión {v}".
2. "Estado de Office": three radio cards. The current level carries the tag "Actual".
3. Button "Aplicar cambio", enabled only when the selected card differs from the current level. Primary action of the tab.
4. Divider. Below it, the one-way action: label, one line, button "Desinstalar Office" in danger style.

| Option | Line under the label | Tag | Confirmation |
|---|---|---|---|
| Normal | Office funciona como siempre, con su servicio y sus tareas siempre activos. | none | None |
| En reposo | Office funciona, pero su servicio y sus tareas dejan de estar activos todo el tiempo. Puede tardar un poco más en abrir y se actualiza cuando lo usas. | Reversible | None |
| Desactivado | Las apps de Office no abren hasta que lo reactives. Tus documentos no se tocan. | Reversible | Dialog D5 |
| Desinstalar Office (action) | Abre el desinstalador oficial de Microsoft. TweakLedger no puede deshacerlo. | none | Dialog D6 |

- Moving to En reposo or back to Normal: no dialog; activity bar, then a toast.
- Office apps open when choosing Desactivado: D5 shows "Cierra {apps} para continuar." and its primary button stays disabled until they are closed.
- After the uninstaller is launched: activity bar result "Se abrió el desinstalador de Microsoft. Sigue sus pasos." The tab re-reads the state the next time it is shown.
- En reposo and Desactivado appear in Historial › Cambios like any reversible change; "Revertir" there returns to Normal.

---

## 6. Arranque

**Decision.** Two tabs: "Programas" (one switch per program) and "Servicios" (Automático or Manual per service). Both apply instantly. The recommendation is expressed by grouping, with the reason as the second line of the row. Locked programs are listed last with a lock and the reason; locked services are collapsed into one line.

**Why.** It is the same mechanism as Task Manager: instant and trivially reversible, so no staging and no dialogs; grouping shows the advice without a column of colored text.

### 6.1 Programas

1. Intro: "Los cambios se aplican al instante y se notan en el próximo arranque de Windows."
2. Groups in this order; empty groups are omitted:
   - **Conviene desactivar** — enabled programs advised to disable. Header button: Desactivar sugeridos.
   - **Activos** — enabled, with optional or no advice.
   - **Desactivados** — switched off.
   - **Protegidos** — locked. A lock icon in place of the switch, muted text, the reason as the second line.
3. Row = switch (on means it starts with Windows), program name, advice line. Expand: Origen and Comando (today's two technical columns).

- **Recommendations:** the verdict is the group; the reason is the second line (strings in 9.11). Programs without advice show "Sin recomendación."
- **Locked items are shown, not hidden:** there are only a couple and users look for them (Vanguard). They aren't interactive.
- A row changes group only the next time the page is shown, never under the pointer.
- Feedback: the switch flips at once; toast "{Programa} ya no arranca con Windows" with Deshacer. "Desactivar sugeridos" switches them all; toast "{n} programas ya no arrancan con Windows" with Deshacer. On failure the switch returns and the row shows "No se pudo cambiar: {motivo}".

### 6.2 Servicios

1. Intro: "En manual, el servicio se inicia solo cuando su programa lo necesita."
2. Row = display name, advice line, running state as muted text (`En ejecución` or `Detenido`), segmented control `Automático | Manual`. Expand: service name and path.
3. The Office Click-to-Run service has no control here; its line reads "Se gestiona en Apps › Office" and links there.
4. Collapsed line: "{n} servicios protegidos: drivers, audio, seguridad y anti-cheat." Expanded = read-only list.

- Feedback: a brief spinner on the row; toast "{Servicio} pasa a inicio manual" with Deshacer.
- Service changes are recorded in Historial › Cambios as one row, "Servicios cambiados en Arranque".

### 6.3 States

| State | What the tab shows |
|---|---|
| Loading | Skeleton rows |
| No startup programs | Ningún programa arranca con Windows. |
| No third-party services | No hay servicios de terceros que arranquen solos. |
| List could not be read | No se pudo leer la lista. Button: Reintentar |
| Not elevated | Banner; service controls disabled (program switches for the current user still work) |

---

## 7. Historial

**Decision.** Tab "Cambios": one row is one change TweakLedger made that is still in effect and can be reverted (a tweak, the services changed in Arranque, an Office level). Tab "Registro técnico": the log. Revert one from its row; revert everything from the header.

**Why.** The user comes here to undo something or to find out what happened, and both start from "what did TweakLedger do".

### 7.1 Cambios

1. Header line: "{N} cambios activos". Right: button "Revertir todo" (secondary, danger text) and the overflow "Más opciones" (Crear punto de restauración de Windows; Abrir carpeta de respaldo).
2. Intro, muted: "TweakLedger guarda el valor original antes de cada cambio. Revertir lo restaura."
3. List grouped by date: `Hoy`, `Ayer`, `Esta semana`, `Anteriores`. Row = short title, meta line `{hora o fecha} · {n} valores guardados`, button "Revertir". Expand: the saved original values (type, target, original value), read-only.
4. Row flags when they apply: `Se activa al reiniciar`; `Ya no está activo` (drift: the row still offers Revertir, and its detail offers "Activar de nuevo").

**What is not a row:** native settings (nothing to undo), startup program switches (Windows' own mechanism; change them in Arranque), cleanups and removed apps (cannot be undone; they are in Registro técnico).

**Revert one.** "Revertir" runs at once: activity bar, then toast "Revertido: {título}", and the row leaves the list. Dialog D2a appears only when that revert cuts the network. If it needs a restart, the result says so (8.5).

**Revert all.** "Revertir todo" opens the review dialog in its revert form (D2b), then the activity bar, then the result.

**No multi-select.** One or all. To revert a few, use the switches in Optimizar.

### 7.2 Registro técnico

1. Filter (segmented): `Todo · Avisos y errores`. Buttons: Copiar registro, Abrir carpeta.
2. List, newest first, grouped by day: time, level icon, message. It updates live while a task runs.
3. Every permanent action (cleanup, quitar apps, desinstalar Office) writes one summary line, so there is always a trace of what cannot be undone.

"Ver detalles" in the activity bar opens the details dialog (8.4); its button "Abrir registro" lands here.

### 7.3 States

| State | What the tab shows |
|---|---|
| Cambios, empty | Aún no hay cambios. Cuando apliques ajustes aparecerán aquí, listos para revertir. |
| Registro técnico, empty | El registro está vacío. |
| Backup file unreadable | No se pudo leer el respaldo de cambios. Button: Abrir carpeta |
| Task running | "Revertir" and "Revertir todo" disabled |

---

## 8. Feedback patterns

**Decision.** Four levels of feedback chosen by consequence: nothing, toast, inline bar, modal. A modal confirmation exists only for the four cases M1 to M4. Progress and results of every task appear in one activity bar at the bottom of the window.

**Why.** Minimal interruption, never silent about loss.

### 8.1 The four levels

| Level | What it is | Use it when |
|---|---|---|
| Nothing | The control itself shows the new state | The effect is visible in place and nothing ran on the system: staging a switch, checking a box, choosing a Game Boost action or option, changing tab, expanding a row |
| Toast | One short line at the bottom center of the content. Leaves after 4 s (6 s when it has an action). One at a time; a new one replaces the old one | An **instant, reversible** action just finished: startup switch, service mode, discard staged changes, copy, report saved, Game Boost off. May carry one action, usually Deshacer |
| Inline bar | Persistent, part of the page, never blocks | Page bar: staged changes or a selection awaiting a decision. Banner: a condition that stays true. Activity bar: a task is running or has just reported. Row message: this row failed |
| Modal | Blocks until answered | Only M1 to M4 |

### 8.2 When a modal confirmation appears

| Rule | The action… | Dialogs |
|---|---|---|
| M1 | cannot be undone from TweakLedger | Limpiar (D3), Quitar apps (D4), Desinstalar Office (D6) |
| M2 | interrupts something that may be in use right now | Game Boost closing an app for the first time (D7), Desactivar Office (D5), a single revert that cuts the network (D2a), Reiniciar Windows (D8) |
| M3 | commits a batch of system tweaks | Review dialog (D1), Revertir todo (D2b) |
| M4 | would lose or break something by leaving | Closing with staged changes (D9), closing during a task (D10) |

- **Never a modal for:** success, information, the failure of one row, restart reminders, anything instant and reversible.
- A modal opens only as the direct result of a click. TweakLedger never raises one by itself (the single exception is D11, an unexpected exception).
- **Guarantee for permanent actions (M1).** Before: the dialog names what will be lost. During: the activity bar. After: a result line saying what was removed, plus one line in Registro técnico.

### 8.3 Situation → pattern

| Situation | Pattern |
|---|---|
| Flip a tweak switch | Nothing: the row is marked as staged and the pending bar appears |
| Revisar y aplicar, Aplicar recomendados, Volver a aplicar | Modal D1 |
| Tweaks being applied | Activity bar, rows update live |
| Batch finished, no restart needed | Activity bar result; hides after 6 s |
| Batch finished, restart needed | Activity bar result; stays; Reiniciar ahora, Más tarde |
| Batch finished with failures | Activity bar result; stays; Ver detalles. Failed rows carry a row message |
| Discard staged changes | Toast with Deshacer |
| Startup switch, Desactivar sugeridos, service mode | Toast with Deshacer |
| Revert one from Historial | Activity bar, then toast. Modal D2a only if it cuts the network |
| Revertir todo | Modal D2b, then activity bar |
| Limpiar | Modal D3, then activity bar and the summary strip |
| Run TRIM only | No modal (nothing is deleted); activity bar |
| Quitar apps | Modal D4, then activity bar |
| Office to En reposo or Normal | Activity bar, then toast |
| Office to Desactivado | Modal D5, then activity bar, then toast |
| Desinstalar Office | Modal D6, then an activity bar note |
| Activate Game Boost, nothing new to close | Nothing extra: the card changes state |
| Activate Game Boost, an app will be closed for the first time | Modal D7 |
| Deactivate Game Boost | The card changes state; toast |
| Change a Game Boost action or option | Nothing |
| Copy steps, log or details; save the report | Toast |
| Create a restore point by hand | Activity bar: progress, then result |
| Not elevated | Banner on every page |
| Restart pending | Sidebar pill; banner on Inicio |
| A list failed to load | Error state in place of the list, with Reintentar |
| Unexpected exception | Modal D11 |
| Close with staged changes; close during a task | Modal D9; modal D10 |

### 8.4 Progress

| Duration | Display |
|---|---|
| Under 1 s | No progress. The control shows the new state; a toast only if the effect is not visible in place |
| 1 to 10 s, one step | The control that started it shows a spinner and is disabled. Activity bar with text, indeterminate |
| A batch, or more than 10 s | Activity bar, determinate: `{verbo} {i} de {N} · {nombre}` with a thin progress line. The rows on the page update live |
| Long steps of unknown length (restore point, component cleanup) | Activity bar, indeterminate, with the expected duration in the text |

**Activity bar.** Icon (spinner, check, warning or error), one line of text, optional thin progress line, up to two actions at the right, and a close button only in the result state.

- It is part of the shell, so progress stays visible while the user changes pages.
- While a task runs, every control that would start another task is disabled, with the tooltip "Espera a que termine la tarea en curso." Reading and navigating stay available.
- Results: a clean success hides after 6 s. Anything with a restart, a failure or a skipped item stays until the user closes it or acts.
- Optional: "Detener" for batches of four steps or more. It stops after the current step; what is already done stays done and is listed in the result. Never offered while the restore point is being created.

### 8.5 Errors

| Scope | Display |
|---|---|
| One row failed (tweak, app, startup program, service, Game Boost action) | The control returns to the real state. Danger line under the title: `No se pudo {acción}: {motivo}`, with Reintentar. It stays until the next successful attempt |
| A task finished with some failures | Activity bar, warning style: "{ok} de {N} cambios aplicados. {f} no se pudieron aplicar." with Ver detalles |
| A whole task failed | Activity bar, danger style: "No se pudo completar la tarea." with Ver detalles |
| A list could not load | Error state in place of the list, with Reintentar |
| Unexpected exception | Modal D11 |

- **Details dialog (D12),** opened by "Ver detalles": the title is the result sentence; one line per item with icon, short title and a plain-language reason; buttons Copiar detalles, Abrir registro, Cerrar.
- **Copy rules.** Say what happened and what to do next. Exception names and codes go to the details and the log, never to the main line. Never blame the user. Errors are never toasts: they must not disappear on their own.

| Known cause | Reason text |
|---|---|
| A game was running | El juego estaba abierto. Ciérralo y vuelve a intentarlo. |
| The game's settings file is marked read-only | El archivo de ajustes es de solo lectura. Quita esa marca en sus propiedades. |
| The game's settings file was not found | No se encontró el archivo de ajustes del juego. Ábrelo una vez y ciérralo. |
| The safety copy could not be saved | No se pudo guardar la copia de seguridad, así que no se cambió nada. |
| The NVIDIA driver has no profile for the game | El driver de NVIDIA no trae un perfil para este juego. Actualiza el driver. |
| Not elevated | Hacen falta permisos de administrador. |
| The driver does not expose the setting | El driver de la tarjeta no ofrece esta opción. |
| Windows Update is installing | Windows Update está instalando algo. Inténtalo más tarde. |
| File in use | El archivo está en uso. Cierra el programa y vuelve a intentarlo. |
| Unknown | Windows rechazó el cambio. Revisa los detalles en el registro. |

### 8.6 Restart

1. TweakLedger never restarts Windows by itself and never opens a restart dialog on its own.
2. When a finished task leaves changes that need a restart, the activity bar result stays: "{N} cambios aplicados. {r} se activan al reiniciar Windows." Actions: Reiniciar ahora, Más tarde.
3. "Más tarde" closes the bar. From then on: the pill "Reinicio pendiente" in the sidebar footer, a banner on Inicio, and the tag "Se activa al reiniciar" on the affected rows.
4. "Reiniciar ahora" (bar, banner or pill) opens D8. Confirming restarts Windows.
5. The pending state clears by itself: store the time of the change and compare it with the last boot time at launch.

### 8.7 Dialog anatomy

- **Title** = verb + object. No question, no "¿Seguro?". **Body**: what will happen, in one or two sentences; then an optional list; then notices (only the ones that apply); then an optional checkbox.
- **Buttons** at the right: "Cancelar", then the action. The action label repeats the verb and object of the title. Never "Sí", "No", "Aceptar" or "OK".
- **Permanent or disruptive dialogs (D3 to D8):** the action button uses the danger style, the initial focus is on Cancelar, and Enter does not trigger the action.
- **Other dialogs:** initial focus on the action; Enter triggers it. Esc always cancels.
- One dialog at a time. A dialog never opens another dialog.

---

## 9. Microcopy

### 9.1 Voice

- Calm, concrete, second person "tú". Neutral Latin American Spanish.
- No exclamation marks, no words in capitals (acronyms excepted: CPU, GPU, RAM, USB, DNS, BIOS, FPS), no emoji, no "por favor".
- Sentence case everywhere: capital only on the first word and on proper nouns.
- Buttons: infinitive verb + object. Results: past participle ("17 cambios aplicados"). In progress: gerund + "…" ("Aplicando…").
- Say what happens, then the consequence. Give measured numbers; never promise FPS. When the effect is small or unproven, say so in those words.
- Always write both number forms: "1 cambio", "2 cambios". Never "(s)".
- Numbers, decimal separator and dates follow the Windows regional settings. Sizes: one decimal from 10 GB down to 1 GB ("12,5 GB"), none in MB ("350 MB"). Percent without a space ("10%"). Ranges in words ("de 1 a 2 minutos"). Dates: "Hoy, 21:04", "Ayer, 21:04", "18 nov 2026".
- Quotation marks “ ” only for literal names. The ellipsis is the single character "…".

### 9.2 Page titles and subtitles

See table 1.1 (title = nav label; subtitles are final and all under 70 characters).

### 9.3 Buttons and links (all 22 characters or fewer)

| Botón | Dónde se usa |
|---|---|
| Aplicar recomendados | Inicio hero, first run; Optimizar › Recomendados |
| Volver a aplicar | Inicio hero after drift |
| Activar Game Boost | Inicio hero when ready; Game Boost card |
| Desactivar Game Boost | Inicio hero while active |
| Desactivar | Game Boost card while active |
| Aplicar de nuevo | Game Boost card while active (link) |
| Usar sugerencias | Game Boost list header (link) |
| Cerrar apps y activar | Dialog D7 |
| Ver ajustes | Inicio hero (link) |
| Copiar pasos | Inicio, expanded manual item |
| Analizar de nuevo | Inicio overflow; Limpieza refresh and empty state |
| Guardar informe… | Inicio overflow |
| Descartar | Optimizar pending bar |
| Revisar y aplicar | Optimizar pending bar |
| Aplicar 45 cambios | Dialog D1. Pattern "Aplicar {N} cambios"; singular "Aplicar 1 cambio" |
| Revertir 45 cambios | Dialog D1 with reverts only; singular "Revertir 1 cambio" |
| Borrar búsqueda | Optimizar, search without results |
| Limpiar 100,5 GB | Limpieza strip; dialog D3. Pattern "Limpiar {tamaño}" |
| Ejecutar mantenimiento | Limpieza strip when only maintenance is selected |
| Ver en Optimizar | Limpieza hibernation card |
| Seleccionar sugeridas | Apps › Preinstaladas |
| Quitar 12 apps | Apps selection bar; dialog D4. Singular "Quitar 1 app" |
| Aplicar cambio | Apps › Office |
| Desactivar Office | Dialog D5 |
| Desinstalar Office | Apps › Office, one-way action |
| Abrir desinstalador | Dialog D6 |
| Desactivar sugeridos | Arranque › Programas |
| Revertir | Historial row; dialog D2a |
| Revertir todo | Historial header; dialog D2b |
| Activar de nuevo | Historial row detail after drift |
| Copiar registro | Historial › Registro técnico |
| Abrir carpeta | Historial › Registro técnico; toast "Informe guardado" |
| Reiniciar ahora | Activity bar; Inicio banner; dialog D8 |
| Más tarde | Activity bar restart result |
| Ver detalles | Activity bar results; Game Boost card |
| Copiar detalles | Dialog D12 |
| Abrir registro | Dialogs D11 and D12 |
| Detener | Activity bar (optional) |
| Reintentar | Error states; failed rows |
| Deshacer | Toasts |
| Reabrir con permisos | Not-elevated banner |
| Salir sin aplicar | Dialog D9 |
| Seguir aquí | Dialog D9 |
| Cancelar | Every confirmation dialog |
| Cerrar | Dialogs D11 and D12 |
| Entendido | Dialog D10 |

Menu items and disclosure lines (not buttons, no length limit): `Crear punto de restauración de Windows` · `Abrir carpeta de respaldo` · `Mostrar {n} procesos pequeños` · `{n} reglas guardadas para apps que no están abiertas` · `{n} procesos protegidos que Game Boost nunca toca` · `{n} ajustes no disponibles en este equipo` · `Consejos ({n})` · `Comprobaciones correctas ({n})` · `Tu equipo`.

### 9.4 Tabs and section headers

| Page | Tabs | Section headers |
|---|---|---|
| Inicio | none | Siguientes pasos · Por hacer a mano · Consejos · Comprobaciones correctas · Tu equipo |
| Game Boost | none | Opciones · Apps abiertas |
| Optimizar | Recomendados · Opcionales · Experimentales | Energía y CPU · Pantalla y GPU · Mouse y teclado · Red · Interfaz de Windows · Segundo plano · Juegos |
| Limpieza | none | Seguro de borrar · Con precaución · Mantenimiento del disco |
| Arranque | Programas · Servicios | Conviene desactivar · Activos · Desactivados · Protegidos |
| Apps | Preinstaladas · Office | Sugeridas para quitar · Opcionales · Estado de Office |
| Historial | Cambios · Registro técnico | Hoy · Ayer · Esta semana · Anteriores |

Strings are sentence case; whether headers render in small caps is the visual spec's call.

### 9.5 State, risk and other labels

| Group | Labels |
|---|---|
| Tweak state | Activo · Inactivo · Ya estaba así · Se desactivó · Parcial · Sin verificar · No disponible |
| Staged | Se activará · Se revertirá · Se completará |
| In progress | Aplicando… · Revirtiendo… |
| After a task | Se activa al reiniciar · No se pudo aplicar · No se pudo revertir · Omitido |
| Risk | Riesgo bajo · Riesgo medio · Riesgo alto |
| Impact (details only) | Impacto alto · Impacto medio · Impacto bajo |
| Restart | Requiere reinicio · No requiere reinicio |
| Level tag (search results) | Recomendado · Opcional · Experimental |
| Counters | {x} de {y} activos · {N} cambios pendientes · {N} cambios activos |
| Finding severity | Crítico · Importante |
| Manual item tag | BIOS · Driver · Hardware · Router |
| Game Boost result | Cerrada · Limitada · Sin cambios · No se pudo cerrar · No se pudo limitar |
| Limpieza row | Calculando… · Vacío · Liberado {tamaño} · Omitido |
| Arranque | En ejecución · Detenido · Automático · Manual · Sin recomendación. |
| Office | Actual · Reversible |

Mapping from the engine: `Risk.Seguro` → Riesgo bajo, `Risk.Moderado` → Riesgo medio, `Risk.Avanzado` → Riesgo alto. `Applied` with backup → Activo; `Applied` without backup → Ya estaba así; `NotApplied` → Inactivo; `Partial` → Parcial; `Unknown` → Sin verificar; `NotAvailable` → No disponible.

### 9.6 Empty, loading and error states

| Page | Loading | Empty | Error |
|---|---|---|---|
| Inicio | Analizando tu PC… | n/a | No se pudo analizar el equipo. |
| Game Boost | skeleton rows | No hay otras apps abiertas. Game Boost solo aplicará las opciones marcadas. | No se pudo leer la lista de apps. |
| Optimizar | skeleton rows | Ningún ajuste coincide con “{texto}”. | No se pudieron leer los ajustes. |
| Limpieza | Calculando espacio… | Tu disco ya está limpio. No hay nada que valga la pena borrar. | No se pudo calcular el espacio. |
| Arranque › Programas | skeleton rows | Ningún programa arranca con Windows. | No se pudo leer la lista. |
| Arranque › Servicios | skeleton rows | No hay servicios de terceros que arranquen solos. | No se pudo leer la lista. |
| Apps › Preinstaladas | Buscando apps instaladas… | No quedan apps preinstaladas que convenga quitar. | No se pudo leer la lista de apps. |
| Historial › Cambios | n/a | Aún no hay cambios. Cuando apliques ajustes aparecerán aquí, listos para revertir. | No se pudo leer el respaldo de cambios. |
| Historial › Registro técnico | n/a | El registro está vacío. | n/a |

Every error state carries the button "Reintentar" (Historial: "Abrir carpeta").

### 9.7 Dialogs

**D1 · Apply tweaks (review dialog)**
- Título: `Aplicar {N} cambios` · singular `Aplicar 1 cambio` · reverts only `Revertir {N} cambios`
- Texto: TweakLedger guarda el valor original de cada ajuste antes de cambiarlo.
- Grupos: `Se activará ({a})` · `Se revertirá ({r})` · overflow line `y {n} más`
- Avisos, only when true:
  - La conexión de red se cortará unos segundos.
  - La pantalla parpadeará un momento al cambiar de frecuencia.
  - Fortnite está abierto. Ciérralo antes de continuar o ese ajuste se omitirá.
  - {n} cambios se activarán cuando reinicies Windows. · singular: 1 cambio se activará cuando reinicies Windows.
  - Incluye {n} ajustes experimentales. Activa uno a la vez para saber cuál funciona.
- Casilla: Crear un punto de restauración de Windows antes
- Nota de la casilla: Recomendado para cambios grandes. Tarda de 1 a 2 minutos. · alternative: Ya hay un punto de restauración de hoy.
- Botones: Cancelar · Aplicar {N} cambios

**D2a · Revert one tweak** (only when it cuts the network)
- Título: Revertir este ajuste
- Texto: “{título}” volverá al valor que tenía tu PC. La conexión de red se cortará unos segundos.
- Botones: Cancelar · Revertir

**D2b · Revert all**
- Título: Revertir todos los cambios
- Texto: Se restaurarán los valores originales de {N} ajustes. Tu PC quedará como estaba antes de usar TweakLedger.
- Avisos, only when true:
  - La conexión de red se cortará unos segundos.
  - {n} cambios se completarán cuando reinicies Windows.
  - La limpieza y las apps que quitaste no se pueden deshacer.
- Botones: Cancelar · Revertir todo

**D3 · Clean**
- Título: `Limpiar {tamaño}`
- Texto: Se borrarán de forma permanente los archivos de {n} categorías. Los archivos en uso se omiten.
- Avisos, only when true:
  - Incluye la Papelera de reciclaje ({tamaño}). No podrás recuperar esos archivos.
  - Incluye la caché de sombreadores. Habrá tirones en las primeras partidas mientras se regenera.
  - La limpieza de componentes tarda de 5 a 15 minutos. Después no podrás desinstalar actualizaciones antiguas.
- Botones: Cancelar · Limpiar {tamaño}
- When only component cleanup is selected (no files): Título `Ejecutar mantenimiento`, only the third notice, action button `Ejecutar mantenimiento`.

**D4 · Remove apps**
- Título: `Quitar {n} apps` · singular `Quitar 1 app`
- Texto: Se quitarán de tu cuenta de Windows:
- Lista: app names, up to 8, then `y {n} más`
- Aviso: TweakLedger no puede deshacer esta acción. Si más adelante quieres alguna, instálala de nuevo desde Microsoft Store.
- Botones: Cancelar · Quitar {n} apps

**D5 · Disable Office**
- Título: Desactivar Office
- Texto: Word, Excel, PowerPoint y el resto de Office no abrirán hasta que lo reactives. Tus documentos no se tocan.
- Avisos: Puedes reactivarlo cuando quieras en Apps. · when Office apps are open: Cierra {apps} para continuar.
- Botones: Cancelar · Desactivar Office

**D6 · Uninstall Office**
- Título: Desinstalar Office
- Texto: Se abrirá el desinstalador oficial de Microsoft. TweakLedger no puede deshacer la desinstalación.
- Avisos:
  - Para volver a usar Office tendrás que instalarlo de nuevo con tu cuenta o tu licencia. Tus documentos no se borran.
  - Si solo quieres que deje de trabajar de fondo, elige En reposo.
- Botones: Cancelar · Abrir desinstalador

**D7 · Activate Game Boost** (only when an app will be closed for the first time)
- Título: Activar Game Boost
- Texto: Se cerrarán estas apps. Guarda tu trabajo antes de continuar.
- Lista: app names
- Aviso: Las apps cerradas no se abren de nuevo al desactivar Game Boost.
- Botones: Cancelar · Cerrar apps y activar

**D8 · Restart**
- Título: Reiniciar Windows
- Texto: Guarda tu trabajo antes de continuar. Se cerrarán todas las apps.
- Botones: Cancelar · Reiniciar ahora

**D9 · Close with staged changes**
- Título: `Tienes {N} cambios sin aplicar` · singular `Tienes 1 cambio sin aplicar`
- Texto: Si sales ahora se descartan. Tu PC queda como está.
- Botones: Salir sin aplicar · Seguir aquí (focused)

**D10 · Close during a task**
- Título: Hay una tarea en curso
- Texto: Espera a que termine antes de cerrar TweakLedger, para no dejar cambios a medias.
- Botón: Entendido

**D11 · Unexpected error**
- Título: Algo salió mal
- Texto: {mensaje en lenguaje claro} Los detalles quedaron en el registro.
- Botones: Abrir registro · Cerrar

**D12 · Details**
- Título: the result sentence, for example `15 de 17 cambios aplicados`
- Líneas: `{título}: {motivo}`
- Botones: Copiar detalles · Abrir registro · Cerrar

### 9.8 Toasts and activity bar

| Toast | Acción | Cuándo |
|---|---|---|
| {Programa} ya no arranca con Windows | Deshacer | Startup switch turned off |
| {Programa} vuelve a arrancar con Windows | Deshacer | Startup switch turned on |
| {n} programas ya no arrancan con Windows | Deshacer | Desactivar sugeridos |
| {Servicio} pasa a inicio manual | Deshacer | Service set to Manual |
| {Servicio} vuelve a inicio automático | Deshacer | Service set to Automático |
| Cambios descartados | Deshacer | Descartar in the pending bar |
| Sugerencias aplicadas | Deshacer | Usar sugerencias in Game Boost |
| Revertido: {título} | none | A single revert finished |
| Office está en reposo | none | Office level applied |
| Office está desactivado | none | Office level applied |
| Office volvió a su estado normal | none | Office level applied |
| Game Boost desactivado. Volvió tu plan de energía. | none | Deactivated (drop the second sentence when the plan option was off) |
| Informe guardado | Abrir carpeta | Report saved |
| Pasos copiados | none | Copiar pasos |
| Registro copiado | none | Copiar registro |
| Detalles copiados | none | Copiar detalles |

| Activity bar moment | Texto |
|---|---|
| Restore point | Creando punto de restauración de Windows… Tarda de 1 a 2 minutos. |
| Applying | Aplicando {i} de {N} · {título} |
| Reverting | Revirtiendo {i} de {N} · {título} |
| Verifying | Comprobando el resultado… |
| Cleaning | Limpiando {i} de {N} · {nombre} |
| Component cleanup | Limpiando componentes de Windows… Puede tardar de 5 a 15 minutos. |
| Removing apps | Quitando {i} de {N} · {app} |
| Office level | Cambiando el estado de Office… |
| Game Boost on | Activando Game Boost · {paso} |
| Stopping | Deteniendo después de este paso… |
| Applied | {N} cambios aplicados |
| Applied, restart needed | {N} cambios aplicados. {r} se activan al reiniciar Windows. |
| Applied with failures | {ok} de {N} cambios aplicados. {f} no se pudieron aplicar. |
| Reverted | {N} cambios revertidos |
| Cleaned | {tamaño} liberados |
| Cleaned, files skipped | {tamaño} liberados. Se omitieron {n} archivos en uso. |
| Apps removed | {n} apps quitadas |
| Apps removed with failures | {ok} de {n} apps quitadas. {f} no se pudieron quitar. |
| Restore point created | Punto de restauración creado |
| Restore point failed | No se pudo crear el punto de restauración. Los cambios se aplicaron igual y se pueden revertir desde Historial. |
| Office uninstaller opened | Se abrió el desinstalador de Microsoft. Sigue sus pasos. |
| Stopped by the user | Detenido. {ok} de {N} cambios aplicados. |
| Task failed | No se pudo completar la tarea. |

### 9.9 Banners and restart prompt

| Where | Texto | Acción |
|---|---|---|
| Every page, not elevated | TweakLedger se abrió sin permisos de administrador. Puedes ver el diagnóstico, pero los cambios fallarán. | Reabrir con permisos |
| Inicio, restart pending | Reinicia Windows para completar {r} cambios. · singular: Reinicia Windows para completar 1 cambio. | Reiniciar ahora |
| Sidebar footer pill | Reinicio pendiente | opens D8 |
| Activity bar after a task | {N} cambios aplicados. {r} se activan al reiniciar Windows. | Reiniciar ahora · Más tarde |
| Row tag until the restart | Se activa al reiniciar | none |

### 9.10 Helper lines, placeholders and tooltips

| Element | Texto |
|---|---|
| Search placeholder (Optimizar) | Buscar ajuste |
| Any control disabled by a running task | Espera a que termine la tarea en curso. |
| Icon button tooltips | Más opciones · Analizar de nuevo · Actualizar lista |
| Check mark on a native row | Ya estaba así en tu Windows |
| Lock icon | Protegido |
| Hero score label | ajustes recomendados activos |
| Optimizar, all recommended active | Todos los ajustes recomendados están activos. |
| Game Boost footnote | Fortnite, Valorant, Vanguard y Easy Anti-Cheat nunca se tocan. |
| Game Boost, under the card while active | Al desactivarlo vuelve tu plan de energía y las apps limitadas recuperan su prioridad. Las apps cerradas no se abren de nuevo. |
| Limpieza footnote | Prefetch no se limpia: borrarlo empeora los tiempos de carga. |
| Limpieza hibernation card | ¿Necesitas más espacio? Quitar la hibernación libera unos {tamaño}. |
| Apps › Preinstaladas intro | Quitar una app no se puede deshacer desde TweakLedger. Puedes instalarla de nuevo desde Microsoft Store. |
| Arranque › Programas intro | Los cambios se aplican al instante y se notan en el próximo arranque de Windows. |
| Arranque › Servicios intro | En manual, el servicio se inicia solo cuando su programa lo necesita. |
| Historial › Cambios intro | TweakLedger guarda el valor original antes de cada cambio. Revertir lo restaura. |
| Accessible name of a tweak switch | Activar {título} · Revertir {título} |
| Accessible name of nav badges | {N} cambios pendientes · Game Boost activo |

### 9.11 Arranque: advice lines (replace the strings in Startup.cs)

| Program matched | Group | Second line of the row |
|---|---|---|
| Seguridad de Windows | Protegidos | Seguridad de Windows. No se puede desactivar desde aquí. |
| Riot Vanguard | Protegidos | Riot Vanguard. Valorant lo necesita desde el arranque. |
| Roblox | Conviene desactivar | Queda en segundo plano y consume CPU y memoria. |
| Steam | Conviene desactivar | Ábrelo cuando vayas a jugar en Steam. |
| Epic Games Launcher | Conviene desactivar | Ábrelo solo cuando vayas a jugar. |
| Riot Client | Conviene desactivar | Se abre solo al iniciar Valorant. Vanguard sigue activo. |
| OneDrive | Conviene desactivar | Solo hace falta si sincronizas archivos con OneDrive. |
| Microsoft Edge | Conviene desactivar | Edge se precarga en segundo plano aunque no lo abras. |
| VPN clients | Conviene desactivar | Ábrela cuando la necesites. Mientras está conectada, sube el ping. |
| NVIDIA Broadcast | Conviene desactivar | Usa la GPU aunque no estés transmitiendo. |
| Spotify | Conviene desactivar | Ábrelo cuando quieras escuchar música. |
| Teams, Skype | Conviene desactivar | Ábrelo solo cuando lo necesites. |
| Discord | Activos | Opcional: desactívalo si no lo usas cada vez que enciendes el PC. |
| Logitech G HUB | Activos | Conviene mantenerlo: lo usan los perfiles, el DPI y las macros de Logitech. |
| Anything else | Activos | Sin recomendación. |

| Service matched | Second line of the row |
|---|---|
| Updaters | Actualizador. En manual, la app se actualiza al abrirla. |
| Development servers (Redis, MySQL, Postgres, Mongo, Docker) | Servidor de desarrollo. Pásalo a manual si no programas a diario. |
| VPN | En manual, la app de VPN lo inicia cuando la abres. |
| Steam | En manual funciona igual: Steam lo inicia cuando lo necesita. |
| Office Click-to-Run | Se gestiona en Apps › Office. |
| Anything else | Revisa si lo necesitas siempre activo. |
| Locked | Protegido: driver, audio, seguridad o anti-cheat. |

---

## 10. Rename tables

### 10.1 Rules used

- **Title:** the end state as a noun phrase, 40 characters or fewer, sentence case, no parentheses. Never starts with "Desactivar" or "Activar": next to a switch that reads as a double negative. The prefix "NVIDIA:" is used only for settings that live in the NVIDIA driver.
- **Benefit:** 95 characters or fewer, plain language, one or two short sentences. It states the size of the effect honestly; when a side effect is the main thing to know, it takes the second sentence.
- **Technical names** (registry values, service names, DSCP, MSI, HAGS) leave the title and stay in "Qué hace" (today's `Description`, shown on expand).
- **Palabras clave:** terms the search must still match now that the titles dropped the jargon. Add them to the searchable text of the tweak.
- **Tema** is the section header in Optimizar; **Nivel** is the tab.

### 10.2 Existing tweaks (all 35 in Catalog.cs)

| id | Título | Beneficio | Tema | Nivel | Palabras clave |
|---|---|---|---|---|---|
| power-plan | Plan de energía para juegos | Evita que la CPU aparque núcleos y que los USB entren en ahorro. Respuesta más constante. | Energía y CPU | Recomendado | alto rendimiento, core parking |
| mmcss | Menos CPU reservada para segundo plano | Reserva 10% de CPU para tareas de fondo en lugar de 20%. Efecto pequeño. | Energía y CPU | Recomendado | MMCSS, SystemResponsiveness |
| bcd-timers | Relojes del sistema por defecto | Quita relojes forzados por guías antiguas que añaden latencia. Si no hay, no cambia nada. | Energía y CPU | Recomendado | HPET, useplatformclock, useplatformtick |
| refresh-max | Monitores a su frecuencia máxima | Pone cada monitor en sus Hz más altos. Es de lo que más se nota en fluidez. | Pantalla y GPU | Recomendado | Hz, tasa de refresco |
| game-mode | Modo de juego de Windows | Windows prioriza el juego en primer plano y pausa Windows Update mientras juegas. | Pantalla y GPU | Recomendado | Game Mode |
| game-dvr | Xbox Game Bar sin grabación de fondo | Apaga la captura de clips en segundo plano, que usa GPU y disco. Win+G sigue funcionando. | Pantalla y GPU | Recomendado | Game DVR, captura |
| nv-shadercache | NVIDIA: caché de sombreadores sin límite | El driver conserva los sombreadores compilados: menos tirones tras cada parche o partida. | Pantalla y GPU | Recomendado | shader cache |
| nv-texfilter | NVIDIA: filtrado en alto rendimiento | Ganancia pequeña, cerca de 1%, sin diferencia visible a 1080p. | Pantalla y GPU | Recomendado | filtrado de texturas |
| mouse-accel | Mouse sin aceleración | Movimiento 1:1 en el escritorio y los menús. Dentro del juego la puntería no cambia. | Mouse y teclado | Recomendado | precisión del puntero |
| accessibility-keys | Sin avisos de teclas especiales | Pulsar Shift cinco veces deja de abrir una ventana en mitad de la partida. | Mouse y teclado | Recomendado | Sticky Keys, teclas de filtro |
| usb-power | USB sin ahorro de energía | Windows no apaga mouse, teclado ni auriculares USB para ahorrar. Evita microcortes. | Mouse y teclado | Recomendado | HID, suspensión selectiva |
| nic-power | Tarjeta de red sin ahorro de energía | El enlace no entra en reposo entre paquetes. La red se corta unos segundos al aplicarlo. | Red | Recomendado | EEE, Green Ethernet |
| nic-intmod | Red sin agrupar interrupciones | La tarjeta avisa de cada paquete al instante. Mejora de microsegundos, no de milisegundos. | Red | Recomendado | Interrupt Moderation |
| delivery-opt | Windows Update sin compartir subida | Windows deja de usar tu conexión para enviar actualizaciones a otros equipos. | Red | Recomendado | P2P, Optimización de distribución |
| visual-fx | Efectos visuales de Windows al mínimo | Quita transparencias y animaciones del escritorio. No sube los FPS dentro del juego. | Interfaz de Windows | Recomendado | Aero Peek, transparencia |
| suggestions | Sin anuncios ni apps instaladas solas | Quita sugerencias, apps promocionadas y la búsqueda web de Bing del menú Inicio. | Interfaz de Windows | Recomendado | publicidad, Bing |
| telemetry | Telemetría de Windows al mínimo | Detiene servicios y tareas de recopilación que causan picos de CPU y disco al azar. | Segundo plano | Recomendado | DiagTrack |
| services-extra | Sin servicios de mapas ni modo demo | Apaga mapas sin conexión y el modo demo de tienda. No toca Xbox, Store, audio ni red. | Segundo plano | Recomendado | MapsBroker, RetailDemo, TrkWks |
| fortnite-ini | Fortnite en pantalla completa sin VSync | Edita la configuración con copia de seguridad. También quita el desenfoque de movimiento. | Juegos | Recomendado | GameUserSettings |
| keyboard-repeat | Repetición de teclado más rápida | Una tecla mantenida se repite antes. No reduce la latencia de la primera pulsación. | Mouse y teclado | Opcional | repetición |
| qos-games | Tráfico de juego con marca prioritaria | Solo sirve si tu router respeta la marca DSCP. Muchos routers domésticos la ignoran. | Red | Opcional | QoS, DSCP 46 |
| fast-startup | Sin Inicio rápido de Windows | Cada encendido arranca limpio, sin arrastrar estado de drivers. Tarda unos segundos más. | Energía y CPU | Opcional | Fast Startup, hiberboot |
| bg-apps | Apps de la Store sin segundo plano | Correo, Tiempo y otras dejan de ejecutarse de fondo. Algunas no avisarán hasta que las abras. | Segundo plano | Opcional | apps en segundo plano |
| edge-bg | Edge y Chrome sin segundo plano | Se cierran del todo al cerrar la ventana. Mostrarán el aviso de navegador administrado. | Segundo plano | Opcional | Startup Boost |
| wsearch | Sin indexación de archivos | Menos picos de disco. Buscar dentro de archivos y en Outlook será más lento. | Segundo plano | Opcional | Windows Search |
| spooler | Sin cola de impresión | Solo si no imprimes: también deja de funcionar Imprimir a PDF. | Segundo plano | Opcional | Spooler, impresora |
| mem-compression | Sin compresión de memoria | Con mucha RAM, la CPU deja de gastar ciclos en comprimir memoria. Mejora pequeña. | Segundo plano | Opcional | MMAgent |
| bcd-dynamictick | Temporizador del sistema sin pausas | Hay quien nota fotogramas más estables, sin pruebas controladas. Sube el consumo en reposo. | Energía y CPU | Experimental | disabledynamictick |
| prio-sep | Turnos de CPU cortos y fijos | Cambia cómo Windows reparte la CPU con el primer plano. No hay mediciones serias a favor. | Energía y CPU | Experimental | Win32PrioritySeparation |
| hags | Programación de GPU por hardware | Efecto medido de 1% a 3%, a favor o en contra según el juego. Pruébalo de ambas formas. | Pantalla y GPU | Experimental | HAGS |
| nv-power | NVIDIA: máximo rendimiento siempre | La GPU no baja frecuencias: más consumo y calor. Con Reflex el beneficio es pequeño. | Pantalla y GPU | Experimental | modo de energía |
| msi-gpu | Interrupciones MSI en la tarjeta gráfica | NVIDIA suele activarlo solo. Reinstalar el driver puede deshacerlo. Pruébalo y mide. | Pantalla y GPU | Experimental | MSI mode |
| msi-nic | Interrupciones MSI en la tarjeta de red | Los drivers oficiales ya lo activan. Si te quedas sin red al reiniciar, revierte este ajuste. | Red | Experimental | MSI mode |
| prio-fortnite | Fortnite con prioridad alta de CPU | Beneficio no demostrado. Puede quitar tiempo a los hilos de audio y de entrada. | Juegos | Experimental | IFEO |
| prio-valorant | Valorant con prioridad alta de CPU | Beneficio no demostrado. Si Valorant da un error VAN, revierte este ajuste primero. | Juegos | Experimental | IFEO, Vanguard |

Notes

- `bcd-timers` leaves the old "Avanzado" category because it is recommended and safe; the other eight become Experimentales under a real topic.
- `nic-intmod` is recommended with Riesgo medio: it shows the tag in the Recomendados tab. That is intended.
- `mem-compression`: the engine inserts the real RAM size in the description; the benefit line stays generic.

### 10.3 New tweaks (ids are proposals)

| id | Título | Beneficio | Tema | Nivel | Palabras clave |
|---|---|---|---|---|---|
| win-animations | Windows sin animaciones | Ventanas y menús aparecen al instante. Solo afecta al escritorio, no a los FPS. | Interfaz de Windows | Recomendado | animaciones |
| win-effects | Sin sombras ni transparencias | Escritorio más plano y algo más ligero. Es un cambio estético; no sube los FPS. | Interfaz de Windows | Opcional | sombras, transparencia |
| ui-delays | Menús y arranque sin esperas | Los menús abren sin retardo y los programas de arranque cargan sin la espera de Windows. | Interfaz de Windows | Recomendado | MenuShowDelay, StartupDelay |
| taskbar-clean | Barra de tareas sin extras | Oculta Noticias e intereses, Reunirse ahora y los destacados de búsqueda. | Interfaz de Windows | Recomendado | noticias, Meet Now |
| onedrive-off | OneDrive desactivado | No arranca ni sincroniza en segundo plano. Tus archivos en la nube no se borran. | Segundo plano | Opcional | OneDrive |
| cortana-off | Cortana desactivada | Cortana deja de ejecutarse en segundo plano. La búsqueda de Windows sigue funcionando. | Segundo plano | Opcional | Cortana |
| wer-off | Sin informes de errores de Windows | Windows deja de recopilar y enviar informes cuando un programa falla. | Segundo plano | Opcional | WER |
| tasks-extra | Sin tareas programadas prescindibles | Desactiva tareas de mantenimiento prescindibles que despiertan el disco y la CPU. | Segundo plano | Recomendado | Programador de tareas |
| hibernation-off | Sin hibernación | Libera unos {GB} GB en C:. Dejan de estar disponibles Hibernar y el Inicio rápido. | Energía y CPU | Opcional | hiberfil, powercfg |
| svchost-group | Servicios agrupados en menos procesos | Menos procesos de servicios y algo menos de RAM en uso. Con mucha RAM apenas se nota. | Segundo plano | Opcional | svchost |

If the implementation splits a combined tweak, use these instead:

| id | Título | Beneficio | Tema | Nivel | Palabras clave |
|---|---|---|---|---|---|
| menu-delay | Menús sin retardo | Los menús se despliegan al instante en lugar de esperar una fracción de segundo. | Interfaz de Windows | Recomendado | MenuShowDelay |
| startup-delay | Programas de arranque sin espera | Windows deja de retrasar los programas de arranque al iniciar tu sesión. | Interfaz de Windows | Recomendado | StartupDelay |
| taskbar-news | Sin Noticias e intereses | Quita de la barra de tareas el panel de noticias y clima, que se actualiza de fondo. | Interfaz de Windows | Recomendado | noticias, feeds |
| taskbar-meet | Sin Reunirse ahora | Quita el icono de Reunirse ahora de la barra de tareas. | Interfaz de Windows | Recomendado | Meet Now |
| search-highlights | Búsqueda sin destacados | La búsqueda de Windows deja de mostrar contenido promocional del día. | Interfaz de Windows | Recomendado | destacados |

Notes

- `visual-fx` overlaps `win-animations` + `win-effects`. Ship the old one or the two new ones, never all three; if the new pair replaces it, carry its backup entries over so an existing user can still revert.
- `hibernation-off`: fill `{GB}` with the measured size of the hibernation file; without a measurement use "Libera el espacio del archivo de hibernación en C:."
- Nivel for the new tweaks is a recommendation; the catalog decides. OneDrive, Cortana and error reporting stay Opcional.

### 10.4 Office levels and Game Boost options

| id | Título | Beneficio | Tema | Nivel | Palabras clave |
|---|---|---|---|---|---|
| office-idle | Office en reposo | Office funciona, pero su servicio y sus tareas dejan de estar activos todo el tiempo. | Apps › Office | Reversible | Click-to-Run |
| office-off | Office desactivado | Las apps de Office no abren hasta que lo reactives. Tus documentos no se tocan. | Apps › Office | Reversible | Click-to-Run |
| office-uninstall | Desinstalar Office | Abre el desinstalador oficial de Microsoft. TweakLedger no puede deshacerlo. | Apps › Office | One-way action | desinstalar |
| boost-plan | Plan de alto rendimiento al jugar | Usa el plan de energía para juegos y vuelve al tuyo al desactivar Game Boost. | Game Boost | Option, on | plan de energía |
| boost-dns | Vaciar la caché DNS | Borra direcciones guardadas. Ayuda si un juego no conecta; no baja el ping. | Game Boost | Option, on | flushdns |
| boost-trim | Liberar RAM de apps en segundo plano | Pide a las apps de fondo que suelten memoria. Útil con 16 GB o menos. | Game Boost | Option, by RAM | memoria |

These three Office entries and three options are actions or levels, not switches, so the "no verb" title rule does not apply to them.

### 10.5 Cleaner targets (Cleaner.cs)

| id | Nombre | Descripción | Grupo |
|---|---|---|---|
| temp-user | Archivos temporales del usuario | Restos de instaladores, navegadores y apps con más de 24 horas. | Seguro de borrar |
| temp-win | Archivos temporales de Windows | Contenido de la carpeta Temp de Windows con más de 24 horas. | Seguro de borrar |
| wu-cache | Descargas de Windows Update | Instaladores de actualizaciones que ya se aplicaron. | Seguro de borrar |
| do-cache | Caché de actualizaciones compartidas | Copias que Windows guarda para enviar actualizaciones a otros equipos. | Seguro de borrar |
| wer | Informes de errores de Windows | Reportes de fallos ya enviados o en cola. | Seguro de borrar |
| dumps | Volcados de memoria | Archivos que quedan cuando un programa falla. Solo sirven para depurar. | Seguro de borrar |
| game-logs | Registros de los juegos | Registros y fallos de Fortnite, Valorant, Epic y Riot. No toca partidas ni ajustes. | Seguro de borrar |
| cbs-logs | Registros de mantenimiento de Windows | Registros de CBS y DISM con más de 7 días. | Seguro de borrar |
| thumbs | Caché de miniaturas | Windows la vuelve a crear sola. Las carpetas con imágenes tardarán más la primera vez. | Con precaución |
| dx-shaders | Caché de sombreadores de DirectX | Solo tras actualizar drivers o si hay tirones raros. Habrá tirones mientras se regenera. | Con precaución |
| nv-shaders | Caché de sombreadores de NVIDIA | Solo tras actualizar el driver. Las primeras partidas tendrán tirones. | Con precaución |
| recycle | Papelera de reciclaje | Vacía la papelera de todas las unidades. No podrás recuperar esos archivos. | Con precaución |
| trim | Optimizar unidades SSD | Ejecuta TRIM en cada SSD para mantener su velocidad de escritura. No borra nada. | Mantenimiento del disco |
| dism | Limpieza de componentes de Windows | Tarda de 5 a 15 minutos. Después no podrás desinstalar actualizaciones antiguas. | Mantenimiento del disco |

The folders and exact rules (today's descriptions) move to the expanded row.

---

## Appendix A — What the engine must expose

1. **Per tweak (static):** `ShortTitle`, `Benefit`, `Topic`, `Level`, `Keywords`, and three side-effect flags: `CutsNetwork` (nic-power, nic-intmod), `FlickersDisplay` (refresh-max), `NeedsAppClosed` (fortnite-ini). Already there: `Description`, `Risk`, `Impact`, `NeedsReboot`, `Recommended`.
2. **Per tweak (run time):** live state, `Backup.HasEntries(id)`, the applied timestamp, the last error text.
3. **Staging set** in the UI layer: tweak id → apply or revert. Not persisted between sessions.
4. **Task callbacks:** step started (i, N, name); step finished (ok, warning, failed or skipped, with reason); task finished (counts, restart needed). Optional stop flag checked between steps.
5. **Settings to add:** Game Boost rules (process name → Cerrar, Limitar, Ignorar), the set of apps already confirmed for closing, Game Boost start time and last result counts, restart-pending timestamp, first-apply-done flag, last Optimizar tab, time of the last restore point.
6. **Last boot time,** to clear "Reinicio pendiente" and "Se activa al reiniciar".
7. **Background figures for Inicio › Siguientes pasos:** startup programs advised to disable, size of the default cleanup selection, suggested removable apps, Office level.
8. **Relaunch elevated,** for "Reabrir con permisos".

## Appendix B — Components this spec relies on (for the visual spec to map)

| Component | Used for | Behavior the styling must support |
|---|---|---|
| Switch | Tweak rows, startup programs | Off, on, staged (target position plus marker), disabled |
| Segmented control | Level tabs, page tabs, Cerrar / Limitar / Ignorar, Automático / Manual, log filter | Two or three segments; optional count per segment |
| Checkbox | Limpieza, Apps, Game Boost options, review dialog | Checked, unchecked, disabled |
| Radio card | Office levels | Label, line, tags; selected and current can differ |
| Expandable row | Every list | Chevron; one open row per list |
| Tag / note | Risk, restart, state notes, Actual, Reversible, manual-item place | Text only; neutral, warning, danger, accent roles |
| Section header | Topics, groups, dates | Optional counter or button at the right |
| Disclosure line | Collapsed groups: unavailable, protected, small processes, Consejos | Count in the label |
| Hero / state card | Inicio, Game Boost | Idle, busy, active looks |
| Summary strip | Limpieza | Big figure, caption, button |
| Page bar | Pending changes, selection | Sticky at the bottom of the page |
| Banner | Not elevated, restart pending | Top of the content |
| Activity bar | Every task | Bottom of the window; running and result looks (success, warning, danger) |
| Toast | Instant actions | One at a time; optional action |
| Dialog | D1 to D12 | About 520 px wide; standard and danger variants; scrolling list inside |
| Overflow menu | Inicio, Historial | Plain text items |
| Skeleton row, empty state, error state | Every list | Error state includes one button |
| Sidebar item | Navigation | Count badge, dot badge, footer pill |
| Search field | Optimizar | Clear button |

## Appendix C — Keyboard and accessibility

- `Ctrl+1` to `Ctrl+7`: pages in sidebar order. `F5`: re-read the current page (on Inicio, analyze again). `Ctrl+F`: search in Optimizar. `Esc`: clear the search, collapse the open row, cancel a dialog.
- Lists: Up and Down move between rows; Right or Enter expands, Left collapses; Space operates the row's control. Left and Right change the segment of a focused segmented control.
- `Ctrl+Enter` in Optimizar equals "Revisar y aplicar" when something is staged.
- Tab order follows reading order: header, tabs, list, page bar, activity bar.
- Every custom control exposes name, role and state (`AccessibleName`, `AccessibleRole`, `AccessibleDescription`), for example: "Mouse sin aceleración, interruptor, desactivado, se activará".
- State is never color alone: each state has text or an icon (check mark, lock, spinner, staged note).
- Focus is always visible. Click targets are at least 32 px high. A toast action is always also reachable in the page (flip the control back).
- At 125% and 150% scaling titles never clip (40 characters by rule); benefit lines may end in an ellipsis and are complete in the expanded row.

## Appendix D — Assumptions to confirm while implementing

1. The ids in 10.3 and 10.4 are proposals; the titles and lines hold whatever the final ids are.
2. Which preinstalled apps are "sugeridas" and which new tweaks are flagged recommended is decided by the catalog; this spec fixes how each class is presented.
3. "Limitar" is undone when Game Boost turns off (priority and affinity restored); the copy in 4.2 depends on it.
4. Office "En reposo" and "Desactivado" go through the backup journal like tweaks; that is what lets them appear in Historial.
5. The restore point can fail without stopping the batch (as today); the result line in 9.8 covers that case.
