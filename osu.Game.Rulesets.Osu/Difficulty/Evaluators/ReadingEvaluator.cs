// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Utils;
using osu.Game.Rulesets.Osu.Difficulty.Preprocessing;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Osu.Difficulty.Evaluators
{
    public static class ReadingEvaluator
    {
        private const double reading_window_size = 3000; // 3 seconds
        private const double distance_influence_threshold = OsuDifficultyHitObject.NORMALISED_DIAMETER * 1.5; // 1.5 circles distance between centers

        public static double EvaluateDifficultyOf(DifficultyHitObject current, bool hidden)
        {
            if (current.BaseObject is Spinner)
                return 0;

            var currObj = (OsuDifficultyHitObject)current;
            var nextObj = (OsuDifficultyHitObject?)current.Next();

            // some diffspikes for reference: quaver EZHD gets up to like 3.something, quaver NM gets up to like 4.something
            // make your wish NM gets up to like a bit over 2
            double velocity = (1 + currObj.JumpDistance / currObj.AdjustedDeltaTime) / 2; // Only allow velocity to buff

            // The density of objects when the currObj needs to be clicked. 
            // Order of magnitude check: peaks at 9.something in ruffest ezhdht and in new moon illusion
            // peaks at 18.something in heat abnormal HD
            double currentVisibleObjectDensity = retrieveCurrentVisibleObjectDensity(currObj);
            // The density of past objects, but also scaled by distance in a weird way
            // Order of magnitude check: peaks at 5.something in ruffest ezhdht and new moon illusion
            // peaks at 8.something in heat abnormal HD
            double pastObjectDifficultyInfluence = getPastObjectDifficultyInfluence(currObj);

            // Something or other about scaling based off of angle repetition, clamped between 0.2 and 1
            double constantAngleNerfFactor = getConstantAngleNerfFactor(currObj);

            // Rescales currentVisibleObjectDensity so pastObject is generally stronger and then its basically 
            // ~(pastObjectDifficultyInfluence + currentVisibleObjectDensity)^(2/3) also scaled by angle thing and velocity thing
            double noteDensityDifficulty = calculateDensityDifficulty(nextObj, velocity, constantAngleNerfFactor, pastObjectDifficultyInfluence, currentVisibleObjectDensity);
            noteDensityDifficulty *= highBpmBonus(currObj.AdjustedDeltaTime);

            // Scales flatly by AR and also by currentVisibleObjectDensity (without scaling!) and pastObjectDifficultyInfluence and also angle/velocity thing
            double hiddenDifficulty = hidden
                ? calculateHiddenDifficulty(currObj, pastObjectDifficultyInfluence, currentVisibleObjectDensity, velocity, constantAngleNerfFactor)
                : 0;
            hiddenDifficulty *= highBpmBonus(currObj.AdjustedDeltaTime);

            // high AR pp whatever i dont care for right now
            double preemptDifficulty = calculatePreemptDifficulty(currObj, constantAngleNerfFactor, currObj.Preempt);

            // IN SUMMARY: master reading pp takes the density of past objects (scaled weirdly) and the density of future objects
            // It also calculates an angle thing which does something or other and a velocity thing which buffs jumps
            // It scales noteDensityDifficulty and hiddenDifficulty by all that stuff and norms them together and pp happens

            double readingDifficulty = DiffUtils.Norm(1.5, preemptDifficulty, hiddenDifficulty, noteDensityDifficulty);

            /*if (currentVisibleObjectDensity > 12 || pastObjectDifficultyInfluence > 4) {
            Console.WriteLine("Hello i am object at start time");
            Console.WriteLine(currObj.StartTime);
            Console.WriteLine("And here are my values");
            Console.WriteLine(currentVisibleObjectDensity);
            Console.WriteLine(pastObjectDifficultyInfluence);
            /*Console.WriteLine(preemptDifficulty);
            Console.WriteLine(hiddenDifficulty);
            Console.WriteLine(noteDensityDifficulty);
            Console.WriteLine(rhythmDifficulty);
            Console.WriteLine(highBpmBonus(currObj.AdjustedDeltaTime));*/
            //}

            return readingDifficulty;
        }

        /// <summary>
        /// Calculates the density difficulty of the current object and how hard it is to aim it because of it based on:
        /// <list type="bullet">
        /// <item><description>cursor velocity to the current object,</description></item>
        /// <item><description>how many times the current object's angle was repeated,</description></item>
        /// <item><description>density of objects visible when the current object appears,</description></item>
        /// <item><description>density of objects visible when the current object needs to be clicked,</description></item>
        /// /// </list>
        /// </summary>
        private static double calculateDensityDifficulty(OsuDifficultyHitObject? nextObj, double velocity, double constantAngleNerfFactor,
                                                         double pastObjectDifficultyInfluence, double currentVisibleObjectDensity)
        {
            const double density_multiplier = 2.4;
            // const double density_difficulty_base = 2.5;

            // Consider future densities too because it can make the path the cursor takes less clear
            double futureObjectDifficultyInfluence = Math.Sqrt(currentVisibleObjectDensity);

            if (nextObj != null)
            {
                // Reduce difficulty if movement to next object is small
                futureObjectDifficultyInfluence *= DiffUtils.Smootherstep(nextObj.LazyJumpDistance, 15, distance_influence_threshold);
            }

            // Value higher note densities exponentially
            double noteDensityDifficulty = DiffUtils.Pow(pastObjectDifficultyInfluence + futureObjectDifficultyInfluence, 1.7) * 0.4 * constantAngleNerfFactor * velocity;

            // Award only denser than average maps.
            // noteDensityDifficulty = Math.Max(0, noteDensityDifficulty - density_difficulty_base);

            // Apply a soft cap to general density reading to account for partial memorization
            noteDensityDifficulty = DiffUtils.Pow(noteDensityDifficulty, 0.45) * density_multiplier;

            return noteDensityDifficulty;
        }

        /// <summary>
        /// Calculates the difficulty of aiming the current object when the approach rate is very high based on:
        /// <list type="bullet">
        /// <item><description>cursor velocity to the current object,</description></item>
        /// <item><description>how many times the current object's angle was repeated,</description></item>
        /// <item><description>how many milliseconds elapse between the approach circle appearing and touching the inner circle</description></item>
        /// </list>
        /// </summary>
        private static double calculatePreemptDifficulty(OsuDifficultyHitObject currObj, double constantAngleNerfFactor, double preempt)
        {
            const double preempt_multiplier = 227;
            const double preempt_starting_point = 500; // AR 9.66 in milliseconds

            // Arbitrary curve for the base value preempt difficulty should have as approach rate increases.
            // https://www.desmos.com/calculator/c175335a71
            double preemptDifficulty = DiffUtils.Pow(Math.Max(preempt_starting_point - preempt, 0) / 1000, 2.5) * preempt_multiplier;

            // Velocity bonus, as harder patterns are harder to read
            double velocityFactor = (currObj.JumpDistance / currObj.AdjustedDeltaTime) * highBpmBonus(currObj.AdjustedDeltaTime) * 10;

            // Diminishing returns on preempt difficulty above the velocity baseline,
            // to limit easy maps with extremely high AR
            double excess = preemptDifficulty - velocityFactor;
            double baseDifficulty = excess > 0 ? velocityFactor + Math.Log(1 + excess) : preemptDifficulty;

            // Apply multipliers to inherent difficulty and velocity factor
            double difficulty = 25 * baseDifficulty + 0.06 * velocityFactor * preemptDifficulty;

            return difficulty * constantAngleNerfFactor;
        }

        /// <summary>
        /// Calculates the difficulty of aiming the current object when the hidden mod is active based on:
        /// <list type="bullet">
        /// <item><description>cursor velocity to the current object,</description></item>
        /// <item><description>time the current object spends invisible,</description></item>
        /// <item><description>density of objects visible when the current object appears,</description></item>
        /// <item><description>density of objects visible when the current object needs to be clicked,</description></item>
        /// <item><description>how many times the current object's angle was repeated,</description></item>
        /// <item><description>if the current object is perfectly stacked to the previous one</description></item>
        /// </list>
        /// </summary>
        private static double calculateHiddenDifficulty(OsuDifficultyHitObject currObj, double pastObjectDifficultyInfluence, double currentVisibleObjectDensity, double velocity,
                                                        double constantAngleNerfFactor)
        {
            const double hidden_multiplier = 0.28;

            // Higher preempt means that time spent invisible is higher too, we want to reward that
            double preemptFactor = DiffUtils.Pow(currObj.Preempt, 2.2) * 0.01;

            // Account for both past and current densities
            double densityFactor = DiffUtils.Pow(currentVisibleObjectDensity + pastObjectDifficultyInfluence, 3.3) * 3;

            double hiddenDifficulty = (preemptFactor + densityFactor) * constantAngleNerfFactor * velocity * 0.01;

            var previousObj = (OsuDifficultyHitObject?)currObj.Previous();

            // Buff perfect stacks only if current note is completely invisible at the time you click the previous note.
            if (currObj.LazyJumpDistance == 0 && previousObj != null && currObj.OpacityAt(previousObj.BaseObject.StartTime, true) == 0 && previousObj.StartTime > currObj.StartTime - currObj.Preempt)
                hiddenDifficulty += 1000000 / DiffUtils.Pow(currObj.AdjustedDeltaTime, 2); // Perfect stacks are harder the less time between notes

            // Apply a soft cap to general HD reading to account for partial memorization
            return DiffUtils.Pow(hiddenDifficulty, 0.4) * hidden_multiplier;
        }

        private static double getPastObjectDifficultyInfluence(OsuDifficultyHitObject currObj)
        {
            double pastObjectDifficultyInfluence = 0;

            foreach (var loopObj in retrievePastVisibleObjects(currObj))
            {
                double loopDifficulty = currObj.OpacityAt(loopObj.BaseObject.StartTime, false);

                // When aiming an object small distances mean previous objects may be cheesed, so it doesn't matter whether they were arranged confusingly.
                loopDifficulty *= DiffUtils.Smootherstep(loopObj.LazyJumpDistance, 15, distance_influence_threshold);

                // Account less for objects close to the max reading window
                double timeBetweenCurrAndLoopObj = currObj.StartTime - loopObj.StartTime;
                double timeNerfFactor = getTimeNerfFactor(timeBetweenCurrAndLoopObj);
                double normalizedRhythm = 0.5 + ((loopObj.Rhythmness - 1) / OsuDifficultyHitObject.RHYTHMNESS_POWER);

                loopDifficulty *= timeNerfFactor * normalizedRhythm * 2;
                pastObjectDifficultyInfluence += loopDifficulty;
            }

            return pastObjectDifficultyInfluence;
        }

        // Returns a list of objects that are visible on screen at the point in time the current object becomes visible.
        private static IEnumerable<OsuDifficultyHitObject> retrievePastVisibleObjects(OsuDifficultyHitObject current)
        {
            for (int i = 0; i < current.Index; i++)
            {
                var hitObject = (OsuDifficultyHitObject?)current.Previous(i);

                if (hitObject == null ||
                    current.StartTime - hitObject.StartTime > reading_window_size ||
                    hitObject.StartTime < current.StartTime - current.Preempt) // Current object not visible at the time object needs to be clicked
                    break;

                yield return hitObject;
            }
        }

        // Returns the density of objects visible at the point in time the current object needs to be clicked capped by the reading window.
        private static double retrieveCurrentVisibleObjectDensity(OsuDifficultyHitObject current)
        {
            double visibleObjectCount = 0;

            var prevObject = current;
            var hitObject = (OsuDifficultyHitObject?)current.Next();

            while (hitObject != null)
            {
                if (hitObject.StartTime - current.StartTime > reading_window_size ||
                    current.StartTime < hitObject.StartTime - hitObject.Preempt) // Object not visible at the time current object needs to be clicked.
                    break;

                double timeBetweenCurrAndLoopObj = hitObject.StartTime - current.StartTime;
                double timeNerfFactor = getTimeNerfFactor(timeBetweenCurrAndLoopObj);

                // Consider the "information density" of the map. The more spaced it is, and the more inconsistent the spacing, the more you have to process.
                double adjustedJumpDistance = hitObject.JumpDistance;
                adjustedJumpDistance = adjustedJumpDistance + Math.Abs(hitObject.JumpDistance - prevObject.JumpDistance);
                double hitObjectDistanceFactor =  Math.Log(1 + adjustedJumpDistance) / 5;

                // Rhythm changes are also a lot of information to process
                double normalizedRhythm = 0.5 + ((hitObject.Rhythmness - 1) / OsuDifficultyHitObject.RHYTHMNESS_POWER);

                visibleObjectCount += hitObject.OpacityAt(current.BaseObject.StartTime, false) * timeNerfFactor * hitObjectDistanceFactor * normalizedRhythm * 2;

                prevObject = hitObject;
                hitObject = (OsuDifficultyHitObject?)hitObject.Next();
            }

            return visibleObjectCount;
        }

        // Returns a factor of how often the current object's angle has been repeated in a certain time frame.
        // It does this by checking the difference in angle between current and past objects and sums them based on a range of similarity.
        // https://www.desmos.com/calculator/eb057a4822
        private static double getConstantAngleNerfFactor(OsuDifficultyHitObject current)
        {
            const double minimum_angle_relevancy_time = 2000; // 2 seconds
            const double maximum_angle_relevancy_time = 200;

            double constantAngleCount = 0;
            int index = 0;
            double currentTimeGap = 0;

            OsuDifficultyHitObject loopObjPrev0 = current;
            OsuDifficultyHitObject? loopObjPrev1 = null;
            OsuDifficultyHitObject? loopObjPrev2 = null;

            while (currentTimeGap < minimum_angle_relevancy_time)
            {
                var loopObj = (OsuDifficultyHitObject?)current.Previous(index);

                if (loopObj == null)
                    break;

                // Account less for objects that are close to the time limit.
                double longIntervalFactor = 1 - DiffUtils.ReverseLerp(loopObj.AdjustedDeltaTime, maximum_angle_relevancy_time, minimum_angle_relevancy_time);

                if (loopObj.Angle != null && current.Angle != null)
                {
                    double angleDifference = Math.Abs(current.Angle.Value - loopObj.Angle.Value);
                    double angleDifferenceAlternating = Math.PI;

                    if (loopObjPrev0.Angle != null && loopObjPrev1?.Angle != null && loopObjPrev2?.Angle != null)
                    {
                        angleDifferenceAlternating = Math.Abs(loopObjPrev1.Angle.Value - loopObj.Angle.Value);
                        angleDifferenceAlternating += Math.Abs(loopObjPrev2.Angle.Value - loopObjPrev0.Angle.Value);

                        double weight = 1.0;

                        // Be sure that one of the angles is very sharp, when other is wide
                        weight *= DiffUtils.ReverseLerp(Math.Min(loopObj.Angle.Value, loopObjPrev0.Angle.Value) * 180 / Math.PI, 20, 5);
                        weight *= DiffUtils.ReverseLerp(Math.Max(loopObj.Angle.Value, loopObjPrev0.Angle.Value) * 180 / Math.PI, 60, 120);

                        // Lerp between max angle difference and rescaled alternating difference, with more harsh scaling compared to normal difference
                        angleDifferenceAlternating = double.Lerp(Math.PI, 0.1 * angleDifferenceAlternating, weight);
                    }

                    double stackFactor = DiffUtils.Smootherstep(loopObj.LazyJumpDistance, 0, OsuDifficultyHitObject.NORMALISED_RADIUS);

                    constantAngleCount += Math.Cos(3 * Math.Min(double.DegreesToRadians(30), Math.Min(angleDifference, angleDifferenceAlternating) * stackFactor)) * longIntervalFactor;
                }

                currentTimeGap = current.StartTime - loopObj.StartTime;
                index++;

                loopObjPrev2 = loopObjPrev1;
                loopObjPrev1 = loopObjPrev0;
                loopObjPrev0 = loopObj;
            }

            return Math.Clamp(2 / constantAngleCount, 0.2, 1);
        }

        // Returns a nerfing factor for when objects are very distant in time, affecting reading less.
        private static double getTimeNerfFactor(double deltaTime)
        {
            return Math.Clamp(2 - deltaTime / (reading_window_size / 2), 0, 1);
        }

        private static double highBpmBonus(double ms) => 1 / (1 - DiffUtils.Pow(0.8, ms / 1000));
    }
}
