using System.Diagnostics;
using System.Numerics;
using Brutal.GlfwApi;

namespace EarthExpeditions;

/// <summary>The live visit: fly, change the hour and the season. New light is worked out aside, so the picture never stops.</summary>
internal static class Visit
{
    public static int Run(GlfwWindow window, Gpu gpu, Scene scene, Overlay words, View[] views, Func<View, View> stand, Func<View, string?, bool, bool> draw)
    {
        int at = 0, ready = -1; var eye = stand(views[0]) with { Mots = true }; bool help = true, credits = false; var held = new HashSet<GlfwKey>(); (Moment Date, float Haze, int Step) lit = default; var work = new Latest<(Moment Date, float Haze, int Step), Lighting>();
        scene.Set(Lighting.Make(scene.Ground, eye.When, eye.Trouble, 2)); lit = (eye.When, eye.Trouble, 2);
        window.OnKey += (_, key, _, action, _) =>
        {
            if (action == GlfwKeyAction.Release) held.Remove(key); else held.Add(key); if (action != GlfwKeyAction.Press) return;
            switch (key)
            {
                case GlfwKey.Tab: at = (at + 1) % views.Length; eye = stand(views[at]) with { Mots = eye.Mots, When = eye.When }; break;
                case GlfwKey.N: ready = (ready + 1) % Season.Ready.Length; eye = eye with { When = Season.Ready[ready].When }; work.Jump(); break;
                case GlfwKey.PageUp: eye = eye with { When = eye.When.AddMonths(1) }; work.Jump(); break;
                case GlfwKey.PageDown: eye = eye with { When = eye.When.AddMonths(-1) }; work.Jump(); break;
                case GlfwKey.H: help = !help; break;
                case GlfwKey.T: eye = eye with { Mots = !eye.Mots }; break;
                case GlfwKey.F1: credits = !credits; break;
                case GlfwKey.B: eye = eye with { Briques = eye.Briques.Length == 0 ? new float[16] : [] }; break;
                case GlfwKey.R: try { scene.Reload(); Console.WriteLine("Shaders reloaded"); } catch (InvalidDataException e) { Console.WriteLine(e.Message); } break;
            }
        };
        var time = Stopwatch.StartNew(); double last = 0;
        while (!window.ShouldClose && !held.Contains(GlfwKey.Escape))
        {
            Glfw.PollEvents(); double now = time.Elapsed.TotalSeconds; float dt = (float)Math.Min(now - last, 0.1); last = now; float Axis(GlfwKey plus, GlfwKey minus) => (held.Contains(plus) ? 1 : 0) - (held.Contains(minus) ? 1 : 0);
            if (credits) { words.Clear(); Screens.Credits(words, gpu.Size); if (gpu.Ready()) gpu.Draw(null, words.Draw, null); continue; }
            var (right, _, ahead) = eye.Axes(); float speed = held.Contains(GlfwKey.LeftShift) ? 200 : 20; var p = eye.Eye + (ahead * Axis(GlfwKey.W, GlfwKey.S) + right * Axis(GlfwKey.D, GlfwKey.A) + Vector3.UnitZ * Axis(GlfwKey.E, GlfwKey.Q)) * speed * dt; p.X = Math.Clamp(p.X, -2450, 2450); p.Y = Math.Clamp(p.Y, -2450, 2450); p.Z = Math.Max(p.Z, scene.Ground.Height(p.X, p.Y) + 1.7f);
            float hours = Axis(GlfwKey.Equal, GlfwKey.Minus) * dt * (held.Contains(GlfwKey.LeftShift) ? 4 : 1);
            eye = eye with { X = p.X, Y = p.Y, Z = p.Z, Az = eye.Az + 40 * dt * Axis(GlfwKey.Right, GlfwKey.Left), El = Math.Clamp(eye.El + 30 * dt * Axis(GlfwKey.Up, GlfwKey.Down), -85, 85), Temps = (float)now, When = hours == 0 ? eye.When : eye.When.Later(hours), Clarte = Math.Clamp(eye.Clarte + dt * Axis(GlfwKey.RightBracket, GlfwKey.LeftBracket), -4, 4) };
            if (work.Take(out var asked, out var made, out var failure)) { try { if (failure is not null) throw failure; scene.Set(made!); lit = asked; } catch (Exception e) when (e is not OutOfMemoryException) { Console.WriteLine($"Light kept as it was: {e.Message}"); eye = eye with { When = lit.Date }; } }
            // coarse while the hour turns, fine once it rests; one at a time, and the picture keeps the light it has until the next is whole
            int step = hours != 0 ? 5 : 2; if (!work.Busy && (lit.Date != eye.When || lit.Haze != eye.Trouble || lit.Step > step)) work.Ask((eye.When, eye.Trouble, step), a => Lighting.Make(scene.Ground, a.Date, a.Haze, a.Step));
            draw(eye, null, help);
        }
        work.Wait(); return 0;
    }
}
