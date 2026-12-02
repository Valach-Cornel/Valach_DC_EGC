using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

public sealed class NightScene : Scene
{
    private const string ToggleLamps = "felinarele: aprinde / stinge (pe rand)";
    private const string ToggleSpot = "lanterna: aprinde / stinge";
    private const string ToggleFlicker = "felinarele: palpaire pornita / oprita";

    private const int Lamps = 4;   // = LAMPS din night.frag

    private static readonly Vector3[] LampPositions =
    {
        new(-4.0f, 3.1f, -1.5f),
        new( 4.0f, 3.1f, -1.5f),
        new(-4.0f, 3.1f,  3.5f),
        new( 4.0f, 3.1f,  3.5f),
    };
    private static readonly Vector3 LampColor = new(1.0f, 0.72f, 0.38f);

    private readonly Tween[] _lampTween = new Tween[Lamps];
    private readonly float[] _lampDelay = new float[Lamps];
    private readonly bool[] _lampPending = new bool[Lamps];
    private readonly float[] _lampPower = new float[Lamps];
    private readonly SceneObject[] _bulbs = new SceneObject[Lamps];
    private bool _lampsOn = true;
    private bool _flicker = true;

    // Directia in care MERGE lumina lunii (de la luna spre scena).
    private static readonly Vector3 MoonDir = Vector3.Normalize(new Vector3(-0.4f, -0.45f, 0.8f));
    private static readonly Vector3 MoonColor = new(0.55f, 0.65f, 1.0f);

    private Tween _spot = null!;
    private bool _spotOn = true;

    private Material _night = null!;
    private SceneObject _fountainTop = null!;
    private float _time;   // timpul de joc

    public override string Name => "tema: piateta noaptea";

    public override IEnumerable<string> ActionNames => new[] { ToggleLamps, ToggleSpot, ToggleFlicker };

