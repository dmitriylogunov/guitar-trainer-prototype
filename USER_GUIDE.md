# Guitar Trainer User Guide

## Practicing with the microphone

This is the main flow: play along with a click and get scored immediately.

1. In the **Practice** box, pick an **Exercise**. The expected notes appear in
   the top piano roll and on the fretboard.
2. Pick your **Input Device** (microphone or audio interface).
3. Leave **Click during take** ticked if you want the metronome to keep playing
   while you record; untick it to hear only the count-in.
4. Click **Record**. You get a count-in, then recording starts — the status bar
   says "Recording… play now!" and a red playhead sweeps across the expected
   notes while the fretboard highlights what you should be playing.
5. Play the exercise. The button becomes **Stop** if you want to abort.
6. When the take finishes the app analyzes it and fills in the Results Summary.

The level meter under the Record button shows your input level — use it to check
the microphone is picking you up before recording.

## Analyzing a pre-recorded file

1. Click **Browse Score...** and select a MIDI (`.mid`, `.midi`) or MusicXML
   (`.musicxml`, `.xml`, `.mxl`) file.
2. Click **Browse Audio...** and select the matching recording (WAV, MP3 or M4A).
3. Click **Analyze Performance**.

Results are displayed exactly as they are for a practice take.

## Generating test scores

**File → Generate Test MIDI** writes a MIDI file you can use as a score:

- **C Major Scale** — simple up-and-down scale
- **Chord Progression** — I-V-vi-IV (C-G-Am-F)
- **Twinkle Twinkle Little Star** — a familiar melody

The generated file is loaded as your score automatically.

## Analysis settings

- **Difficulty Level** — sets the timing tolerance for a "Good" rating:
  Beginner ±200 ms, Intermediate ±100 ms, Advanced ±60 ms.
- **Note Detection Threshold** — how confident the detector must be before it
  reports a note. Lower it if quiet notes are being missed; raise it if noise is
  being detected as notes.

## Understanding the results

### Overall score

- **Green (90%+)** — excellent
- **Orange (70–89%)** — good, with room to improve
- **Red (below 70%)** — needs more practice

Below it: pitch accuracy, timing accuracy, notes played, and extra notes.

### Practice tip

A single bold line naming your dominant problem — rushing, dragging, uneven
timing, missed notes, or extra notes — and what to do about it.

### Timing statistics

For example `avg offset +23 ms · 4 early · 6 on time · 2 late`. A consistently
positive average means you are behind the beat; negative means ahead of it.

### Per-note list

One row per expected note, in time order:

| Column   | Meaning                                          |
|----------|--------------------------------------------------|
| Note     | Note name and octave, e.g. `E4`                  |
| Expected | When the score wants it, in seconds              |
| Result   | Perfect / Good / Fair / Poor / Missed            |
| Offset   | How far off you were, in ms (− early, + late)    |

Rows are colored by quality, matching the piano roll and fretboard.

Under the list, **Extra notes (N)** expands to show notes that were detected but
are not in the score — usually open strings ringing or unintended noise.

### Visual displays

- **Expected Notes (Score)** — the reference piano roll
- **Detected Notes (Your Performance)** — what you actually played, colored by
  match quality: green Perfect, yellow-green Good, orange Fair, orange-red Poor
- **Fretboard** — expected notes at their string/fret positions, colored by how
  well each was played

## Settings that persist

The app remembers your input device, note threshold, difficulty, click toggle,
last exercise, and whether the debug log is shown. These are saved to
`%APPDATA%\GuitarTrainer\settings.json` when you close the app and restored on
next launch. Delete that file to return to defaults.

If the saved input device is no longer connected, the app falls back to the
first available device.

## Debug log

The debug log is hidden by default. Turn it on with **View → Show Debug Log** to
see detection and pipeline diagnostics at the bottom of the window. It also
appears automatically if an error occurs. **Copy Log** puts the contents on the
clipboard; **Clear** empties and hides it again.

## Tips for best results

**Recording quality**
- Record somewhere quiet, away from fans and traffic
- Play clean, distinct notes; mute strings you are not using
- Check the level meter — too quiet means missed notes, clipping means false ones

**Getting started**
- Start with a Beginner exercise at Beginner difficulty
- Practice single-note exercises before chord progressions
- Use the click during takes until your timing is steady

## Troubleshooting

**No input devices listed** — check Windows sound settings, connect the device,
then restart the app; devices are enumerated at startup.

**No notes detected** — verify the level meter moves while you play, lower the
Note Detection Threshold, and play louder or closer to the mic.

**Poor timing scores** — confirm you are playing at the exercise tempo, try
Beginner difficulty, and keep the click on during the take.

**Something went wrong** — open **View → Show Debug Log**, click **Copy Log**,
and include the contents in your bug report.

## Keyboard shortcuts

- **Alt+F** — File menu
- **Alt+V** — View menu
- **Alt+H** — Help menu
- **Alt+F4** — exit
