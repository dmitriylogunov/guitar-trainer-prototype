using System;
using System.Collections.Generic;
using System.Linq;
using GuitarTrainer.Domain.Models;

namespace GuitarTrainer.Domain.Services
{
    /// <summary>
    /// Assigns a playable string/fret position to each note for standard tuning,
    /// greedily minimizing hand movement across chord-groups.
    /// </summary>
    public class FretboardMapper
    {
        private const float ChordTolerance = 0.05f;
        private const int MaxChordSpan = 4;

        private readonly GuitarTuning _tuning;
        private readonly int _maxFret;

        public FretboardMapper(GuitarTuning? tuning = null, int maxFret = 12)
        {
            _tuning = tuning ?? GuitarTuning.Standard;
            _maxFret = maxFret;
        }

        public IReadOnlyList<(int StringNumber, int FretNumber)> CandidatesFor(int midiNote)
        {
            var result = new List<(int, int)>();
            for (int s = 1; s <= _tuning.OpenStringMidi.Length; s++)
            {
                int fret = midiNote - _tuning.OpenStringMidi[s - 1];
                if (fret >= 0 && fret <= _maxFret)
                    result.Add((s, fret));
            }
            return result;
        }

        public void AssignPositions(IList<Note> notes)
        {
            double prevAvgFret = 0;
            foreach (var group in GroupByStartTime(notes))
            {
                prevAvgFret = AssignGroup(group, prevAvgFret);
            }
        }

        private List<List<Note>> GroupByStartTime(IList<Note> notes)
        {
            var groups = new List<List<Note>>();
            var processed = new HashSet<Note>();

            foreach (var note in notes.OrderBy(n => n.StartTime))
            {
                if (processed.Contains(note))
                    continue;

                var group = notes
                    .Where(n => !processed.Contains(n) && Math.Abs(n.StartTime - note.StartTime) < ChordTolerance)
                    .ToList();

                foreach (var n in group)
                    processed.Add(n);

                groups.Add(group);
            }

            return groups;
        }

        private double AssignGroup(List<Note> group, double prevAvgFret)
        {
            // Build candidate lists; preassigned notes are fixed, unplayable notes are skipped.
            var playable = new List<(Note Note, List<(int S, int F)> Cands)>();
            foreach (var note in group)
            {
                if (note.StringNumber >= 1 && note.FretNumber >= 0)
                {
                    playable.Add((note, new List<(int, int)> { (note.StringNumber, note.FretNumber) }));
                }
                else
                {
                    var cands = CandidatesFor(note.MidiNote).Select(c => (c.StringNumber, c.FretNumber)).ToList();
                    if (cands.Count == 0)
                        continue; // unplayable: leave (-1,-1)
                    playable.Add((note, cands));
                }
            }

            if (playable.Count == 0)
                return prevAvgFret;

            var chosen = FindBestCombo(playable, prevAvgFret) ?? GreedyFallback(playable);

            var frets = new List<int>();
            for (int i = 0; i < playable.Count; i++)
            {
                var (s, f) = chosen[i];
                if (s < 0) continue;
                playable[i].Note.StringNumber = s;
                playable[i].Note.FretNumber = f;
                frets.Add(f);
            }

            return frets.Count > 0 ? frets.Average() : prevAvgFret;
        }

        private List<(int S, int F)>? FindBestCombo(
            List<(Note Note, List<(int S, int F)> Cands)> playable, double prevAvgFret)
        {
            List<(int S, int F)>? best = null;
            double bestCost = double.MaxValue;
            int bestStringSum = int.MaxValue;
            var current = new (int S, int F)[playable.Count];

            void Recurse(int idx, HashSet<int> usedStrings)
            {
                if (idx == playable.Count)
                {
                    var combo = current.ToList();
                    var fretted = combo.Where(c => c.F > 0).Select(c => c.F).ToList();
                    int span = fretted.Count > 0 ? fretted.Max() - fretted.Min() : 0;
                    if (span > MaxChordSpan)
                        return;

                    double cost = combo.Sum(c => c.F * 0.3)
                                  - 0.5 * combo.Count(c => c.F == 0)
                                  + Math.Abs(combo.Average(c => c.F) - prevAvgFret);
                    int stringSum = combo.Sum(c => c.S);

                    if (cost < bestCost - 1e-9 ||
                        (Math.Abs(cost - bestCost) < 1e-9 && stringSum < bestStringSum))
                    {
                        bestCost = cost;
                        bestStringSum = stringSum;
                        best = combo;
                    }
                    return;
                }

                foreach (var cand in playable[idx].Cands)
                {
                    if (usedStrings.Contains(cand.S))
                        continue;
                    usedStrings.Add(cand.S);
                    current[idx] = cand;
                    Recurse(idx + 1, usedStrings);
                    usedStrings.Remove(cand.S);
                }
            }

            Recurse(0, new HashSet<int>());
            return best;
        }

        private static List<(int S, int F)> GreedyFallback(
            List<(Note Note, List<(int S, int F)> Cands)> playable)
        {
            var used = new HashSet<int>();
            var result = new List<(int, int)>();
            foreach (var (_, cands) in playable)
            {
                var avail = cands.Where(c => !used.Contains(c.S)).OrderBy(c => c.F).ThenBy(c => c.S).ToList();
                if (avail.Count == 0)
                {
                    result.Add((-1, -1));
                }
                else
                {
                    used.Add(avail[0].S);
                    result.Add(avail[0]);
                }
            }
            return result;
        }
    }
}
