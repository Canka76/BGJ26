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
Final review: fresh reviewer agent (TechnicalParrot) dispatched against
branch diff 601f7f1..c7e2d9560e. Verdict: no Critical findings; one
Important finding — ClampToInterior fed `_interiorTrigger.bounds` (world
AABB), which is looser than the box's true rotated footprint once
MortarHandling rotates the sealed bowl during the drag-to-tilt gesture
(0-60 degrees, before the lid opens), letting fragments sit outside the
bowl's real wall while still reported "contained" — directly undermining
review focus #3. Two Minor/declined items (margin-vs-box-size guard,
theoretical _contents staleness on forced pool recycling) were declined
by the reviewer as not provably reachable with current tunables/flow;
accepted as Final: Ruling — not fixed, cost if wrong: negligible given
_clampMargin=0.02 against a ~0.79x0.51 box, and the despawn path already
exits the interior trigger before deactivation.
Final: fixed the Important finding — added a Transform-aware
`ClampToInterior(Transform, Vector2 offset, Vector2 size, Vector2
worldPos, ref Vector2 worldVel, float margin)` overload that clamps in
the interior collider's own local (unrotated, unscaled) space via
InverseTransformPoint/TransformPoint, then wired FixedUpdate to call it
with the live BoxCollider2D's offset/size instead of its world bounds.
New StorySmokeTest Case L (total bumped 11->12) reproduces the bug with a
45-degree-rotated 2x0.6 box and a point inside the naive AABB but outside
the true rotated footprint, asserting the corrected clamp position
(0.7071, 0.7071). Compiled clean (0 errors) before the MCP Unity bridge
became unresponsive; the actual "SMOKE OK 12/12" run confirming RED->GREEN
was not completed in this session because of that outage — left for a
follow-up Unity-side run, NOT claimed as verified here.

