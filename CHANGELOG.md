## 1.5.0

- Own profiles: save the panel's settings under a name (up to four) and apply them in any galaxy with one click. The one-time threat level is not part of a profile.
- The panel has English, Chinese and Turkish texts (EN / 中文 / TR buttons).
- The panel's contents stay inside its frame, and the panel is only as tall as its hints need.

## 1.4.1

- Fixed a critical bug where changing build speed or combat threat mutated `gameDesc.combatSettings`, shifting `GetClusterSeedKey()` on the next frame (resetting all 10 custom factors to ×1 while keeping the panel on the old values, compounding space fleet sizes and splitting `property.dsp` metadata). Those 5 vanilla reads are now transpiled to `history.combatSettings` instead.
- Fixed ground bases stalling permanently when `Fleet size` / `Unit capacity` exceeded the fixed 72/108 formation port counts (including the Extreme preset).
- Scaled enemy durability after flat armor subtraction and the `100 / slice` floor so turret damage forecasts match real hits and enemy EXP no longer collapses quadratically.
- Scaled enemy hits against Icarus's personal energy shield (`MechaEnergyShieldResist`).
- Replaced the recursive `DetermineRelayDemand` loop with a single-pass dispatch cap transpiler (fixes stale `idleRelayCount` overshoot, suppression RNG skew and repeated `Debug.Log` spam) and added dynamic resizing for `idleRelayIds`.
- Free unit production now preserves `builder.matter`, `builder.energy` and `matterConsumeStat`, supports fractional multipliers via a remainder accumulator, checks `builder.state >= 3` before indexing `forms[]`, and exits early when `form.vacancyCount <= 0 || form.supplyBalance <= 0` before calling `ExtraPasses` or entering `try/finally` (avoids per-tick overhead on full formations across large galaxies).
- Added upper-bound / `Infinity` config clamping, nonzero clamping for low enemy damage and shield bleed-through, `double` precision in `ScaleThreat`, `Spread = 0` exact-zero guard, `OnDFAggressivenessChanged` dirty check, batched config saves, `Esc` to close only the panel, `Slider.navigation = None`, `AssemblyVersion` (`1.4.1.0`), `OnDestroy` cleanup, compact Peaceful mode height, viewport clamping on initial spawn, accurate `minimalPropertyMultiplier` summary, `initialGrowth` Normal mark (`1.0`), `0.###` invariant formatting, and corrected `Passive` / `New hive head start` hints.

## 1.4.0

- New slider "Ground bases landing": how often hives send relays to found ground bases on the planets of their star. Above ×1 a hive sends more than one per check and keeps more out; 0 stops new landings.
- New slider "Ground bases per planet": raises the game's limit of 7 relays per planet and hive, up to ×5.
- Both are stored per galaxy like the other factors and are part of the presets.
- Hints below the sliders follow their positions and say what else to change: spread and build speed for more landings, unit capacity and production for bigger fleets, settings that do nothing at Passive, values that stop landings or spread, frame rate at very high capacity, and new hive settings that only affect new hives.
- The panel grows to fit its rows and hints.

## 1.3.4

- New slider "Threat level": sets the attack meter of every hive and ground base at once; 100% starts their attacks. Passive levels still never attack.
- An aggressiveness value that is none of the game's six levels is no longer replaced by Dummy when another slider moves.
- Config values edited to 0 or below their minimum are read as the minimum.

## 1.3.3

- Close button hover no longer sticks out of its frame: the box is 48 wide so the frame's slanted end stays clear of the button.

## 1.3.2

- The close button sits in a box of its own size: the window no longer shows an empty slot left of the X.

## 1.3.1

- New look built from the game's own window colours and fonts: a deeper panel that stays readable on bright ground, glass buttons, thin sliders with a round thumb.
- Each slider now has a mark at the Normal value. A bar runs from that mark: orange when harder than Normal, blue when easier. Values at Normal are dimmed.
- The button of the preset you are on is highlighted.
- Rows are grouped, and difficulty and metadata stand out below them.

## 1.1.0

- The panel now uses the game's own window, buttons and sliders.
- The panel is English only; the language setting is gone.
- The panel closes in the Esc menu and cannot be opened there. It was already closed on the main menu.

## 1.0.0

- First release: in-game panel for Dark Fog aggressiveness, attack frequency, fleet size and growth, spread, build speed, threat, experience, unit capacity, free unit production, enemy damage and durability.
