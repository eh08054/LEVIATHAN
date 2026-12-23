using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The first-month tutorial in the control room (mock-up Tools/Mockups/03_title/room_tutorial.html): the room's lights go
    // down around the one thing to press (a soft hole in the darkness and the desk lamp's pool instead of hard black
    // bands), a red grease-pencil ring and a scrawled word mark it, and the overseer 윤재희's training notebook says why
    // (the body) and what to press (one boxed line with the key). While time runs the notebook folds into a slip in the
    // right column, where '지금 할 일' would stand. The four tour shades still block clicks outside the target; here they
    // are clear and the darkness is drawn by the elements below. Step logic and every tut-* name stay in OpsTutorial.cs.
    public partial class OpsScreen
    {
        readonly VisualElement[] rtDark = new VisualElement[4];
        VisualElement rtHole, rtPool, rtRing, rtTodo, rtWho;
        Label rtScrawl, rtCap, rtDo, rtOrgN;
        Rect rtRingBox;

        const float RoomDark = 0.72f, RoomDarkModal = 0.42f;

        void BuildRoomTutorial()
        {
            tutLayer.AddToClassList("rmtu");
            for (int i = 0; i < 4; i++)
            {
                rtDark[i] = Add(tutLayer, "rmtu-dark");
                rtDark[i].pickingMode = PickingMode.Ignore;
                rtDark[i].PlaceBehind(tutShades[0]);
            }
            rtHole = Add(tutLayer, "rmtu-hole");
            rtHole.style.backgroundImage = Kit4("spot_hole");
            rtPool = Add(tutLayer, "rmtu-pool");
            rtPool.style.backgroundImage = Kit4("lamp");
            rtRing = Add(tutLayer, "rmtu-ring");
            rtRing.generateVisualContent += DrawPencilRing;
            rtScrawl = Text(tutLayer, "", "rm-l rm-hand rmtu-scrawl");
            foreach (var e in new VisualElement[] { rtHole, rtPool, rtRing, rtScrawl })
            {
                e.pickingMode = PickingMode.Ignore;
                e.PlaceBehind(tutShades[0]);
            }
            foreach (var s in tutShades)
                s.AddToClassList("rmtu-block");

            // the notebook
            tutCard.Clear();
            tutCard.AddToClassList("rmtu-nb");
            Add(tutCard, "rmtu-margin").pickingMode = PickingMode.Ignore;
            var spiral = Add(tutCard, "rmtu-spiral");
            spiral.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < 12; i++)
                Add(spiral, "rmtu-coil");
            var org = Add(tutCard, "rmtu-org");
            Text(org, "부임 첫 달 · 현장 교육", "rm-l rmtu-org-t");
            rtOrgN = Text(org, "", "rm-l rmtu-org-t");
            tutChecks = Add(tutCard, "rmtu-checks");
            rtWho = Add(tutCard, "rmtu-who");
            var photo = Add(rtWho, "rmtu-photo");
            photo.style.backgroundImage = Kit4("face_c07");
            var col = Add(rtWho, "rmtu-who-col");
            Text(col, "감독관 윤재희의 교육 수첩", "rm-l rmtu-by");
            tutTitle = Text(col, "", "rm-l rmtu-title");
            tutText = Text(tutCard, "", "rm-l rmtu-body");
            rtTodo = Add(tutCard, "rmtu-todo");
            rtCap = Text(rtTodo, "", "rm-l rmtu-cap");
            rtDo = Text(rtTodo, "", "rm-l rmtu-do");
            tutActRow = Add(tutCard, "rmtu-foot");
            var skip = MakeButton(tutActRow, "교육을 멈추고 시작 화면으로", () => { StopTutorial(); BackToTitle(); }, "rmtu-skip");
            skip.AddToClassList("tour-skip");
            Add(tutActRow, "spacer");
            tutAct = MakeButton(tutActRow, "", () => tutActDo?.Invoke(), "rm-press rmtu-act");
            ZeroRoom(tutCard);
        }

        // The card's words split in two: what the step is for (the body) and the last sentence when it says what to
        // press (the boxed line, with the quoted button name on a key cap).
        void RoomTutorialText(string text, bool waiting)
        {
            text = (text ?? "").Trim();
            string body = text, todo = null;
            int cut = text.Length > 2 ? text.LastIndexOf(". ", text.Length - 2, System.StringComparison.Ordinal) : -1;
            string last = cut >= 0 ? text.Substring(cut + 2) : text;
            if (last.Contains("누르") && !waiting)
            {
                todo = last;
                body = cut >= 0 ? text.Substring(0, cut + 1) : "";
            }
            tutText.text = body;
            tutText.style.display = body.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            string cap = null;
            if (todo != null)
            {
                int a = todo.IndexOf('\''), b = a >= 0 ? todo.IndexOf('\'', a + 1) : -1;
                if (b > a + 1)
                    cap = todo.Substring(a + 1, b - a - 1);
                else if (todo.Contains("▶"))
                    cap = "▶";
            }
            rtTodo.style.display = todo != null && !waiting ? DisplayStyle.Flex : DisplayStyle.None;
            rtDo.text = todo ?? "";
            rtCap.text = cap != null && cap.Length <= 6 ? cap : "";
            rtCap.style.display = rtCap.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            rtScrawl.text = rtCap.text.Length > 0 && rtCap.text.Length <= 6 ? "여기, " + rtCap.text : "여기";
            tutCard.EnableInClassList("rmtu--slip", waiting);
        }

        void RenderRoomChecks(List<(string name, bool done)> items)
        {
            tutChecks.Clear();
            int done = 0;
            bool nowSet = false;
            foreach (var (name, ok) in items)
            {
                var c = Add(tutChecks, "rmtu-check");
                var box = Add(c, "rmtu-box");
                if (ok)
                {
                    Add(box, "rmtu-tick");
                    done++;
                }
                bool now = !ok && !nowSet;
                nowSet |= now;
                c.EnableInClassList("rmtu-check--done", ok);
                c.EnableInClassList("rmtu-check--now", now);
                Text(c, name, "rm-l rmtu-check-t");
            }
            rtOrgN.text = $"{System.Math.Min(done + 1, items.Count)} / {items.Count}";
        }

        // after PlaceSpot: the darkness around the target, the hole, the lamp, the ring and its word
        void PlaceRoomSpot(Rect? box, bool waiting)
        {
            var screen = root.contentRect;
            float alpha = waiting ? 0f : overlayOpen ? RoomDarkModal : RoomDark;
            var shade = new Color(0.012f, 0.02f, 0.027f, alpha);
            foreach (var d in rtDark)
                d.style.backgroundColor = shade;
            rtHole.style.unityBackgroundImageTintColor = new Color(1f, 1f, 1f, alpha);

            void Set(VisualElement e, Rect r)
            {
                e.style.left = r.x;
                e.style.top = r.y;
                e.style.width = Mathf.Max(0f, r.width);
                e.style.height = Mathf.Max(0f, r.height);
            }
            bool spot = box != null && !waiting;
            rtHole.style.display = rtPool.style.display = rtRing.style.display = rtScrawl.style.display = spot ? DisplayStyle.Flex : DisplayStyle.None;
            if (!spot)
            {
                Set(rtDark[0], new Rect(0f, 0f, screen.width, screen.height));
                for (int i = 1; i < 4; i++)
                    Set(rtDark[i], Rect.zero);
                if (waiting)
                {
                    // the folded slip takes the to-do clipboard's place on the right
                    float cw = tutCard.layout.width > 0f ? tutCard.layout.width : 380f;
                    tutCard.style.left = screen.width - cw - 40f;
                    tutCard.style.top = 104f;
                }
                return;
            }

            var t = box.Value;
            // the hole's clear middle (half its size) holds the target with room to spare
            float hw = t.width * 1.45f + 44f, hh = t.height * 1.45f + 44f;
            var e2 = new Rect(t.center.x - hw, t.center.y - hh, hw * 2f, hh * 2f);
            Set(rtHole, e2);
            Set(rtPool, new Rect(t.center.x - hw * 0.8f, t.center.y - hh * 0.8f, hw * 1.6f, hh * 1.6f));
            Set(rtDark[0], new Rect(0f, 0f, screen.width, Mathf.Max(0f, e2.yMin)));
            Set(rtDark[1], new Rect(0f, e2.yMax, screen.width, Mathf.Max(0f, screen.height - e2.yMax)));
            Set(rtDark[2], new Rect(0f, e2.yMin, Mathf.Max(0f, e2.xMin), e2.height));
            Set(rtDark[3], new Rect(e2.xMax, e2.yMin, Mathf.Max(0f, screen.width - e2.xMax), e2.height));

            var ring = new Rect(t.xMin - 34f, t.yMin - 30f, t.width + 68f, t.height + 60f);
            if (ring != rtRingBox)
            {
                rtRingBox = ring;
                Set(rtRing, ring);
                rtRing.MarkDirtyRepaint();
            }
            // the word above the ring, to its right when the ring touches the top of the screen
            float sx = ring.xMax - 30f, sy = ring.yMin - 40f;
            if (sy < 8f)
            {
                sx = ring.xMax + 6f;
                sy = ring.center.y - 18f;
            }
            if (sx > screen.width - 170f)
                sx = ring.xMin - 150f;
            rtScrawl.style.left = sx;
            rtScrawl.style.top = sy;

            // the notebook stands clear of the ring and its word: above a target low on the screen, else beside it
            float nw = tutCard.layout.width > 0f ? tutCard.layout.width : 540f;
            float nh = tutCard.layout.height > 0f && !float.IsNaN(tutCard.layout.height) ? tutCard.layout.height : 360f;
            var keep = Rect.MinMaxRect(ring.xMin, Mathf.Min(ring.yMin, sy) - 8f, Mathf.Max(ring.xMax, sx + 150f), ring.yMax);
            const float gap = 20f, m = 16f;
            var tries = new List<Vector2>();
            var above = new Vector2(keep.center.x - nw / 2f, keep.yMin - gap - nh);
            var below = new Vector2(keep.center.x - nw / 2f, keep.yMax + gap);
            var right = new Vector2(keep.xMax + gap, keep.center.y - nh / 2f);
            var left = new Vector2(keep.xMin - gap - nw, keep.center.y - nh / 2f);
            if (keep.center.y > screen.height * 0.55f)
                tries.AddRange(new[] { above, right, left, below });
            else
                tries.AddRange(new[] { right, left, below, above });
            Vector2 at = tries[0];
            foreach (var c in tries)
            {
                // a side that fits once slid along its edge
                var p = new Vector2(Mathf.Clamp(c.x, m, screen.width - m - nw), Mathf.Clamp(c.y, m, screen.height - m - nh));
                if (!new Rect(p, new Vector2(nw, nh)).Overlaps(keep))
                {
                    at = p;
                    break;
                }
            }
            tutCard.style.left = Mathf.Clamp(at.x, m, Mathf.Max(m, screen.width - m - nw));
            tutCard.style.top = Mathf.Clamp(at.y, m, Mathf.Max(m, screen.height - m - nh));
        }

        // two rough strokes of a red grease pencil around the ring's box, overshooting where they meet
        void DrawPencilRing(MeshGenerationContext ctx)
        {
            var r = rtRing.contentRect;
            if (r.width < 4f || r.height < 4f)
                return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            float rx = r.width / 2f - 4f, ry = r.height / 2f - 4f, cx = r.width / 2f, cy = r.height / 2f;
            void Stroke(float dx, float dy, float k, float width, float alpha)
            {
                p.strokeColor = new Color(0.82f, 0.25f, 0.18f, alpha);
                p.lineWidth = width;
                p.BeginPath();
                for (int i = 0; i <= 56; i++)
                {
                    float a = i / 52f;
                    float th = -2.2f + a * Mathf.PI * 2f;
                    float w = 1f + 0.035f * Mathf.Sin(a * 17f + k);
                    var pt = new Vector2(cx + dx + rx * w * Mathf.Cos(th), cy + dy + ry * w * Mathf.Sin(th));
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.Stroke();
            }
            Stroke(0f, 0f, 0f, 4f, 0.9f);
            Stroke(2f, -2f, 2f, 2f, 0.55f);
        }
    }
}
