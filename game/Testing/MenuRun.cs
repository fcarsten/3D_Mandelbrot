using Godot;

namespace MandelbrotFlyer.Testing;

/// <summary>Goes from the menu into a game and back several times. Each time the scene starts afresh, so the count is static.</summary>
public static class MenuRun
{
    private static int _frame, _rounds;

    public static void Frame(Main main, string folder)
    {
        _frame++;
        if (main.InMenu && _frame == 30)
        {
            main.GetViewport().GetTexture().GetImage().SavePng($"{folder}/menu.png");
            main.ChooseFirst();
        }
        if (main.InMenu || _frame < 200) return;
        bool ok = main.Terrain.HasGround && main.Me.State.Y > 1;
        GD.Print($"{(ok ? "ok  " : "FAIL")} round {++_rounds}, memory {OS.GetStaticMemoryUsage() / 1e6:0} MB, video {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1e6:0} MB");
        _frame = 0;
        if (!ok || _rounds == 3) main.GetTree().Quit(ok ? 0 : 1);
        else main.Leave();
    }
}
