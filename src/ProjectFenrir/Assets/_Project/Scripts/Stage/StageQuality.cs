using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// How much is drawn, chosen by the machine and never by the place: the composition and every
    /// tell are the same on both, a Mac only gets finer versions of them.
    /// </summary>
    public sealed class StageQuality
    {
        public string Name;
        public int    SurfaceTexture;     // pixels a side
        public float  GroundStep;         // metres between ground vertices: also how sharp baked shadows are
        public float  WallStep;
        public int    TrunkSides;
        public int    RockDetail;
        public int    Stones;             // lying about beside the ways
        public int    Twigs;              // at most on a branch
        public int    Embers;
        public int    SparksPerBurst;
        public float  FogDensity;
        public int    FogSheetsPerLayer;
        public int    Antialiasing;       // samples
        public float  RenderScale;
        public float  MostPixels;         // drawn each frame, before it is scaled to the display
        public bool   BloomFromQuarter;   // begins at a quarter of the picture's size instead of half, which is most of its cost
        public int    BloomIterations;    // each half the size of the last: the smallest is the widest glow
        public bool   FineBloom;
        public int    FrameRate;          // 0 follows the display

        public static readonly StageQuality Phone = new StageQuality
        {
            Name = "phone", SurfaceTexture = 512, GroundStep = 0.42f, WallStep = 0.9f, TrunkSides = 9, RockDetail = 2,
            Stones = 45, Twigs = 0, Embers = 90, SparksPerBurst = 40, FogDensity = 0.9f, FogSheetsPerLayer = 1, Antialiasing = 4,
            RenderScale = 0.85f, MostPixels = 2.6e6f, BloomIterations = 4, FineBloom = false, FrameRate = 60,
        };

        public static readonly StageQuality Mac = new StageQuality
        {
            Name = "mac", SurfaceTexture = 1024, GroundStep = 0.2f, WallStep = 0.5f, TrunkSides = 16, RockDetail = 3,
            Stones = 120, Twigs = 2, Embers = 220, SparksPerBurst = 90, FogDensity = 1.1f, FogSheetsPerLayer = 2, Antialiasing = 4,
            RenderScale = 1f, MostPixels = 3.7e6f, BloomFromQuarter = true, BloomIterations = 5, FineBloom = false, FrameRate = 0,
        };

        public static StageQuality ForThisMachine() => Application.isMobilePlatform ? Phone : Mac;
    }
}
