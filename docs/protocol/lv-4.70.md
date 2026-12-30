# LV 4.70 — protocol field notes

Tested device: LV timing system from casomiry.com, version 4.70 (owner reported). The historical LCD466/4 name refers to the original product reference; this is not confirmation of wire compatibility with other LV versions. Whether 4.70 denotes firmware or another device revision has not been independently established.

Sources: owner hardware captures on 2026-12-27/28, earlier static examination of the owner's software, and a protocol description provided directly by **Libor Valeš**, author of the timing device, in personal correspondence. Thanks to Libor Valeš for explaining the protocol from the device source code and for confirming the corrections and granting permission to make the technical protocol information available in the project's documentation (follow-up received 2026-12-29). These are FireTime field notes, not an official published vendor specification. The author's description and independently observed behavior are distinguished below.

All bytes hexadecimal. Libor Valeš confirmed that communication is exclusively timer → PC; the timing device does not accept commands from the PC over this interface. Serial: 9600 baud, 8 data bits, no parity, 1 stop bit, no flow control, DTR/RTS disabled; all parameters confirmed by Libor Valeš on 2026-12-29. COM10 observed on Windows (host-specific).

## Observed events

| Bytes | Meaning | Evidence |
| --- | --- | --- |
| 55 | Preparation countdown begins | isolated capture |
| AA | Reset, including interrupted attempt | repeated capture; author confirmed |
| AB | Start measurement | repeated capture |
| A5 | Recall last times (Poslední časy) | owner capture, 2026-12-28 |
| D0 | All four targets OK | measured |
| D1 | L1 error only | measured |
| D2 | P1 error only | measured |
| D3 | L1 and P1 errors | measured |
| D4 | L2 error only | measured |
| D8 | P2 error only | measured |
| DC | L2 and P2 errors | measured |
| DF | all four errors | measured |
| BA 01 00 68 08 | P1 6.808 s | measured first in Jeden útok |
| BA 02 01 28 14 | lane 1 final 12.814 s | second, L1 after P1 |
| BA 00 00 40 73 | L1 4.073 s | measured first in Jeden útok, 2026-12-28 |
| BA 00 00 12 03 | L1 1.203 s | first, lane 1 |
| BA 02 00 52 10 | lane 1 final 5.210 s | second, P1 after L1 |
| BA 03 00 34 71 | L2 3.471 s | first, lane 2 |
| BA 05 00 68 48 | lane 2 final 6.848 s | second, P2 after L2 |
| BA 04 00 18 50 | P2 1.850 s | first, lane 2 |
| BA 05 00 58 44 | lane 2 final 5.844 s | second, L2 after P2 |

Target status in one-attack mode: D0–DF is a four-bit error mask (bit 0 L1, bit 1 P1, bit 2 L2, bit 3 P2). The individual bits and combined masks above were confirmed by the owner; mixed masks not individually captured are implemented from the validated bitmask. See the additional hardware validation below for the other modes.
### One-attack lane selection

Owner confirms that four physical targets form two lanes (L1/P1 and L2/P2). In the **Jeden útok** mode, whichever lane registers a first target becomes the relevant lane for the attempt. The additional captures establish:

| Lane | Left first | Right first | Final time (no side) |
| --- | --- | --- | --- |
| 1 | BA 00 | BA 01 | BA 02 |
| 2 | BA 03 | BA 04 | BA 05 |

The final packet identifies the lane, not the physical side. Assign it to the opposite side of the first observed packet for that lane. This supersedes the earlier hypothesis that 02 means LP and 03 means PP second. Do not mix lanes. Keep the first selected lane until reset/new start, ignore packets from the other lane once selected, and do not manufacture a result when the first packet is missing or inconsistent. A final time lower than the first time is inconsistent. Cross-lane interleaving and duplicates are handled conservatively in software; confirm actual hardware behavior with further captures.
Result bytes 3–5 fit six packed BCD decimal digits in milliseconds; reject nondecimal nibbles. Also observed in all five additional modes on 2026-12-29. Never substitute PC receive-time differences for official times.
Example interrupted attempt: AB AA, with no result. Owner observed 55 at 14:23:23.643 followed by AA at 14:28:23.635 on 2026-12-28 (299.992 s) when five-minute preparation expired without a start. Owner confirms the physical countdown immediately displays configured duration minus one second (5:00 starts at 4:59); mirror this display offset while retaining the configured duration. The PC must not invent a reset or start when its local countdown reaches zero; await AA or AB. Reset clears current attempt display, not committed history.

### Last-time recall and running limit

Owner capture: `AB BA 01 00 29 48 BA 02 00 45 83 AA A5 AA`. Opening Poslední časy sent A5 alone; no BA replay was observed. FireTime recalls only a complete result captured in the current synchronized session, does not append history, and clears the display on AA. Missing cached times remain unavailable. External physical display labels during recall are not verified.

