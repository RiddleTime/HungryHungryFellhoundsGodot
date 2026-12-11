using Godot;
using System;
using System.IO;
using System.Text.Json;

namespace HungryHungryFellhounds;

/// Campaign (PLAN Phase 8): a ladder of seeded procedural levels. One seed per
/// level defines its challenge — a seeded AiProfile, lives and round-time
/// budget — so every level is reproducible and the ladder is endless. Progress
/// persists in user://campaign.json (highest level beaten + 1).
public static class Campaign
{
    private const string SavePath = "user://campaign.json";
    private const int FirstLevel = 1;

    /// One rung of the ladder: seed, derived difficulty, and match budget.
    public sealed class Level
    {
        public int Index { get; init; }
        public AiProfile Difficulty { get; init; } = null!;
        public int StartingLives { get; init; } = 3;
        public float RoundTime { get; init; } = 45f;
        /// Arena palette pinned for the whole level (theme per rung).
        public int ArenaVariant { get; init; }

        /// Deterministic from the index: same level, same challenge, forever.
        public static Level FromIndex(int index)
        {
            var rng = new Random(index * 7919 + 104729);
            AiProfile profile = AiProfile.MakeProcedural(rng.Next());
            return new Level
            {
                Index = index,
                Difficulty = profile,
                // Harder rungs: fewer lives, shorter rounds to burn the stone.
                StartingLives = Math.Max(1, 3 - index / 5),
                RoundTime = Math.Max(20f, 45f - index * 2f),
                ArenaVariant = index % 4,
            };
        }
    }

    /// Highest level the player may attempt (beaten + 1).
    public static int UnlockedLevel
    {
        get
        {
            try
            {
                if (!File.Exists(ProjectSettings.GlobalizePath(SavePath)))
                {
                    return FirstLevel;
                }
                string json = File.ReadAllText(ProjectSettings.GlobalizePath(SavePath));
                var data = JsonSerializer.Deserialize<SaveData>(json);
                return Math.Max(FirstLevel, data?.Beaten + 1 ?? FirstLevel);
            }
            catch
            {
                return FirstLevel; // corrupt/unreadable save: restart the ladder
            }
        }
    }

    /// Record a win: unlock the next rung (never goes backwards).
    public static void RecordWin(int levelIndex)
    {
        try
        {
            int beaten = Math.Max(levelIndex, UnlockedLevel - 1);
            string json = JsonSerializer.Serialize(new SaveData { Beaten = beaten });
            Directory.CreateDirectory(Path.GetDirectoryName(ProjectSettings.GlobalizePath(SavePath))!);
            File.WriteAllText(ProjectSettings.GlobalizePath(SavePath), json);
        }
        catch (Exception e)
        {
            GD.PrintErr($"[campaign] save failed: {e.Message}");
        }
    }

    public static void ResetProgress()
    {
        try
        {
            string path = ProjectSettings.GlobalizePath(SavePath);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Nothing to do.
        }
    }

    private sealed class SaveData
    {
        public int Beaten { get; set; }
    }
}