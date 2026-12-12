# SDD ledger — plan: local://mortar-crush-feel-plan.md

Pre-flight: Task 2 consumes nothing Task 1 produces (Task 1 touches
LeafFragmentPool.cs, Task 2 touches MortarBowl.cs + StorySmokeTest.cs) —
no shared interface conflict between the two tasks.

Ruling: Plan's Task 2 Step 1 assumed Case I (ending at the then-believed
line 539) was the last case in StorySmokeTest.cs and instructed inserting
a new "Case J" there. Reading the live file shows Cases A-J already exist
(10 cases total, matching the file's `const int total = 10`); the real
last case is J ("EmotionLayout randomization invariants"), ending at line
614, immediately before the `Done:` label (line 616). Deviation: the new
containment test is added as **Case K**, inserted after the existing Case
J block (after line 614) and before `Done:`, and `const int total = 10`
(line 58) is bumped to `11`. Cost if wrong: none — this is a pure
labeling/insertion-point correction; the test's assertions and the
production code under test (MortarBowl.ClampToInterior) are unchanged
from the plan's spec.
