using System.Runtime.InteropServices;
using System.Security.Cryptography;
using OpenConquer.Client.UI.Hud.Rendering;
using OpenConquer.Platform.Geometry;
using OpenConquer.Platform.Windowing.Desktop;
using OpenConquer.Rendering.OpenGL;
using OpenConquer.Rendering.Presentation;

int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
    Console.WriteLine("PASS " + name);
    checks++;
}
try
{
    var artwork = MainHudChatArtwork.Load(null!);
    Check(artwork.Available && artwork.PressedImages.Count == 12 && artwork.EmotionFrames.Length == 68, "candidate original HUD and emotion textures loaded");
    using var window = new DesktopWindow(new PixelSize(1024, 768), DesktopWindowMode.Fixed, TimeSpan.FromMilliseconds(33));
    OpenGLGraphicsDevice? device = null;
    Exception? failure = null;
    bool rendered = false;
    window.OpenGLContextReady += context => device = new OpenGLGraphicsDevice(context.GetProcAddress);
    window.OpenGLContextReleasing += () => device?.Dispose();
    window.Rendering += _ =>
    {
        if (rendered) return;
        rendered = true;
        try
        {
            using var hud = new MainHudChatArtworkRenderer(device!, artwork);
            Check(hud.Available && hud.HasEmotions, "native GL texture allocation");
            var host = window.FramebufferSize;
            foreach (var size in new[] { new LogicalRenderSize(800, 600), new LogicalRenderSize(1024, 768) })
            {
                using var renderer = device!.CreateRenderer(size, host.Width, host.Height);
                int top = ChatHudLayout.OriginY(size.Height);
                byte[] Draw(ChatHudRect? pressed, uint time)
                {
                    renderer.BeginFrame();
                    hud.Draw(renderer, size.Height, 2000, pressed);
                    for (int i = 0; i < 68; i++)
                        hud.DrawEmotion(renderer, i, 24 + (i % 10) * 24, 24 + (i / 10) * 24, 20, time);
                    renderer.EndFrame();
                    NativeGl.glFinish();
                    NativeGl.glReadBuffer(0x0405);
                    byte[] bytes = new byte[checked(host.Width * host.Height * 4)];
                    NativeGl.glReadPixels(0, 0, host.Width, host.Height, 0x1908, 0x1401, bytes);
                    if (NativeGl.glGetError() != 0) throw new InvalidOperationException("OpenGL readback error");
                    return bytes;
                }
                byte[] Region(byte[] frame, int x, int y, int w, int h)
                {
                    var v = renderer.Viewport;
                    int x0 = v.OffsetX + (int)Math.Ceiling(x * v.ScaleX);
                    int x1 = v.OffsetX + (int)Math.Floor((x + w) * v.ScaleX);
                    int y0 = v.OffsetY + (int)Math.Ceiling((size.Height - y - h) * v.ScaleY);
                    int y1 = v.OffsetY + (int)Math.Floor((size.Height - y) * v.ScaleY);
                    if (x1 <= x0 || y1 <= y0 || x0 < 0 || y0 < 0 || x1 > host.Width || y1 > host.Height)
                        throw new InvalidOperationException("Invalid viewport readback rectangle");
                    byte[] result = new byte[(x1-x0)*(y1-y0)*4];
                    for (int row=0;row<y1-y0;row++)
                        Buffer.BlockCopy(frame, ((y0+row)*host.Width+x0)*4, result, row*(x1-x0)*4, (x1-x0)*4);
                    return result;
                }
                var normal = Draw(null, 0);
                var bar = Region(normal, ChatHudLayout.OriginX, top, Math.Min(710, size.Width - ChatHudLayout.OriginX), 26);
                Check(bar.Where((b,i)=> i%4 != 3).Any(b=>b!=0), $"nonblack original HUD framebuffer {size.Width}x{size.Height}");
                foreach (var button in new[] { ChatHudLayout.AddRecipient, ChatHudLayout.Action, ChatHudLayout.Mode, ChatHudLayout.Log, ChatHudLayout.Send, ChatHudLayout.Clear, ChatHudLayout.RecipientList })
                {
                    var down = Draw(button, 0);
                    var before = Region(normal, ChatHudLayout.OriginX+button.X, top+button.Y, button.Width, button.Height);
                    var after = Region(down, ChatHudLayout.OriginX+button.X, top+button.Y, button.Width, button.Height);
                    Check(!before.SequenceEqual(after), $"pressed sprite readback {button.X} {size.Width}x{size.Height}");
                }
                var later = Draw(null, ChatEmotion.FrameMilliseconds);
                var initialEmotion = Region(normal, 24,24,240,168);
                var laterEmotion = Region(later, 24,24,240,168);
                Check(initialEmotion.Where((b,i)=>i%4!=3).Any(b=>b!=0), $"emotion atlas renders {size.Width}x{size.Height}");
                Check(!initialEmotion.SequenceEqual(laterEmotion), $"animated emotion frames differ {size.Width}x{size.Height}");
                Console.WriteLine($"HUD_FRAME_SHA256 {size.Width}x{size.Height} {Convert.ToHexString(SHA256.HashData(bar))}");
            }
        }
        catch (Exception e) { failure = e; }
        finally { window.RequestClose(); }
    };
    window.Run();
    if (failure is not null) throw failure;
    Check(rendered, "desktop render callback completed");
    Console.WriteLine($"NATIVE HUD OPENGL TOTAL {checks} PASS");
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine("NATIVE HUD OPENGL FAIL " + e.GetType().Name + ": " + e.Message);
    return 1;
}
internal static class NativeGl
{
    [DllImport("opengl32.dll")] internal static extern void glFinish();
    [DllImport("opengl32.dll")] internal static extern void glReadBuffer(uint mode);
    [DllImport("opengl32.dll")] internal static extern void glReadPixels(int x, int y, int width, int height, uint format, uint type, [Out] byte[] bytes);
    [DllImport("opengl32.dll")] internal static extern uint glGetError();
}
