using System;
using System.Collections.Generic;
using System.IO;
using BGJ26.Potion;
using BGJ26.Story;
using UnityEditor;
using UnityEngine;

namespace BGJ26.Editor
{
    /// <summary>
    /// Drives DialogueRuntime + BrewSimulation with no scene.
    /// Menu: Tools/BGJ26/Run Story Smoke Test
    /// CLI:  -executeMethod BGJ26.Editor.StorySmokeTest.RunFromCli
    /// Output: Logs/story-smoke.txt
    /// </summary>
    public static class StorySmokeTest
    {
        private const string StoryFilePath =
            "Assets/_Project/Story/TestFixtures/main_board.json";

        // -----------------------------------------------------------------------

        [MenuItem("Tools/BGJ26/Run Story Smoke Test")]
        public static void RunFromMenu()
        {
            RunFromCli();
        }

        public static void RunFromCli()
        {
            var transcript = new List<string>();

            // ---- load chapter & brew config -----------------------------------
            StoryDoc doc;
            BrewConfig config;
            try
            {
                string json = File.ReadAllText(StoryFilePath);
                doc    = StoryDatabase.Parse(json, "main_board.json");
                config = StoryDatabase.LoadBrewConfig();
            }
            catch (Exception e)
            {
                transcript.Add($"SMOKE FAIL setup: {e.Message}");
                WriteLog(transcript);
                Debug.LogError("SMOKE FAIL setup: " + e.Message);
                EditorApplication.Exit(1);
                return;
            }

            transcript.Add("=== Story Smoke Test ===");
            transcript.Add($"Chapter: {doc.chapterId}  Nodes: {doc.nodes.Length}");
            transcript.Add(string.Empty);

            // ---- state --------------------------------------------------------
            int  passed   = 0;
            const int total = 13;
            bool anyFail  = false;
            string failSummary = "";

            // ---- helpers (non-local so goto labels compile cleanly) -----------

            // Returns true when strings match.
            bool Eq(string got, string expected) =>
                string.Equals(got, expected, StringComparison.Ordinal);

            // Returns true when floats match within 1e-4.
            bool EqF(float got, float expected) =>
                Mathf.Abs(got - expected) < 1e-4f;

            void LogCheck(string caseId, string field, bool ok, string expected, string got)
            {
                transcript.Add($"  {caseId} {field}: expected={expected} got={got} [{(ok ? "OK" : "FAIL")}]");
            }

            // Records a failure, writes the log, schedules exit, sets anyFail.
            void Fail(string caseId, string expected, string got)
            {
                string msg = $"SMOKE FAIL {caseId}: expected {expected} got {got}";
                transcript.Add(msg);
                anyFail     = true;
                failSummary = msg;
                WriteLog(transcript);
                Debug.LogError(msg);
            }

            // Performs the shared dialogue walk on a fresh runtime.
            // Returns true when the walk lands on iksir_yapimi_c8e8fa1b with AwaitingBrew.
            bool SharedWalk(DialogueRuntime rt)
            {
                rt.Advance();    // 1
                rt.Choose(0);    // 2
                rt.Advance();    // 3
                rt.Advance();    // 4
                rt.Choose(0);    // 5
                rt.Choose(0);    // 6
                rt.Choose(0);    // 7
                rt.Advance();    // 8
                return rt.AwaitingBrew && rt.Current != null
                    && rt.Current.id == "iksir_yapimi_c8e8fa1b";
            }

            DialogueRuntime MakeRuntime() =>
                new DialogueRuntime(doc, new StoryFlags());

            // ===================================================================
            // Case A — cursor at power_elixir centre (0.45,0.45), T=50
            // ===================================================================
            transcript.Add("--- Case A: power_elixir ---");
            {
                var rt  = MakeRuntime();
                var sim = new BrewSimulation(config);

                if (!SharedWalk(rt))
                {
                    Fail("A", "iksir_yapimi_c8e8fa1b/AwaitingBrew",
                              rt.Current?.id ?? "null");
                    goto CaseB;
                }

                sim.SetPositionForTest(new Vector2(0.45f, 0.45f));
                // T stays at 50 (default)

                var r = sim.Resolve(rt.CurrentTargetEmotions);
                transcript.Add($"  BrewResult: {r}");

                bool okId  = Eq(r.EmotionId, "power_elixir");
                bool okCls = EqF(r.Closeness, 1.00f);
                bool okFl  = r.Flaw == BrewFlaw.None;
                LogCheck("A", "EmotionId",  okId,  "power_elixir", r.EmotionId);
                LogCheck("A", "Closeness",  okCls, "1.0000",       r.Closeness.ToString("F4"));
                LogCheck("A", "Flaw",       okFl,  "None",         r.Flaw.ToString());

                if (!okId || !okCls || !okFl)
                {
                    Fail("A", "power_elixir/1.00/None", r.ToString());
                    goto CaseB;
                }

                rt.SubmitPotion(r);

                bool okNode    = Eq(rt.Current.id, "guc_5ba18450");
                bool okOutcome = rt.FinalOutcome == Outcome.Neutral;
                LogCheck("A", "node",    okNode,    "guc_5ba18450", rt.Current.id);
                LogCheck("A", "outcome", okOutcome, "Neutral",      rt.FinalOutcome.ToString());

                if (!okNode || !okOutcome)
                {
                    Fail("A", "guc_5ba18450/Neutral",
                              $"{rt.Current.id}/{rt.FinalOutcome}");
                    goto CaseB;
                }

                transcript.Add("  PASS");
                passed++;
            }

            CaseB:
            // ===================================================================
            // Case B — cursor at wisdom_elixir centre (-0.45,-0.45), T=50
            // ===================================================================
            transcript.Add("--- Case B: wisdom_elixir ---");
            {
                var rt  = MakeRuntime();
                var sim = new BrewSimulation(config);

                if (!SharedWalk(rt))
                {
                    Fail("B", "iksir_yapimi_c8e8fa1b/AwaitingBrew",
                              rt.Current?.id ?? "null");
                    goto CaseC;
                }

                sim.SetPositionForTest(new Vector2(-0.45f, -0.45f));

                var r = sim.Resolve(rt.CurrentTargetEmotions);
                transcript.Add($"  BrewResult: {r}");

                bool okId  = Eq(r.EmotionId, "wisdom_elixir");
                bool okCls = EqF(r.Closeness, 1.00f);
                bool okFl  = r.Flaw == BrewFlaw.None;
                LogCheck("B", "EmotionId",  okId,  "wisdom_elixir", r.EmotionId);
                LogCheck("B", "Closeness",  okCls, "1.0000",        r.Closeness.ToString("F4"));
                LogCheck("B", "Flaw",       okFl,  "None",          r.Flaw.ToString());

                if (!okId || !okCls || !okFl)
                {
                    Fail("B", "wisdom_elixir/1.00/None", r.ToString());
                    goto CaseC;
                }

                rt.SubmitPotion(r);

                bool okNode    = Eq(rt.Current.id, "bilge_9805e2c2");
                bool okOutcome = rt.FinalOutcome == Outcome.Neutral;
                LogCheck("B", "node",    okNode,    "bilge_9805e2c2", rt.Current.id);
                LogCheck("B", "outcome", okOutcome, "Neutral",        rt.FinalOutcome.ToString());

                if (!okNode || !okOutcome)
                {
                    Fail("B", "bilge_9805e2c2/Neutral",
                              $"{rt.Current.id}/{rt.FinalOutcome}");
                    goto CaseC;
                }

                transcript.Add("  PASS");
                passed++;
            }

            CaseC:
            // ===================================================================
            // Case C — cursor at (0,0), T=50 — no overlap → miss
            // ===================================================================
            transcript.Add("--- Case C: miss ---");
            {
                var rt  = MakeRuntime();
                var sim = new BrewSimulation(config);

                if (!SharedWalk(rt))
                {
                    Fail("C", "iksir_yapimi_c8e8fa1b/AwaitingBrew",
                              rt.Current?.id ?? "null");
                    goto CaseD;
                }

                // cursor stays at (0,0), T stays at 50 — default after construction
                var r = sim.Resolve(rt.CurrentTargetEmotions);
                transcript.Add($"  BrewResult: {r}");

                bool okId  = Eq(r.EmotionId, "");
                bool okCls = EqF(r.Closeness, 0.00f);
                bool okFl  = r.Flaw == BrewFlaw.None;
                LogCheck("C", "EmotionId",  okId,  "(empty)", r.EmotionId == "" ? "(empty)" : r.EmotionId);
                LogCheck("C", "Closeness",  okCls, "0.0000",  r.Closeness.ToString("F4"));
                LogCheck("C", "Flaw",       okFl,  "None",    r.Flaw.ToString());

                if (!okId || !okCls || !okFl)
                {
                    Fail("C", "(miss)/0.00/None", r.ToString());
                    goto CaseD;
                }

                rt.SubmitPotion(r);

                bool okNode    = Eq(rt.Current.id, "iksir_yapimi_c8e8fa1b__wrong");
                bool okOutcome = rt.FinalOutcome == Outcome.Bad;
                LogCheck("C", "node",    okNode,    "iksir_yapimi_c8e8fa1b__wrong", rt.Current.id);
                LogCheck("C", "outcome", okOutcome, "Bad",                           rt.FinalOutcome.ToString());

                if (!okNode || !okOutcome)
                {
                    Fail("C", "iksir_yapimi_c8e8fa1b__wrong/Bad",
                              $"{rt.Current.id}/{rt.FinalOutcome}");
                    goto CaseD;
                }

                transcript.Add("  PASS");
                passed++;
            }

            CaseD:
            // ===================================================================
            // Case D — 4 drops altin_defne at grind ground (2.0), T=50
            //   per drop: P += (1,0) * 0.12 * 2.0 * 1.0 = 0.24  → (0.96, 0)
            //   Mobility = 1 + (50-50)*0.01 = 1.00
            //   CursorRadius = 0.18 + (50-50)*0.004 = 0.18
            // ===================================================================
            transcript.Add("--- Case D: altin_defne × 4 ---");
            {
                var sim = new BrewSimulation(config);
                for (int i = 0; i < 4; i++)
                    sim.AddDrop("altin_defne", config.tuning.grindGround);

                float expX   = 0.96f;
                float expY   = 0.00f;
                float expMob = 1.00f;
                float expRad = 0.18f;

                bool okX   = EqF(sim.Position.x,   expX);
                bool okY   = EqF(sim.Position.y,   expY);
                bool okMob = EqF(sim.Mobility,      expMob);
                bool okRad = EqF(sim.CursorRadius,  expRad);
                LogCheck("D", "Position.x",   okX,   expX.ToString("F4"),   sim.Position.x.ToString("F4"));
                LogCheck("D", "Position.y",   okY,   expY.ToString("F4"),   sim.Position.y.ToString("F4"));
                LogCheck("D", "Mobility",     okMob, expMob.ToString("F4"), sim.Mobility.ToString("F4"));
                LogCheck("D", "CursorRadius", okRad, expRad.ToString("F4"), sim.CursorRadius.ToString("F4"));

                if (!okX || !okY || !okMob || !okRad)
                {
                    Fail("D", $"({expX},{expY})/mob={expMob}/rad={expRad}",
                              $"({sim.Position.x:F4},{sim.Position.y:F4})/mob={sim.Mobility:F4}/rad={sim.CursorRadius:F4}");
                    goto CaseE;
                }

                transcript.Add("  PASS");
                passed++;
            }

            CaseE:
            // ===================================================================
            // Case E — ChangeTemperature(+45) → T=95
            //   CursorRadius = clamp(0.18 + 45*0.004, 0.06, 0.40) = 0.36
            //   Mobility     = clamp(1 + 45*0.01, 0, 2) = 1.45
            //   CurrentFlaw  = Overheated (T > 90)
            // ===================================================================
            transcript.Add("--- Case E: overheat ---");
            {
                var sim = new BrewSimulation(config);
                sim.ChangeTemperature(+45f);  // 50 + 45 = 95

                float expRad = Mathf.Clamp(0.18f + 45f * 0.0040f, 0.06f, 0.40f);  // 0.36
                float expMob = Mathf.Clamp(1f    + 45f * 0.0100f, 0f,    2f);      // 1.45
                BrewFlaw expFl = BrewFlaw.Overheated;

                bool okRad = EqF(sim.CursorRadius,  expRad);
                bool okFl  = sim.CurrentFlaw == expFl;
                bool okMob = EqF(sim.Mobility,      expMob);
                LogCheck("E", "CursorRadius", okRad, expRad.ToString("F4"), sim.CursorRadius.ToString("F4"));
                LogCheck("E", "CurrentFlaw",  okFl,  expFl.ToString(),      sim.CurrentFlaw.ToString());
                LogCheck("E", "Mobility",     okMob, expMob.ToString("F4"), sim.Mobility.ToString("F4"));

                if (!okRad || !okFl || !okMob)
                {
                    Fail("E", $"rad={expRad}/Overheated/mob={expMob}",
                              $"rad={sim.CursorRadius:F4}/{sim.CurrentFlaw}/mob={sim.Mobility:F4}");
                    goto CaseF;
                }

                transcript.Add("  PASS");
                passed++;
            }

            CaseF:
            // ===================================================================
            // Case F — ChangeTemperature(-45) → T=5
            //   Mobility = 0 (T < crystallizeAt=10)
            //   CurrentFlaw = Crystallized
            //   Drop ejderha_nefesi → Position stays (0,0) because M=0
            // ===================================================================
            transcript.Add("--- Case F: crystallized ---");
            {
                var sim = new BrewSimulation(config);
                sim.ChangeTemperature(-45f);  // 50 - 45 = 5

                bool okMob = EqF(sim.Mobility,  0.00f);
                bool okFl  = sim.CurrentFlaw == BrewFlaw.Crystallized;
                LogCheck("F", "Mobility",    okMob, "0.0000",         sim.Mobility.ToString("F4"));
                LogCheck("F", "CurrentFlaw", okFl,  "Crystallized",   sim.CurrentFlaw.ToString());

                if (!okMob || !okFl)
                {
                    Fail("F", "Mobility=0/Crystallized",
                              $"mob={sim.Mobility:F4}/{sim.CurrentFlaw}");
                    goto Done;
                }

                // Drop ejderha_nefesi (dir=(0,1)) — M=0 so position must not move
                sim.AddDrop("ejderha_nefesi", config.tuning.grindWhole);

                bool okX = EqF(sim.Position.x, 0f);
                bool okY = EqF(sim.Position.y, 0f);
                LogCheck("F", "Position.x after drop", okX, "0.0000", sim.Position.x.ToString("F4"));
                LogCheck("F", "Position.y after drop", okY, "0.0000", sim.Position.y.ToString("F4"));

                if (!okX || !okY)
                {
                    Fail("F", "(0,0) after drop", $"({sim.Position.x:F4},{sim.Position.y:F4})");
                    goto Done;
                }

                transcript.Add("  PASS");
                passed++;
            }


            // ===================================================================
            // Case G — Stir maths
            // ===================================================================
            transcript.Add("--- Case G: stir ---");
            {
                var sim = new BrewSimulation(config);
                var tuning = config.tuning;

                // 1. Mobility scaling: fresh sim Mobility==1.0 at tempNeutral=50
                float m = sim.Mobility;
                sim.Stir(new Vector2(1f, 0f));
                bool okX = EqF(sim.Position.x, m);
                bool okY = EqF(sim.Position.y, 0f);
                LogCheck("G", "Stir.x", okX, m.ToString("F4"), sim.Position.x.ToString("F4"));
                LogCheck("G", "Stir.y", okY, "0.0000",         sim.Position.y.ToString("F4"));
                if (!okX || !okY)
                { Fail("G", $"x={m:F4}/y=0", $"x={sim.Position.x:F4}/y={sim.Position.y:F4}"); goto Done; }

                // 2. Clamp: huge stir must not leave the map
                sim.Stir(new Vector2(10000f, 0f));
                bool okClamp = EqF(sim.Position.magnitude, tuning.mapRadius);
                LogCheck("G", "Clamp", okClamp, tuning.mapRadius.ToString("F4"), sim.Position.magnitude.ToString("F4"));
                if (!okClamp)
                { Fail("G", $"mag={tuning.mapRadius:F4}", $"mag={sim.Position.magnitude:F4}"); goto Done; }

                // 3. No side effects: drop count and temperature must be untouched by stirring
                bool okDrop = sim.DropCount == 0;
                bool okTemp = EqF(sim.Temperature, tuning.tempNeutral);
                LogCheck("G", "DropCount",   okDrop, "0",    sim.DropCount.ToString());
                LogCheck("G", "Temperature", okTemp, tuning.tempNeutral.ToString("F4"), sim.Temperature.ToString("F4"));
                if (!okDrop || !okTemp)
                { Fail("G", "drop=0/temp=neutral", $"drop={sim.DropCount}/temp={sim.Temperature:F4}"); goto Done; }

                transcript.Add("  PASS");
                passed++;
            }

            // ===================================================================
            // Case H — Alembic grain queue. Grinding is optional: an unground leaf
            // dropped straight in counts grindWhole, one crushed in the mortar
            // counts grindGround (2x). Grains distil in the order they landed.
            // ===================================================================
            transcript.Add("--- Case H: alembic grain queue ---");
            {
                var bench  = new BrewBench();
                var tuning = config.tuning;

                // 1. An empty alembic is inert, and a grain with no herb is refused.
                bool okEmpty = !bench.TryTakeGrain(out _)
                            && bench.Count == 0
                            && !bench.AlembicLoaded
                            && !bench.AddGrain(string.Empty, false)
                            && bench.Count == 0;
                LogCheck("H", "EmptyAlembic", okEmpty, "no-op", okEmpty ? "no-op" : "mutated");
                if (!okEmpty) { Fail("H", "empty alembic is inert", "it changed state"); goto Done; }

                // 2. Grains queue up, keeping the ground state they arrived with.
                bool okAdd = bench.AddGrain("ejderha_nefesi", false)
                          && bench.AddGrain("altin_defne", true)
                          && bench.Count == 2
                          && bench.AlembicLoaded;
                LogCheck("H", "Queued", okAdd, "2", bench.Count.ToString());
                if (!okAdd) { Fail("H", "2 queued grains", $"{bench.Count}"); goto Done; }

                // 3. They come back out first-in-first-out, ground state intact.
                bool okFirst = bench.TryTakeGrain(out var g1)
                            && Eq(g1.HerbId, "ejderha_nefesi") && !g1.IsGround
                            && bench.Count == 1;
                LogCheck("H", "FifoFirst", okFirst, "ejderha_nefesi/whole",
                    $"{g1.HerbId}/{(g1.IsGround ? "ground" : "whole")}");
                if (!okFirst) { Fail("H", "ejderha_nefesi/whole first", $"{g1.HerbId}"); goto Done; }

                bool okSecond = bench.TryTakeGrain(out var g2)
                             && Eq(g2.HerbId, "altin_defne") && g2.IsGround
                             && bench.Count == 0;
                LogCheck("H", "FifoSecond", okSecond, "altin_defne/ground",
                    $"{g2.HerbId}/{(g2.IsGround ? "ground" : "whole")}");
                if (!okSecond) { Fail("H", "altin_defne/ground second", $"{g2.HerbId}"); goto Done; }

                // 4. Draining past the end is a no-op, and Clear empties a loaded queue.
                bench.AddGrain("gece_golgesi", true);
                bench.Clear();
                bool okDrained = !bench.TryTakeGrain(out _) && bench.Count == 0;
                LogCheck("H", "Drained", okDrained, "0", bench.Count.ToString());
                if (!okDrained) { Fail("H", "drained alembic is inert", $"{bench.Count}"); goto Done; }

                // 5. Grinding doubles a drop: ground is worth exactly two whole leaves.
                bool okRatio = EqF(tuning.grindGround, tuning.grindWhole * 2f);
                LogCheck("H", "GrindRatio", okRatio,
                    (tuning.grindWhole * 2f).ToString("F4"), tuning.grindGround.ToString("F4"));
                if (!okRatio) { Fail("H", $"{tuning.grindWhole * 2f:F4}", $"{tuning.grindGround:F4}"); goto Done; }

                // 6. One whole and one ground drop of ejderha_nefesi (dir 0,+1) move the
                //    cursor north by dropStep * (grindWhole + grindGround); mobility is
                //    1.0 at neutral heat.
                var sim = new BrewSimulation(config);
                sim.AddDrop("ejderha_nefesi", tuning.grindWhole);
                sim.AddDrop("ejderha_nefesi", tuning.grindGround);
                float expectedY = tuning.dropStep * (tuning.grindWhole + tuning.grindGround);
                bool okDrop = EqF(sim.Position.y, expectedY) && EqF(sim.Position.x, 0f);
                LogCheck("H", "DistilledDrops", okDrop,
                    $"x=0.0000/y={expectedY:F4}", $"x={sim.Position.x:F4}/y={sim.Position.y:F4}");
                if (!okDrop) { Fail("H", $"y={expectedY:F4}", $"y={sim.Position.y:F4}"); goto Done; }

                transcript.Add("  PASS");
                passed++;
            }

            // ===================================================================
            // Case I — Fragment portions. A crushed leaf bursts into N fragments that
            // together are worth exactly what one ground leaf was worth; grindGround
            // halved equals grindWhole; AddGrain's default portion is a whole leaf.
            // ===================================================================
            transcript.Add("--- Case I: fragment portions ---");
            {
                var tuning = config.tuning;

                // 1. Four quarter-portion ground grains distil to the same cursor as
                //    one whole-portion ground grain: fragments reconstitute one leaf.
                var simA = new BrewSimulation(config);
                var benchA = new BrewBench();
                for (int i = 0; i < 4; i++) benchA.AddGrain("ejderha_nefesi", true, 0.25f);
                for (int i = 0; i < 4; i++)
                {
                    benchA.TryTakeGrain(out var g);
                    simA.AddDrop(g.HerbId, tuning.grindGround * g.Portion);
                }

                var simB = new BrewSimulation(config);
                var benchB = new BrewBench();
                benchB.AddGrain("ejderha_nefesi", true, 1f);
                benchB.TryTakeGrain(out var gWhole);
                simB.AddDrop(gWhole.HerbId, tuning.grindGround * gWhole.Portion);

                bool okSplit = EqF(simA.Position.x, simB.Position.x) && EqF(simA.Position.y, simB.Position.y);
                LogCheck("I", "PortionSplit", okSplit,
                    $"x={simB.Position.x:F4}/y={simB.Position.y:F4}", $"x={simA.Position.x:F4}/y={simA.Position.y:F4}");
                if (!okSplit) { Fail("I", "fragments == one ground leaf", $"x={simA.Position.x:F4}/y={simA.Position.y:F4}"); goto Done; }

                // 2. A half-portion ground grain is worth exactly one whole-portion
                //    whole grain (grindGround * 0.5 == grindWhole).
                var simC = new BrewSimulation(config);
                simC.AddDrop("ejderha_nefesi", tuning.grindGround * 0.5f);

                var simD = new BrewSimulation(config);
                simD.AddDrop("ejderha_nefesi", tuning.grindWhole * 1f);

                bool okHalf = EqF(simC.Position.x, simD.Position.x) && EqF(simC.Position.y, simD.Position.y);
                LogCheck("I", "HalfGroundEqualsWhole", okHalf,
                    $"x={simD.Position.x:F4}/y={simD.Position.y:F4}", $"x={simC.Position.x:F4}/y={simC.Position.y:F4}");
                if (!okHalf) { Fail("I", "half-ground == whole", $"x={simC.Position.x:F4}/y={simC.Position.y:F4}"); goto Done; }

                // 3. AddGrain's default portion is a whole leaf.
                var benchE = new BrewBench();
                benchE.AddGrain("ejderha_nefesi", false);
                benchE.TryTakeGrain(out var gDefault);
                bool okDefault = EqF(gDefault.Portion, 1f);
                LogCheck("I", "DefaultPortionWhole", okDefault, "1.0000", gDefault.Portion.ToString("F4"));
                if (!okDefault) { Fail("I", "default portion 1.0", $"{gDefault.Portion:F4}"); goto Done; }

                transcript.Add("  PASS");
                passed++;
            }

            // ===================================================================
            // Case J — EmotionLayout randomization invariants. Mirrors production usage
            // (BrewView.Setup scopes Randomize to the current chapter's own targetEmotions,
            // not every emotion in _brewing.json at once — see EmotionLayout.Randomize):
            // for every brew node in every loaded chapter, placing just that node's own
            // targetEmotions subset must land every recipe-driven emotion within
            // [recipeMinDist, recipeMaxDist], every recipe/catch-all emotion's circle fully
            // inside the map disk (mapRadius) and clear of every herb's direction ray, for
            // many independent seeds. Inter-circle overlap beyond OverlapTolerance is a hard
            // failure (a real placement regression); overlap within tolerance matches the
            // already-accepted rare best-clearance fallback (see EmotionLayout) and is only
            // a transcript warning, not a failure.
            // ===================================================================
            transcript.Add("--- Case J: emotion layout randomization ---");
            {
                const float OverlapTolerance = 0.05f;
                const int SeedsPerBrewNode = 200;
                bool okJ = true;
                string badDetail = "";

                // customer_02_burokrat's brew node must list 'uyumsuz' so its catch-all
                // knob actually renders/resolves — this is the regression the original
                // bug report was about.
                var burokratDoc = StoryDatabase.Parse(
                    File.ReadAllText("Assets/_Project/Story/Resources/Story/customer_02_burokrat.json"),
                    "customer_02_burokrat.json");
                bool burokratOk = false;
                foreach (var n in burokratDoc.nodes)
                {
                    if (n.kindEnum != NodeKind.Brew) continue;
                    burokratOk = Array.IndexOf(n.targetEmotions, "uyumsuz") >= 0;
                    break;
                }
                if (!burokratOk)
                {
                    okJ = false;
                    badDetail = "customer_02_burokrat brew node targetEmotions missing 'uyumsuz'";
                }

                var jChapters = StoryDatabase.LoadChapters();
                var brewNodes = new List<(string chapterId, StoryNode node)>();
                foreach (var cdoc in jChapters)
                    foreach (var n in cdoc.nodes)
                        if (n.kindEnum == NodeKind.Brew && n.targetEmotions.Length > 0)
                            brewNodes.Add((cdoc.chapterId, n));

                foreach (var (chapterId, brewNode) in brewNodes)
                {
                    if (!okJ) break;
                    for (int seed = 0; seed < SeedsPerBrewNode && okJ; seed++)
                    {
                        var jConfig = StoryDatabase.LoadBrewConfig();
                        BGJ26.Potion.EmotionLayout.Randomize(jConfig, new System.Random(seed), brewNode.targetEmotions);
                        var t = jConfig.tuning;

                        var placed = new List<EmotionNode>();
                        foreach (string eid in brewNode.targetEmotions)
                        {
                            var node = jConfig.Emotion(eid);
                            if (node == null || (!node.HasRecipe && !node.catchAll)) continue;

                            if (node.HasRecipe)
                            {
                                float rdist = node.Centre.magnitude;
                                if (rdist < t.recipeMinDist - 1e-3f || rdist > t.recipeMaxDist + 1e-3f)
                                {
                                    okJ = false;
                                    badDetail = $"{chapterId}/seed {seed}: '{node.id}' dist={rdist:F4} outside [{t.recipeMinDist:F4},{t.recipeMaxDist:F4}]";
                                    break;
                                }
                            }

                            float dist = node.Centre.magnitude;
                            if (dist + node.radius > t.mapRadius + 1e-3f)
                            {
                                okJ = false;
                                badDetail = $"{chapterId}/seed {seed}: '{node.id}' edge at dist+radius={dist + node.radius:F4} exceeds mapRadius={t.mapRadius:F4}";
                                break;
                            }

                            foreach (var herb in jConfig.herbs)
                            {
                                Vector2 h = herb.Direction.normalized;
                                float proj = Vector2.Dot(node.Centre, h);
                                float rayDist = proj <= 0f ? node.Centre.magnitude : (node.Centre - h * proj).magnitude;
                                if (rayDist <= node.radius + t.baseRadius)
                                {
                                    okJ = false;
                                    badDetail = $"{chapterId}/seed {seed}: '{node.id}' overlaps herb '{herb.id}' ray (d={rayDist:F4})";
                                    break;
                                }
                            }
                            if (!okJ) break;

                            foreach (var other in placed)
                            {
                                float d = Vector2.Distance(node.Centre, other.Centre);
                                if (d <= node.radius + other.radius)
                                {
                                    float overlap = (node.radius + other.radius) - d;
                                    if (overlap > OverlapTolerance)
                                    {
                                        okJ = false;
                                        badDetail = $"{chapterId}/seed {seed}: '{node.id}' overlaps '{other.id}' by {overlap:F4} (exceeds tolerance {OverlapTolerance:F4})";
                                        break;
                                    }
                                    transcript.Add($"  warn: {chapterId}/seed {seed}: '{node.id}' overlaps '{other.id}' by {overlap:F4} (within fallback tolerance)");
                                }
                            }
                            if (!okJ) break;

                            placed.Add(node);
                        }
                    }
                }

                LogCheck("J", "LayoutInvariants", okJ,
                    $"no overlap/out-of-range over {SeedsPerBrewNode} seeds per brew node ({brewNodes.Count} brew node(s))",
                    okJ ? "ok" : badDetail);
                if (!okJ) { Fail("J", "no overlap/out-of-range per brew node's own targetEmotions", badDetail); goto Done; }

                transcript.Add("  PASS");
                passed++;
            }

            // ===================================================================
            // Case K — Mortar containment. A ground fragment pushed past the bowl's
            // interior bounds is snapped back inside with margin, and only the
            // velocity component pointing further out is killed.
            // ===================================================================
            transcript.Add("--- Case K: mortar containment ---");
            {
                var interior = new Bounds(Vector3.zero, new Vector3(2f, 1f, 1f));
                var vel = new Vector2(3f, -1f);
                var pos = BGJ26.Bench.MortarBowl.ClampToInterior(interior, new Vector2(1.4f, 0f), ref vel, 0.02f);

                bool okPos = EqF(pos.x, 0.98f) && EqF(pos.y, 0f);
                LogCheck("K", "ClampPosition", okPos, "x=0.9800/y=0.0000", $"x={pos.x:F4}/y={pos.y:F4}");
                if (!okPos) { Fail("K", "x=0.9800/y=0.0000", $"x={pos.x:F4}/y={pos.y:F4}"); goto Done; }

                bool okVel = EqF(vel.x, 0f) && EqF(vel.y, -1f);
                LogCheck("K", "ClampVelocity", okVel, "x=0.0000/y=-1.0000", $"x={vel.x:F4}/y={vel.y:F4}");
                if (!okVel) { Fail("K", "x=0.0000/y=-1.0000", $"x={vel.x:F4}/y={vel.y:F4}"); goto Done; }

                // A point already inside the margin is left untouched.
                var insideVel = new Vector2(0.1f, 0.1f);
                var insidePos = BGJ26.Bench.MortarBowl.ClampToInterior(interior, new Vector2(0f, 0f), ref insideVel, 0.02f);
                bool okInside = EqF(insidePos.x, 0f) && EqF(insidePos.y, 0f)
                             && EqF(insideVel.x, 0.1f) && EqF(insideVel.y, 0.1f);
                LogCheck("K", "NoOpInside", okInside, "unchanged", $"pos={insidePos}/vel={insideVel}");
                if (!okInside) { Fail("K", "unchanged", $"pos={insidePos}/vel={insideVel}"); goto Done; }

                transcript.Add("  PASS");
                passed++;
            }

            // ===================================================================
            // Case L — Mortar containment while tilted. The world-space axis-aligned
            // bounds of a rotated interior collider is larger than the collider's true
            // rotated footprint, so clamping must happen in the interior's own local
            // (unrotated) space, not against its world AABB. A point just outside a
            // 45-degree-rotated 2x0.6 box, but still inside that box's AABB, must be
            // pulled back to the box's true rotated edge.
            // ===================================================================
            transcript.Add("--- Case L: mortar containment while tilted ---");
            {
                var go = new GameObject("smoketest_interior");
                try
                {
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.Euler(0f, 0f, 45f);

                    var vel = Vector2.zero;
                    var pos = BGJ26.Bench.MortarBowl.ClampToInterior(
                        go.transform, Vector2.zero, new Vector2(2f, 0.6f),
                        new Vector2(0.85f, 0.85f), ref vel, 0f);

                    bool okRotated = EqF(pos.x, 0.70710678f) && EqF(pos.y, 0.70710678f);
                    LogCheck("L", "ClampRotated", okRotated, "x=0.7071/y=0.7071", $"x={pos.x:F4}/y={pos.y:F4}");
                    if (!okRotated) { Fail("L", "x=0.7071/y=0.7071", $"x={pos.x:F4}/y={pos.y:F4}"); goto Done; }

                    transcript.Add("  PASS");
                    passed++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            // ===================================================================
            // Case M — Mortar grab-offset. The grab collider is shifted off the pivot
            // (demo_Scene: offset {0, 0.3}), so dragging must keep the point actually
            // clicked under the cursor rather than snapping the pivot onto the raw
            // cursor position.
            // ===================================================================
            transcript.Add("--- Case M: mortar grab-offset ---");
            {
                // Click lands 0.3 above the pivot (rim collider). With no tilt, the
                // pivot must move by exactly the cursor's delta since grab, not jump to
                // wherever the cursor currently is.
                var offset = BGJ26.Bench.MortarHandling.ComputeLocalGrabOffset(
                    new Vector2(0f, 0f), new Vector2(0f, 0.3f), 0f);
                var target = BGJ26.Bench.MortarHandling.ComputeDragTarget(
                    new Vector2(2f, 1.3f), offset, 0f);

                bool okStraight = EqF(target.x, 2f) && EqF(target.y, 1f);
                LogCheck("M", "PivotFollowsDelta", okStraight, "x=2.0000/y=1.0000", $"x={target.x:F4}/y={target.y:F4}");
                if (!okStraight) { Fail("M", "x=2.0000/y=1.0000", $"x={target.x:F4}/y={target.y:F4}"); goto Done; }

                // Tilting the body between grab and this frame must rotate the stored
                // offset along with it, so the same material point stays under the
                // (stationary) cursor instead of drifting as the mortar tips.
                var tiltOffset = BGJ26.Bench.MortarHandling.ComputeLocalGrabOffset(
                    new Vector2(0f, 0f), new Vector2(1f, 0f), 0f);
                var tiltTarget = BGJ26.Bench.MortarHandling.ComputeDragTarget(
                    new Vector2(1f, 0f), tiltOffset, 90f);

                bool okTilted = EqF(tiltTarget.x, 1f) && EqF(tiltTarget.y, -1f);
                LogCheck("M", "OffsetRotatesWithTilt", okTilted, "x=1.0000/y=-1.0000", $"x={tiltTarget.x:F4}/y={tiltTarget.y:F4}");
                if (!okTilted) { Fail("M", "x=1.0000/y=-1.0000", $"x={tiltTarget.x:F4}/y={tiltTarget.y:F4}"); goto Done; }

                transcript.Add("  PASS");
                passed++;
            }

            Done:
            transcript.Add(string.Empty);

            if (anyFail)
            {
                // failSummary already written to file; write final tally too
                transcript.Add($"SMOKE FAIL — {passed}/{total} passed");
                WriteLog(transcript);
                EditorApplication.Exit(1);
            }
            else
            {
                transcript.Add($"SMOKE OK {passed}/{total}");
                WriteLog(transcript);
                Debug.Log($"SMOKE OK {passed}/{total}. See Logs/story-smoke.txt");
            }
        }

        // -----------------------------------------------------------------------

        private static void WriteLog(List<string> lines)
        {
            string logsDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
            Directory.CreateDirectory(logsDir);
            File.WriteAllText(Path.Combine(logsDir, "story-smoke.txt"),
                string.Join("\n", lines));
        }
    }
}
