using System.Numerics;
using Raylib_cs;

namespace Agar2D.ClientApp.Render;

public sealed class Camera2DController
{
    private Camera2D _cam;

    public Vector2 TargetWorld { get; set; } = Vector2.Zero;
    public float TargetZoom { get; set; } = 1.0f;

    private float _zoom = 1.0f;

    public Camera2DController()
    {
        _cam = new Camera2D
        {
            Target = Vector2.Zero,
            Offset = new Vector2(Raylib.GetScreenWidth() / 2f, Raylib.GetScreenHeight() / 2f),
            Rotation = 0f,
            Zoom = 1f
        };
    }

    public void Update(float dt)
    {
        _cam.Offset = new Vector2(Raylib.GetScreenWidth() / 2f, Raylib.GetScreenHeight() / 2f);

        _cam.Target = Vector2.Lerp(_cam.Target, TargetWorld, 1f - MathF.Exp(-10f * dt));

        _zoom = LerpExp(_zoom, TargetZoom, 8f, dt);
        _cam.Zoom = _zoom;
    }

    public void BeginMode2D() => Raylib.BeginMode2D(_cam);
    public void EndMode2D() => Raylib.EndMode2D();

    public Vector2 ScreenToWorld(Vector2 screen) => Raylib.GetScreenToWorld2D(screen, _cam);

    private static float LerpExp(float a, float b, float k, float dt)
        => a + (b - a) * (1f - MathF.Exp(-k * dt));
}
