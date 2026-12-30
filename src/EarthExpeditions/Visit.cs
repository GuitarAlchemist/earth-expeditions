using System.Diagnostics;
using System.Numerics;
using Brutal.GlfwApi;

namespace EarthExpeditions;

/// <summary>The live visit: fly, change the hour and the season. New light is worked out aside, so the picture never stops.</summary>
internal static class Visit
{
    public static int Run(GlfwWindow window, Gpu gpu, Scene scene, Overlay words, View[] views, Func<View, View> stand, Func<View, bool, bool, string?, bool> draw)
    {
        int at = 0, ready = -1; var eye = stand(views[0]) with { Mots = true }; bool help = true, credits = false; var held = new HashSet<GlfwKey>(); (Moment Date, float Haze, int Step) lit = default; var work = new Latest<(Moment Date, float Haze, int Step), Lighting>();
        scene.Set(Lighting.Make(scene.Ground, eye.When, eye.Trouble, 2)); lit = (eye.When, eye.Trouble, 2);
        float[]? weatherBricks = null; var time = Stopwatch.StartNew(); double last = 0; bool leave = false; (string Text, double Until) note = ("", 0); var scope = new Scope(); (double X, double Y)? drag = null;
        // as in planetary-expeditions: the wheel opens the telescope, zooms, and closes it once at its lowest power; the right button aims
        window.OnScroll += (_, turn) => { float steps = (float)turn.Y; if (steps == 0 || !float.IsFinite(steps)) return; if (!scope.Active) { if (steps > 0) scope.Open(eye); } else if (steps < 0 && scope.AtLeast) eye = scope.Close(eye); else scope.Turn(steps); };
        window.OnMouseButton += (w, button, action, _) => { if (button == GlfwMouseButton.Right) drag = action == GlfwButtonAction.Press && scope.Active ? (w.CursorPos.X, w.CursorPos.Y) : null; };
        window.OnCursorPos += (_, p) => { if (drag is not { } from) return; if (!scope.Active) { drag = null; return; } eye = scope.Aim(eye, (float)(p.X - from.X), (float)(from.Y - p.Y)); drag = (p.X, p.Y); };
        window.OnKey += (_, key, _, action, _) =>
        {
            if (action == GlfwKeyAction.Release) held.Remove(key); else held.Add(key);
            // as in planetary-expeditions: + and - zoom while the telescope is open, and go on while they are held; the hour waits
            if (action != GlfwKeyAction.Release && scope.Active) { if (key is GlfwKey.Equal or GlfwKey.KpAdd) scope.Turn(1); if (key is GlfwKey.Minus or GlfwKey.KpSubtract) scope.Turn(-1); }
            if (action != GlfwKeyAction.Press) return;
            switch (key)
            {
                case GlfwKey.Tab: weatherBricks = null; if (scope.Active) eye = scope.Close(eye); at = (at + 1) % views.Length; eye = stand(views[at]) with { Mots = eye.Mots, When = eye.When }; break;
                case GlfwKey.N: ready = (ready + 1) % Season.Ready.Length; eye = eye with { When = Season.Ready[ready] }; work.Jump(); note = (Texts.Season(ready), last + 2.5); break;
                case GlfwKey.PageUp: eye = eye with { When = eye.When.AddMonths(1) }; work.Jump(); break;
                case GlfwKey.PageDown: eye = eye with { When = eye.When.AddMonths(-1) }; work.Jump(); break;
                case GlfwKey.O: if (scope.Active) eye = scope.Close(eye); else scope.Open(eye); break;
                case GlfwKey.L: scope.Past(); break;
                case GlfwKey.G: if (Scope.Sees(scene.Ground, eye, scene.Cascade)) { scope.Open(eye); eye = Scope.Towards(eye, scene.Cascade); } else note = (Texts.Hidden, last + 3); break;
                case GlfwKey.F2: Texts.French = !Texts.French; Language.Keep(Texts.French); break;
                case GlfwKey.Escape: if (scope.Active) eye = scope.Close(eye); else leave = true; break;
                case GlfwKey.H: help = !help; break;
                case GlfwKey.T: eye = eye with { Mots = !eye.Mots }; break;
                case GlfwKey.F1: credits = !credits; break;
                case GlfwKey.B:
                    if (weatherBricks is not null) { eye = eye with { Briques = weatherBricks }; weatherBricks = null; }
                    else if (eye.Briques.Length > 12 && eye.Briques[12] > 0) { weatherBricks = eye.Briques; eye = eye with { Briques = new float[13] }; }
                    else eye = eye with { Briques = eye.Briques.Length == 0 ? new float[16] : [] };
                    break;
                case GlfwKey.R: Console.WriteLine(Texts.Of("Redémarrez pour recharger les shaders.", "Restart to reload shaders.")); break;
            }
        };
        while (!window.ShouldClose && !leave)
        {
            Glfw.PollEvents(); double now = time.Elapsed.TotalSeconds; float dt = (float)Math.Min(now - last, 0.1); last = now; float Axis(GlfwKey plus, GlfwKey minus) => (held.Contains(plus) ? 1 : 0) - (held.Contains(minus) ? 1 : 0);
            if (credits) { words.Clear(); Screens.Credits(words, gpu.Size); if (gpu.Ready()) gpu.Draw(null, words.Draw, null); continue; }
            float hours = scope.Active ? 0 : Axis(GlfwKey.Equal, GlfwKey.Minus) * dt * (held.Contains(GlfwKey.LeftShift) ? 4 : 1);
            if (scope.Active)
            {
                // the eye stays where it is, whatever keys are held
                eye = scope.Aim(eye, 400 * dt * Axis(GlfwKey.Right, GlfwKey.Left), 400 * dt * Axis(GlfwKey.Up, GlfwKey.Down)); eye = eye with { Temps = (float)now };
            }
            else
            {
                var (right, _, ahead) = eye.Axes(); float speed = held.Contains(GlfwKey.LeftShift) ? 200 : 20; var p = eye.Eye + (ahead * Axis(GlfwKey.W, GlfwKey.S) + right * Axis(GlfwKey.D, GlfwKey.A) + Vector3.UnitZ * Axis(GlfwKey.E, GlfwKey.Q)) * speed * dt; p.X = Math.Clamp(p.X, -2450, 2450); p.Y = Math.Clamp(p.Y, -2450, 2450); p.Z = Math.Max(p.Z, scene.Ground.Height(p.X, p.Y) + 1.7f);
                eye = eye with { X = p.X, Y = p.Y, Z = p.Z, Az = eye.Az + 40 * dt * Axis(GlfwKey.Right, GlfwKey.Left), El = Math.Clamp(eye.El + 30 * dt * Axis(GlfwKey.Up, GlfwKey.Down), -85, 85), Temps = (float)now, When = hours == 0 ? eye.When : eye.When.Later(hours), Clarte = Math.Clamp(eye.Clarte + dt * Axis(GlfwKey.RightBracket, GlfwKey.LeftBracket), -4, 4) };
            }
            if (work.Take(out var asked, out var made, out var failure)) { try { if (failure is not null) throw failure; scene.Set(made!); lit = asked; } catch (Exception e) when (e is not OutOfMemoryException) { Console.WriteLine(Texts.Of("Lumière gardée telle quelle : ", "Light kept as it was: ") + e.Message); eye = eye with { When = lit.Date }; } }
            // coarse while the hour turns, fine once it rests; one at a time, and the picture keeps the light it has until the next is whole
            int step = hours != 0 ? 5 : 2; if (!work.Busy && (lit.Date != eye.When || lit.Haze != eye.Trouble || lit.Step > step)) work.Ask((eye.When, eye.Trouble, step), a => Lighting.Make(scene.Ground, a.Date, a.Haze, a.Step));
            draw(scope.Look(eye, dt, scene.Ground, (float)gpu.Size.Width / gpu.Size.Height), help, scope.Active, now < note.Until ? note.Text : null);
        }
        work.Wait(); return 0;
    }
}