    public override string Status =>
        $"felinare: {(_lampsOn ? "aprinse" : "stinse")} | lanterna: {(_spotOn ? "aprinsa" : "stinsa")} | " +
        $"palpaire: {(_flicker ? "da" : "nu")}";

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 5.0f, 13.0f);
        CameraTarget = new Vector3(0.0f, 1.0f, 0.0f);

        input.Bind(ToggleLamps, Keys.E);
        input.Bind(ToggleSpot, Keys.C);
        input.Bind(ToggleFlicker, Keys.Y);

        // Parametrii reglabili cu sagetile
        _night = AddMaterial("noapte", "phong.vert", "night.frag")
            .Param("uKs", 0.0f, 2.0f, 0.5f)
            .Param("uShininess", 1.0f, 128.0f, 24.0f)
            .Param("uSpotAngle", 5.0f, 45.0f, 18.0f)
            .Param("uMoonStrength", 0.0f, 2.0f, 0.6f);

        for (int i = 0; i < Lamps; i++)
        {
            _lampTween[i] = Tween.Float(1.0f, 1.0f, 0.001f, Easing.EaseInOut);   // aprinse de la inceput
        }
        _spot = Tween.Float(1.0f, 1.0f, 0.001f, Easing.EaseInOut);

        Mesh floor = AddMesh(Shapes.Quad(30.0f, 30.0f));
        Mesh cube = AddMesh(Shapes.Cube());
        Mesh post = AddMesh(Shapes.Cylinder(0.08f, 3.0f, 16));
        Mesh basin = AddMesh(Shapes.Cylinder(1.5f, 0.5f, 48));
        Mesh column = AddMesh(Shapes.Cylinder(0.22f, 1.4f, 24));
        Mesh ball = AddMesh(Shapes.Sphere(0.35f, 32, 16));
        Mesh bulb = AddMesh(Shapes.Sphere(0.18f, 16, 8));
        Mesh moon = AddMesh(Shapes.Sphere(2.0f, 32, 16));

        SceneObject ground = AddObject("pavaj", floor, _night);
        ground.Transform.Rotation = new Vector3(-90, 0, 0);
        ground.Tint = new Color4(0.5f, 0.5f, 0.52f, 1.0f);
        ground.ShowNormals = false;

        AddHouse("casa 1", cube, new Vector3(-6.5f, 0, -6.0f), new Vector3(5.0f, 3.0f, 3.0f), 0.0f,
                 new Color4(0.85f, 0.78f, 0.62f, 1.0f));
        AddHouse("casa 2", cube, new Vector3(0.0f, 0, -8.0f), new Vector3(5.5f, 4.0f, 3.0f), 0.0f,
                 new Color4(0.7f, 0.75f, 0.8f, 1.0f));
        AddHouse("casa 3", cube, new Vector3(6.5f, 0, -6.0f), new Vector3(4.0f, 2.5f, 3.5f), -12.0f,
                 new Color4(0.8f, 0.6f, 0.55f, 1.0f));

        // Fantana: bazin, coloana si globul animat
        SceneObject basinObj = AddObject("fantana", basin, _night);
        basinObj.Transform.Position = new Vector3(0.0f, 0.25f, 1.0f);
        basinObj.Tint = new Color4(0.6f, 0.62f, 0.65f, 1.0f);
        SceneObject columnObj = AddObject("coloana fantanii", column, _night);
        columnObj.Transform.Position = new Vector3(0.0f, 0.95f, 1.0f);
        columnObj.Tint = new Color4(0.6f, 0.62f, 0.65f, 1.0f);
        _fountainTop = AddObject("globul fantanii", ball, _night);
        _fountainTop.Transform.Position = new Vector3(0.0f, 1.92f, 1.0f);
        _fountainTop.Spin = new Vector3(0, 40, 0);
        _fountainTop.Tint = new Color4(0.75f, 0.8f, 0.9f, 1.0f);

        AddBench("banca stanga", cube, new Vector3(-2.6f, 0.0f, 4.2f), 15.0f);
        AddBench("banca dreapta", cube, new Vector3(2.6f, 0.0f, 4.2f), -15.0f);

        // Felinarele: stalpul e luminat, becul se deseneaza fara lumina (shaderul de baza)
        for (int i = 0; i < Lamps; i++)
        {
            Vector3 p = LampPositions[i];
            SceneObject pole = AddObject($"stalp {i + 1}", post, _night);
            pole.Transform.Position = new Vector3(p.X, 1.5f, p.Z);
            pole.Tint = new Color4(0.15f, 0.15f, 0.17f, 1.0f);

            _bulbs[i] = AddObject($"bec {i + 1}", bulb);
            _bulbs[i].Transform.Position = p;
            _bulbs[i].ShowNormals = false;
        }

        // Luna, asezata departe, in directia din care vine lumina
        SceneObject moonObj = AddObject("luna", moon);
        moonObj.Transform.Position = -MoonDir * 60.0f;
        moonObj.Tint = new Color4(0.85f, 0.9f, 1.0f, 1.0f);
        moonObj.ShowNormals = false;

        UpdateBulbs();
        SetLightUniforms();
    }

    private void AddHouse(string name, Mesh cube, Vector3 basePos, Vector3 size, float yaw, Color4 color)
    {
        SceneObject body = AddObject(name, cube, _night);
        body.Transform.Position = basePos + new Vector3(0, size.Y / 2.0f, 0);
        body.Transform.Scale = size;   // scalare NEUNIFORMA -> are nevoie de uNormalMatrix
        body.Transform.Rotation = new Vector3(0, yaw, 0);
        body.Tint = color;

        // Acoperisul: un cub rotit 45 de grade in jurul lui X; jumatatea de sus iese din casa
        float s = size.Z / MathF.Sqrt(2.0f);
        SceneObject roof = AddObject($"{name}: acoperis", cube, _night);
        roof.Transform.Position = basePos + new Vector3(0, size.Y, 0);
        roof.Transform.Scale = new Vector3(size.X + 0.3f, s, s);
        roof.Transform.Rotation = new Vector3(45, yaw, 0);
        roof.Tint = new Color4(0.45f, 0.2f, 0.15f, 1.0f);
    }

    private void AddBench(string name, Mesh cube, Vector3 pos, float yaw)
    {
        SceneObject seat = AddObject(name, cube, _night);
        seat.Transform.Position = pos + new Vector3(0, 0.45f, 0);
        seat.Transform.Scale = new Vector3(2.0f, 0.12f, 0.6f);
        seat.Transform.Rotation = new Vector3(0, yaw, 0);
        seat.Tint = new Color4(0.45f, 0.3f, 0.18f, 1.0f);

        // Picioarele sunt copii ai sezutului: pozitia si scalarea sunt relative la el
        foreach (float side in new[] { -0.8f, 0.8f })
        {
            SceneObject leg = AddObject($"{name}: picior", cube, seat);
            leg.Material = _night;
            leg.Transform.Position = new Vector3(side / 2.0f, -1.9f, 0.0f);
            leg.Transform.Scale = new Vector3(0.05f, 3.6f, 0.9f);
            leg.Tint = new Color4(0.15f, 0.15f, 0.17f, 1.0f);
        }
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);
        _time += dt;

        if (input.WasPressed(ToggleLamps))
        {
            _lampsOn = !_lampsOn;
            for (int i = 0; i < Lamps; i++)
            {
                // se aprind 1 -> 4 si se sting 4 -> 1, la 0.5 s unul dupa altul
                _lampDelay[i] = 0.5f * (_lampsOn ? i : Lamps - 1 - i);
                _lampPending[i] = true;
            }
            ConsolePanel.PrintMessage($"felinarele: {(_lampsOn ? "se aprind" : "se sting")}");
        }

        if (input.WasPressed(ToggleSpot))
        {
            _spotOn = !_spotOn;
            _spot.GoTo(_spotOn ? 1.0f : 0.0f, 0.4f);
            ConsolePanel.PrintMessage($"lanterna: {(_spotOn ? "aprinsa" : "stinsa")}");
        }

        if (input.WasPressed(ToggleFlicker))
        {
            _flicker = !_flicker;
            ConsolePanel.PrintMessage($"palpairea felinarelor: {(_flicker ? "pornita" : "oprita")}");
        }

        for (int i = 0; i < Lamps; i++)
        {
            if (_lampPending[i])
            {
                _lampDelay[i] -= dt;
                if (_lampDelay[i] <= 0.0f)
                {
                    _lampPending[i] = false;
                    _lampTween[i].GoTo(_lampsOn ? 1.0f : 0.0f, 0.8f);
                }
            }
            _lampTween[i].Update(dt);

            // Palpaire: doua sinusoide cu frecvente diferite pentru fiecare felinar
            float flicker = 1.0f;
            if (_flicker)
            {
                flicker += 0.07f * MathF.Sin(_time * (7.0f + 2.3f * i) + 1.7f * i)
                         + 0.04f * MathF.Sin(_time * (13.0f + 3.1f * i) + 0.9f * i);
            }
            _lampPower[i] = _lampTween[i].Scalar * flicker;
        }
        _spot.Update(dt);

        _fountainTop.Transform.Position = new Vector3(0.0f, 1.92f + 0.05f * MathF.Sin(_time * 1.5f), 1.0f);

        UpdateBulbs();
        SetLightUniforms();
    }

    // Luminozitatea becurilor urmeaza intensitatea felinarelor
    private void UpdateBulbs()
    {
        for (int i = 0; i < Lamps; i++)
        {
            float k = 0.12f + 0.88f * Math.Clamp(_lampPower[i], 0.0f, 1.0f);
            _bulbs[i].Tint = new Color4(LampColor.X * k, LampColor.Y * k, LampColor.Z * k, 1.0f);
        }
    }

    // Uniformele luminilor merg in MATERIAL, nu in cadru: altfel ar ajunge si la basic.frag
    // si la scena laboratorului, unde apar ca "uniforme inexistente".
    private void SetLightUniforms()
    {
        UniformSet u = _night.Uniforms;
        u.Set("uAmbient", new Vector3(0.05f, 0.055f, 0.08f));
        u.Set("uMoonDir", MoonDir);
        u.Set("uMoonColor", MoonColor);

        u.Set("uLampColor", LampColor);
        for (int i = 0; i < Lamps; i++)
        {
            u.Set($"uLampPos[{i}]", LampPositions[i]);
            u.Set($"uLampPower[{i}]", _lampPower[i]);
        }

        u.Set("uSpotPos", Camera.Position);
        u.Set("uSpotDir", Camera.Target - Camera.Position);
        u.Set("uSpotPower", _spot.Scalar);
    }

    public override void SetFrameUniforms(UniformSet frame)
    {
    }

    public override IEnumerable<string> Describe()
    {
        yield return $"Obiecte        : {Objects.Count}   materiale: {Materials.Count}";
        yield return $"Luna           : directionala, directia ({MoonDir.X:0.00}, {MoonDir.Y:0.00}, {MoonDir.Z:0.00}), " +
                     $"intensitate {_night.Uniforms.Get<float>("uMoonStrength"):0.00}";
        for (int i = 0; i < Lamps; i++)
        {
            Vector3 p = LampPositions[i];
            yield return $"Felinarul {i + 1}    : ({p.X:0.0}, {p.Y:0.0}, {p.Z:0.0}), intensitate {_lampPower[i]:0.00}" +
                         (_lampPending[i] ? " (asteapta)" : "");
        }
        yield return $"Lanterna       : {(_spotOn ? "aprinsa" : "stinsa")}, intensitate {_spot.Scalar:0.00}, " +
                     $"unghi {_night.Uniforms.Get<float>("uSpotAngle"):0} grade";
        yield return $"Palpaire       : {(_flicker ? "pornita" : "oprita")}";
    }
}