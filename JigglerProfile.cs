using System.Text.Json;
using System.Text.Json.Serialization;

namespace MouseJiggler;

internal enum ActivityMode { Square, Random, KeepSystemAwake, KeepDisplayAwake, SmoothArc, GentleDrift, RandomMix }

internal static class ActivityModes
{
    public static bool MovesPointer(this ActivityMode mode) =>
        mode is ActivityMode.Square or ActivityMode.Random or ActivityMode.RandomMix || mode.IsGlide();

    public static bool IsGlide(this ActivityMode mode) => mode is ActivityMode.SmoothArc or ActivityMode.GentleDrift;
}

internal sealed record JigglerProfile(
    [property: JsonRequired] string Name,
    [property: JsonRequired] ActivityMode Mode,
    [property: JsonRequired] int Interval,
    [property: JsonRequired] int Delay,
    [property: JsonRequired] int Duration,
    [property: JsonRequired] int Size,
    [property: JsonRequired] string? Monitor,
    bool Scroll = false,
    bool RightClick = false)
{
    public const int MinSize = 1;
    public const int MaxSize = 600;
    public const int MaxInterval = 3600;
    public const int MaxTimer = 86400;
    public const int MaxNameLength = 50;

    public static readonly JigglerProfile Presentation = new("Presentation", ActivityMode.KeepDisplayAwake, 5, 0, 0, 12, null);
    public static readonly JigglerProfile LongBuild = Presentation with { Name = "Long Build", Mode = ActivityMode.KeepSystemAwake };

    [JsonIgnore]
    public bool IsMovement => Mode.MovesPointer();

    public static bool IsBuiltIn(string name) =>
        StringComparer.OrdinalIgnoreCase.Equals(name, Presentation.Name) ||
        StringComparer.OrdinalIgnoreCase.Equals(name, LongBuild.Name);

    public static List<JigglerProfile> Load(string file)
    {
        var profiles = JsonSerializer.Deserialize<List<JigglerProfile>>(File.ReadAllText(file));
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (profiles is null || profiles.Any(profile => profile is null ||
            string.IsNullOrWhiteSpace(profile.Name) || profile.Name.Length > MaxNameLength ||
            IsBuiltIn(profile.Name) || !names.Add(profile.Name) || !Enum.IsDefined(profile.Mode) ||
            profile.Interval is < 1 or > MaxInterval || profile.Delay is < 0 or > MaxTimer ||
            profile.Duration is < 0 or > MaxTimer || profile.Size is < MinSize or > MaxSize ||
            (profile.Monitor is not null && string.IsNullOrWhiteSpace(profile.Monitor))))
        {
            throw new InvalidDataException("The profiles file contains invalid or duplicate settings.");
        }
        return profiles;
    }

    public static void Save(string file, List<JigglerProfile> profiles)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        Directory.CreateDirectory(folder);
        string temp = Path.Combine(folder, Path.GetRandomFileName());
        var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (stream)
                JsonSerializer.Serialize(stream, profiles);
            File.Move(temp, file, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public override string ToString() => Name;
}