Owner reports the running timer stops increasing at 999.999 s. FireTime clamps its PC-derived display to that value without synthesizing completion.

## Configuration observations

A typical burst is 5A 3A A1 AE AD A3 A6 A9, optionally followed by AA D0 at power-up. Libor Valeš confirmed the observed order on 2026-12-29: `5A` followed by seven configuration bytes, with AD/AF before A3/A4. Treat the seven bytes as configuration payload, not standalone opcodes (including AA, BA or 5A within the payload). This eight-byte format is confirmed for the described device and measured LV 4.70; compatibility with other versions is not established. No checksum established.

First parameter b: preparation seconds = 60 * ((b >> 4) & 7) + (30 if b & 0x80 else 0).
Low nibble is mode. All seven preparation options observed in one-attack mode:
2:00=2A, 2:30=AA, 3:00=3A, 3:30=BA, 4:00=4A, 4:30=CA, 5:00=5A.

| Low nibble | Device label | Results verified? |
| --- | --- | --- |
| 1 | Jedna dráha | Yes |
| 2 | Dvě dráhy | Yes |
| 3 | Tři dráhy | Yes |
| 4 | Čtyři dráhy | Yes |
| A | Jeden útok | Yes (both first-side orders on both physical lanes; cross-lane behavior pending) |
| C | Dva útoky | Yes (interleaved results, both first-side orders) |

At 5:00, observed parameter bytes 51 52 53 54 5A 5C respectively. All individual settings tested; not every cross-combination tested.

Following configuration/status bytes:
- A1 = Spínací terče Ne (normally closed / opening contacts, rozpínací); A2 = Ano (normally open / closing contacts, spínací). Observed toggle in both directions; author confirmed.
- AE = Čas na terči Ano; AC = Ne (observed toggle both directions). Do not generalize bit 1 to unknown F* values without evidence.
- FF was observed after changing switching targets to Ano, F4 after returning to Ne. After power cycle A1 AE returned. A later repeat produced FF when enabling switching targets and **F2** when disabling them, with the other settings unchanged: `5A 2A A2 FF AD A3 A7 A9` → `5A 2A A1 F2 AD A3 A7 A9`. The timer menu still showed Čas na terči = Ano after F2. Independently toggling Čas na terči to Ne at 22:46:39 produced `5A 2A A1 AC AD A3 A7 A9`; toggling to Ano at 22:46:58 restored `5A 2A A1 AE AD A3 A7 A9`. These captures establish the association with switching-target toggles and restoration after an explicit target-time change, not the meaning of FF/F4/F2. At alpha.6, these exact observed anomalous bytes were accepted in the known configuration position with target time unknown until AC/AE. Do not generalize to every F* value. In the 2026-12-29 follow-up, Libor Valeš confirmed that FF/F2/F4 should not occur in this field and that their cause is unknown to him. They are not documented protocol values. For unclassified bytes such as F2, FireTime displays the current unexpected byte in yellow in Settings and Diagnostics; diagnostic events retain the exact configuration burst and the unexpected byte. Normal AC/AE configuration clears the current warning, as does invalidation/disconnect; reset does not clear a still-current configuration. No warning changes measured result handling.
- On 2026-12-30, the owner tested alpha.6 with target time enabled and disabled, then exited the unchanged menu to obtain the stable setting. The observed transitional pairs are handled explicitly for beta.1:

| Switching / target-time bytes | Stable pair after menu exit | Target time |
| --- | --- | --- |
| A1 F4 | A1 AE | enabled |
| A2 FF | A2 AE | enabled |
| A1 D4 | A1 AC | disabled |
| A2 DF | A2 AC | disabled |

  Samples: `5A 5A A1 F4 AD A3 A6 A9`, `5A 5A A2 FF AD A3 A6 A9`, `5A 5A A1 D4 AD A3 A6 A9`, `5A 5A A2 DF AD A3 A6 A9`. This is an empirical mapping of exact pairs, not a general bit encoding or vendor specification. F2 and unmatched previously tolerated F4/FF pairs remain unknown; unobserved D4/DF pairings are not accepted as configuration. See #60.

- AD = Počet LED terče 2; AF = 4 (observed AD → AF → AD).
- A3 = Čas konec bliká Ne; A4 = Ano (observed A3 → A4 → A3, reconfirmed using the exact menu label). The owner consulted the device manual: the external LED display flashes the fastest measured time (faster lane in relay/two-attack modes) or the overall time in one-attack mode. Exact repeated captures: No = `5A 2A A1 AE AD A3 A7 A9`; Yes = `5A 2A A1 AE AD A4 A7 A9`. This replaces the earlier incorrect “first target flashes” name. Libor Valeš confirmed the observed A3=false/A4=true mapping on 2026-12-29, correcting the reversed polarity in his initial description. This read-only setting does not alter results or cause FireTime virtual displays to flash.
- A6 = Info displej Označení L/P, C; A7 = Označení L, P (observed A6 → A7 → A6).
- A8 = Čas spodní řádek Ne; A9 = Ano (observed A9 → A8 → A9).

