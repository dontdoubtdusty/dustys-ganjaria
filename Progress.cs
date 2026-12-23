using BirbEngine;

namespace DustysGanjaria;

// What carries over from day to day: which day is next, the tips saved up, and rank points. Saved as JSON in
// %APPDATA%\DustysGanjaria\save.json at the end of every day. Delete that file to start over from day 1.
sealed class Progress
{
    public int Day { get; set; } = 1;
    public int TipsCents { get; set; }
    public int RankPoints { get; set; }
    // The steps the player has done at least once ("take", "weigh", "pack", "label"); their pointers stop showing.
    public List<string> Learned { get; set; } = new();

    // Rank names, lowest first. Rank 1 is where everyone starts.
    static readonly string[] RankNames =
    {
        "Fresh Hire", "Shelf Stocker", "Scale Hand", "Budtender", "Senior Budtender",
        "Shift Lead", "Floor Manager", "Connoisseur", "Head Budtender", "Shop Legend",
    };

    // Points needed to reach rank r (rank 1 needs 0). Each step costs 150 more than the last: 250, 400, 550...
    public static int PointsFor(int rank) => rank <= 1 ? 0 : (rank - 1) * 250 + 75 * (rank - 1) * (rank - 2);

    // The rank a number of points reaches.
    public static int RankOf(int points)
    {
        int r = 1;
        while (PointsFor(r + 1) <= points) r++;
        return r;
    }

    // A rank's name; past the end of the list it is the last name with a number.
    public static string RankName(int rank) =>
        rank <= RankNames.Length ? RankNames[rank - 1] : $"{RankNames[^1]} {rank - RankNames.Length + 1}";

    static string FilePath => Path.Combine(Paths.AppData("DustysGanjaria"), "save.json");

    // Loads the save, or a fresh start if there is none. A save that cannot be read is kept as save.json.bad
    // (Birb Engine's JsonStore), so the next save never destroys the only copy.
    public static Progress Load() => JsonStore.Load<Progress>(FilePath);

    // Writes the save through a temp file and a rename, so a crash mid-write leaves the old save whole. A failure
    // is ignored: the game goes on, it just will not remember this day.
    public void Save() => JsonStore.Save(FilePath, this);
}
