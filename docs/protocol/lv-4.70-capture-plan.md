# LV 4.70 — alpha.5 capture plan

The physical timer is authoritative. Record evidence with LV 4.70, not another revision. FireTime is receive-only; do not send serial commands. Existing one-attack behavior remains the regression baseline. See [protocol notes](lv-4.70.md) and [issue #5](https://github.com/pataho/FireTime/issues/5).

## Capture sequence

For each mode, change only that mode in the hardware menu. Record the displayed menu label, full configuration burst, timestamped HEX diagnostics (including unknown frames), and physical timer readings. Note connected external displays and whether targets are normally open or closed. Keep all other settings unchanged.

| Mode | Capture |
| --- | --- |
| One attack | Baseline: start, left then right, reset, recall; repeat with reversed target order. |
| Two attacks | Start, finish each target separately; record both pairs and both final readings. Repeat with a different completion order. |
| One independent lane | Start, finish active lane, reset and recall. |
| Two independent lanes | Finish lane 1 then 2; repeat in reverse order. |
| Three independent lanes | Identify physical lane finishes individually; repeat in a different order. |
| Four independent lanes | Identify physical lane finishes individually; repeat in a different order. |

For every mode, capture the initial config, idle target-state changes, preparation countdown if available, start, individual finish frames, reset, and last-time recall. Record which physical action triggered each frame. Note any absent events, duplicate frames, changes to configuration, or unexpected bytes. Record times to the precision displayed by the timer. Avoid identical finish times for the initial mapping; test ties separately once the mapping is established. Use safe controlled test inputs rather than a live competition.

## Capture template

```text
Device/revision:
External display connected:
Menu mode:
Other menu settings:
Configuration HEX:
Physical action | Displayed lane/target and time | Timestamp | Received HEX
...
Reset:
Recall:
Unexpected behavior:
```

Save sanitized captures only: no competitor details or personal data in repository fixtures. Do not infer frame lengths or lane mappings from manufacturer notes alone. Compare observations against the notes, repeat ambiguous cases, then add exact-byte regression fixtures, a decoder change and UI/history tests for each mode in separate reviewable commits. Unsupported messages must stay diagnostic-only until verified.