On 2026-12-28 each of these four settings was varied independently on the live LV 4.70, with baseline `5A 2A A1 AE AD A3 A6 A9`. The owner reports both Info display and bottom-row time affect only the external LED display, not the physical timer. The physical timer always labels the overall result C. With the external display disconnected, A7 persisted through exiting and reopening the menu, but after `AB BA 00 00 25 34 BA 02 00 50 55 AA` the next menu exit sent the A6 baseline again. Exact trigger and dependency on the external display remain unverified (issue #11). FireTime tracks the last received setting, never invents a fallback on reset. By default, virtual displays use L/P or L/P and C on the final side (including only the last side on a tie); that presentation is provisional until external-display hardware validation. Since alpha.2, each virtual display kind can instead use classic LEVÝ PROUD / PRAVÝ PROUD labels, independently of the received A6/A7 setting. This is a local presentation preference, not a device configuration change. Bottom-row layout is not emulated yet. Dashboard, captured times, history and CSV semantics are unchanged.
- Other messages unknown.

## Protocol description provided by Libor Valeš

The following is a summary of the timing-device author's explanation, not a quotation of his correspondence. It corroborates the observations of AB (start), BA + four payload bytes (result), D* (unready inputs), 55 (preparation countdown), A5 (last-time recall), and 5A + seven payload bytes (configuration). The three time bytes carry six packed BCD digits: hundreds and tens of seconds, seconds and tenths, hundredths and thousandths. The author's stated result identifiers are:

| BA payload identifier | Meaning reported by Libor Valeš | Validation on this device |
| --- | --- | --- |
| 00 | Left target, lane 1 | Observed |
| 01 | Right target, lane 1 | Observed |
| 02 | Overall time, lane 1 | Observed |
| 03 | Left target, lane 2 | Observed |
| 04 | Right target, lane 2 | Observed |
| 05 | Overall time, lane 2 | Observed |
| 06 | Relay, lane 1 | Observed 2026-12-29 |
| 07 | Relay, lane 2 | Observed 2026-12-29 |
| 08 | Relay, lane 3 | Observed 2026-12-29 |
| 09 | Relay, lane 4 | Observed 2026-12-29 |

The description also confirms the preparation-duration bit layout and explains the low nibble as a mode bit (attack vs. relay) plus active-input count. The LED display count determines which physical targets or lane totals are shown; the precise behavior across the two-attack and relay modes is still to be verified.

### Follow-up clarifications from Libor Valeš (2026-12-29)

| Topic | Confirmed interpretation |
| --- | --- |
| Reset | AA; the earlier notation was a typo. |
| Configuration order | `5A [duration/mode] [A1/A2] [AC/AE] [AD/AF] [A3/A4] [A6/A7] [A8/A9]`; AD/AF is the fourth payload byte. The earlier order was mistaken. |
| A1/A2 | A1 = normally closed / rozpínací (menu Ne); A2 = normally open / spínací (menu Ano). |
| A3/A4 | A3 = No, A4 = Yes (final-time flashing); the initial explanation was reversed. |
| Serial parameters | 9600 baud, 8N1, no flow control, DTR/RTS disabled. |
| FF/F2/F4 | Not intended configuration values; the author could not explain their occurrence. |

The author gave permission to include the technical information in the project's publicly available documentation. This section paraphrases the technical clarifications rather than reproducing private correspondence. Physical external-display behavior (including A8/A9 and the LED mapping), relay identifiers 06–09, and two-attack result handling originally required hardware validation. See the captures below for subsequent results.

## Initial receive-only stream implementation
The hardware version selector is explicit (LV 4.70), not detected from a version field. Open 9600 8N1 with no flow control, DTR/RTS disabled; no data is sent. The initial sync requires an observed eight-byte config pattern with valid first parameter, A1/A2, AC/AE, observed FF/F4/F2, or exact A1/D4 and A2/DF pairs, then AD/AF, A3/A4, A6/A7, A8/A9 in their observed positions. This is intentionally conservative, not a claim that all configurations have those bytes. The four observed transitional pairs above are interpreted empirically; F2 and unmatched tolerated F4/FF remain unknown. AA/D0 after the burst are processed as separate events. Configuration updates invalidate the previous current attempt/target state. Unknown or invalid structures are logged; incomplete known frames expire after approximately 300 ms of silence. Invalid configuration requires a fresh config. An invalid one-attack result retains the connection and configuration, marks a running attempt as a data error, stops the PC clock, and does not commit history. AA or AB recovers it; a subsequent valid result alone cannot complete the invalid attempt. Before configuration, BA remains quarantined until a quiet interval. After configuration, all six verified modes frame BA as five bytes and validate the identifier against the selected mode. The gap is a recovery heuristic, not official framing.

## Open hardware tests
1. Verify both Info display modes and bottom-row time with the external display connected, including persistence across attempts/resets (issue #11); capture further combinations as needed.
2. Investigate anomalous FF/F4/F2 sequences after switching-target toggles if reproducible. Author confirmed they are unintended; their cause remains unknown. Repeat switching-target toggles with and without the external LED display, comparing otherwise identical configurations and recording raw bursts. Whether the presence of the display affects this anomaly is a hypothesis, not a conclusion. Explicit AC/AE selection restored the known setting in the measured captures.
3. Verify mixed-lane triggering in one-attack mode; test remaining duplicate, reset, interrupted attempt and malformed input edge cases on hardware.
4. Check remaining target state mapping for four relays and two attacks, including combined masks; retest mixed masks in one-attack mode.
5. Check countdown end behavior and reconnect during idle/attempt.
6. Validate the author-confirmed mode/active-input count and LED mapping across modes on hardware. Communication is receive-only; no TX.



## Additional LV 4.70 hardware captures (2026-12-29, alpha.5 development)

The owner tested the five remaining modes on the same physical timing device.
Each run began with AB and ended with AA after the results. The table shows the
exact configuration burst and ordered result packets (HEX); values are packed BCD
milliseconds. These samples are retained in the core regression checks.

| Mode | Configuration | Ordered BA results |
| --- | --- | --- |
| One lane | 5A21A1AEADA3A7A9 | BA06002744; separately BA06017433 |
| Two lanes | 5A22A1AEADA3A6A9 | BA06001951 BA07004308 |
| Two lanes, reverse | same | BA07003042 BA06005163 |
| Three lanes | 5A23A1AEADA3A6A9 | BA06003781 BA07005736 BA08008222 |
| Three lanes, reverse | same | BA08002798 BA07005322 BA06006113 |
| Four lanes | 5A24A1AEADA3A6A9 | BA06001901 BA07004719 BA08007709 BA09011231 |
| Four lanes, reverse | same | BA09001562 BA08003432 BA07008472 BA06009467 |
| Two attacks | 5A2CA1AEADA3A6A9 | BA00001576 BA02005001 BA03008038 BA05011265 |
| Two attacks, reverse | same | BA04002727 BA05007899 BA01011530 BA02013029 |
| Two attacks, interleaved | same | BA00001722 BA04006750 BA02009538 BA05014597 |
| Two attacks, interleaved | same | BA01002615 BA03006101 BA05007773 BA02009715 |

Relay IDs 06–09 identify lanes 1–4 independently of finish order. Accept only the
configured active lanes. D0/D1 were observed in one lane, D0/D1/D2 in two lanes,
D0/D1/D2/D4 in three lanes. The owner confirmed only L1 is checked in one lane.
Four-lane status includes D8 by the already established bit mapping but is not
captured here; only D0/D1 were captured in two-attack mode. Other combined masks
in new modes are inferred from the established bitmask, not independently tested.

Two attacks share one start; IDs 00/01 and 03/04 identify their respective first
side; IDs 02 and 05 identify the corresponding final time. Maintain independent
first-side state. The owner reports fixed lane 1 left and lane 2 right, with
running times replaced by individual captured target times. Relay display has
one running time and progressively lists finished lanes by finish order. FireTime
sorts them by authoritative elapsed values rather than serial arrival time.

The owner confirmed that Last Times is available only after all configured lanes
or both attacks finish, including the relay modes. FireTime beta.1 commits one record per complete measurement. On explicit AA
during an independent multi-lane run, it retains only fully captured lanes if
at least one finished, marks the attempt partial and uses reset receipt time
as the record timestamp. A reset without a completed lane, a single attack
with one target, transport failure or data error is not a partial result.
A5 recalls only complete results captured in the current synchronized
session; a partial attempt is not recalled. On 2026-12-30 the owner confirmed
A5 after complete one- and two-attack measurements and that incomplete runs
cannot be recalled. Behavior on ties, malformed/duplicate traffic and external
display settings remain hardware acceptance items.

History schema 4 adds an explicit partial flag and the last deleted attempt number;
schemas 1–3 migrate on load. Back up results before downgrading. CSV emits one row per completed lane under the same
attempt number, with blank LP/PP for relays and additional mode and rank columns.
