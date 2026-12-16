# 0003: Live rooms scoring formula 

Each submitted answer is calculated using the formula:

> **Score** = Base Points × Speed Factor × Streak Multiplier × Partial Credit

The final value is rounded to the nearest integer (`MidpointRounding.AwayFromZero`).

## **Terms**
* **Base Points:** `100` for a correct answer (`0` if incorrect).
* **Speed Factor:** Decreases linearly from `1.0` at `0s` elapsed down to a floor of `0.5` at the question's time limit: `max(0.5, 1.0 - 0.5 * (elapsedSeconds / timeLimitSeconds))`
* **Streak Multiplier:** Adds `10%` (`0.10`) per consecutive correct answer prior to the current question, capped at `1.5`: `min(1.5, 1.0 + 0.10 * streak)`. 
Answering incorrectly or letting a question expire without answering resets the streak to `0`.
* **Partial Credit:** `1.0` for single-choice questions (`0.0` when incorrect; reserved for future multi-part question types).