// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Difficulty.Aggregation;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Difficulty.Evaluators.Speed;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Rulesets.Osu.Difficulty.Skills
{
    /// <summary>
    /// Represents the skill required to press keys with regards to keeping up with the speed at which objects need to be hit.
    /// </summary>
    public class Speed : Skill
    {
        private readonly List<double> sliderStrains = new List<double>();
        private readonly List<double> accuracyStrains = new List<double>();

        private int alternatingCombo = 0;
        private double minAlternatingInCombo = 2.0;

        private double currentBurstStrain;
        private double currentStaminaStrain;
        private double currentRhythm;

        private double harmonicWeightSum;

        public Speed(Mod[] mods)
            : base(mods)
        {
        }

        private double strainDecayBurst(double ms) => DiffUtils.Pow(0.3, ms / 1000);
        private double strainDecayStamina(double ms) => DiffUtils.Pow(0.1, DiffUtils.Pow(ms / 1000, 2.5) * 2.75);

        protected override double ProcessInternal(DifficultyHitObject current)
        {
            const double total_multiplier = 1.0;
            const double burst_multiplier = 0.985;
            const double stamina_multiplier = 0.043;
            OsuDifficultyHitObject currDiffObject = (OsuDifficultyHitObject)current;

            if (Mods.Any(m => m is OsuModRelax))
                return 0;

            double burstDifficulty = adjustDifficulty(SpeedEvaluator.EvaluateDifficultyOf(current));
            double staminaDifficulty = adjustDifficulty(StaminaEvaluator.EvaluateDifficultyOf(current));
            double rhythmDifficulty = RhythmEvaluator.EvaluateDifficultyOf(current);

            currentRhythm = rhythmDifficulty;

            currentBurstStrain *= strainDecayBurst(((OsuDifficultyHitObject)current).AdjustedDeltaTime);
            currentBurstStrain += burstDifficulty * burst_multiplier;

            currentStaminaStrain *= strainDecayStamina(((OsuDifficultyHitObject)current).AdjustedDeltaTime);
            currentStaminaStrain += staminaDifficulty * stamina_multiplier;

            double totalValue = (currentBurstStrain * currentRhythm +
                                 currentStaminaStrain) * total_multiplier;

            //currDiffObject.computeRhythmnessAndAlternatingness();

            // Acc pp assumes that you are singletapping everything you can, only alternating when necessary.
            // However, you generally aren't fluent at singletapping with both fingers, which means that if you have to alternate for a section, you need to return to your original finger.
            // This means that you should always have an even number of alternates in a row. If there's an odd number, this code makes the next note considered an alternate.
            if (current.BaseObject is not Spinner)
            {
                if (currDiffObject.Alternatingness > 1.0) {
                    alternatingCombo++;
                    if (minAlternatingInCombo > currDiffObject.Alternatingness)
                    {
                        minAlternatingInCombo = currDiffObject.Alternatingness;
                    }
                } else {
                    if (alternatingCombo % 2 == 1) 
                    {
                        currDiffObject.Alternatingness = minAlternatingInCombo;
                    }
                    alternatingCombo = 0;
                    minAlternatingInCombo = 2.0;
                }
            }

            if (current.BaseObject is HitCircle)
            {
                accuracyStrains.Add(currDiffObject.Alternatingness * currDiffObject.Rhythmness);
            } else {
                bool usingClassicSliderAccuracy = Mods.OfType<OsuModClassic>().Any(m => m.NoSliderHeadAccuracy.Value);
                bool usingScoreV2 = Mods.Any(m => m is ModScoreV2);
                if (current.BaseObject is Slider && (!usingClassicSliderAccuracy || usingScoreV2)) {
                    accuracyStrains.Add(currDiffObject.Alternatingness * currDiffObject.Rhythmness);
                }
            }

            if (current.BaseObject is Slider)
                sliderStrains.Add(totalValue);

            return totalValue;
        }

        private double adjustDifficulty(double difficulty)
        {
            if (Mods.Any(m => m is OsuModAutopilot))
                difficulty *= 0.5;

            return difficulty;
        }

        public override double DifficultyValue()
        {
            if (ObjectDifficulties.Count == 0)
                return 0;

            (double difficulty, harmonicWeightSum) = HarmonicSeries.Aggregate(ObjectDifficulties, harmonicScale: 20);

            return difficulty;
        }

        public double RelevantObjectCount()
        {
            if (ObjectDifficulties.Count == 0)
                return 0;

            double maxStrain = ObjectDifficulties.Max();

            if (maxStrain == 0)
                return 0;

            return ObjectDifficulties.Sum(strain => DiffUtils.Logistic(strain / maxStrain, 0.5, 12.0));
        }

        public virtual double CountTopWeightedObjectDifficulties(double difficultyValue)
        {
            if (ObjectDifficulties.Count == 0)
                return 0.0;

            if (harmonicWeightSum == 0)
                return 0.0;

            double consistentTopObject = difficultyValue / harmonicWeightSum; // What would the top difficulty be if all object difficulties were identical

            if (consistentTopObject == 0)
                return 0;

            return ObjectDifficulties.Sum(d => DiffUtils.Logistic(d / consistentTopObject, 0.88, 10, 1.1));
        }

        public double CountTopWeightedSliders(double difficultyValue)
        {
            if (sliderStrains.Count == 0)
                return 0;

            if (harmonicWeightSum == 0)
                return 0.0;

            double consistentTopObject = difficultyValue / harmonicWeightSum; // What would the top note be if all note values were identical

            if (consistentTopObject == 0)
                return 0;

            // Use a weighted sum of all notes. Constants are arbitrary and give nice values
            return sliderStrains.Sum(s => DiffUtils.Logistic(s / consistentTopObject, 0.88, 10, 1.1));
        }

        public List<double> CountRhythmfulNotes() 
        {
            // Array which holds the number of notes falling into each category (alternating, rhythm, altAndRhythm)
            List<double> RhythmCounts = new List<double>();
            for (int i = 0; i < 5; i++) {
                RhythmCounts.Add(0.0);
            }

            double rhythmnessPower = OsuDifficultyHitObject.RHYTHMNESS_POWER;
            double alternatingnessPower = OsuDifficultyHitObject.ALTERNATINGNESS_POWER;
            // 0.02 buffer because often notes get 1.01 rhythmness from the bpm not lining up into milliseconds which pushes alternated notes into instead being counted as a third of a rhythm note
            double alternatingnessMultiplier = 1 + alternatingnessPower + 0.02;
            double halfRhythmMultiplier = 1 + (rhythmnessPower / 2) + 0.02;
            double altAndHalfRhythmMultiplier = (1 + alternatingnessPower) * (1 + (rhythmnessPower / 2)) + 0.02;
            // Not needed when rhythm's already maxed out
            double rhythmnessMultiplier = 1 + rhythmnessPower;
            double altAndRhythmMultiplier = (1 + alternatingnessPower) * (1 + rhythmnessPower);

            foreach(double accDifficulty in accuracyStrains)
            {
                if (accDifficulty > 1.0)
                {
                    if (accDifficulty <= alternatingnessMultiplier)
                    {
                        double notesPerNote = ((accDifficulty * accDifficulty) - 1) / ((alternatingnessMultiplier * alternatingnessMultiplier) - 1);
                        RhythmCounts[0] = RhythmCounts[0] + notesPerNote;
                    } 
                    else if (accDifficulty <= halfRhythmMultiplier) 
                    {
                        double notesPerNote = ((accDifficulty * accDifficulty) - 1) / ((halfRhythmMultiplier * halfRhythmMultiplier) - 1);
                        RhythmCounts[1] = RhythmCounts[1] + notesPerNote;
                    } 
                    else if (accDifficulty <= altAndHalfRhythmMultiplier) 
                    {
                        double notesPerNote = ((accDifficulty * accDifficulty) - 1) / ((altAndHalfRhythmMultiplier * altAndHalfRhythmMultiplier) - 1);
                        RhythmCounts[2] = RhythmCounts[2] + notesPerNote;
                    } 
                    else if (accDifficulty <= rhythmnessMultiplier) 
                    {
                        double notesPerNote = ((accDifficulty * accDifficulty) - 1) / ((rhythmnessMultiplier * rhythmnessMultiplier) - 1);
                        RhythmCounts[3] = RhythmCounts[3] + notesPerNote;
                    } 
                    else 
                    {
                        double notesPerNote = ((accDifficulty * accDifficulty) - 1) / ((altAndRhythmMultiplier * altAndRhythmMultiplier) - 1);
                        RhythmCounts[4] = RhythmCounts[4] + notesPerNote;
                    }
                }
            }
            // this rhythm average is not used anywhere, but it's helpful to look at in osutools
            double rhythmlessNotes = accuracyStrains.Count - RhythmCounts[0] - RhythmCounts[1] - RhythmCounts[2] - RhythmCounts[3] - RhythmCounts[4];
            double rhythmAverage = rhythmlessNotes + (RhythmCounts[0] * (alternatingnessMultiplier * alternatingnessMultiplier));
            rhythmAverage += (RhythmCounts[1] * (halfRhythmMultiplier * halfRhythmMultiplier));
            rhythmAverage += (RhythmCounts[2] * (altAndHalfRhythmMultiplier * altAndHalfRhythmMultiplier));
            rhythmAverage += (RhythmCounts[3] * (rhythmnessMultiplier * rhythmnessMultiplier));
            rhythmAverage += (RhythmCounts[4] * (altAndRhythmMultiplier * altAndRhythmMultiplier));
            rhythmAverage = (rhythmAverage / accuracyStrains.Count);
            RhythmCounts.Add(rhythmAverage);
            return RhythmCounts;
        }
    }
}
