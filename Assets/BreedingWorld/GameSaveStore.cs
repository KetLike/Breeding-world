using System;
using System.IO;
using UnityEngine;

namespace BreedingWorld
{
    internal sealed class GameSaveStore
    {
        internal const int SlotCount = 3;
        internal const string FirstRoom = "Reception";
        private const int Version = 1;

        internal enum SlotStatus { Empty, Saved, Unavailable }

        [Serializable]
        internal sealed class Save
        {
            public int version;
            public string scene;
            public long savedAtUtcTicks;
            public FizzNurseryState.Progress progress;
        }

        private readonly string directory;

        internal GameSaveStore(string directory) => this.directory = directory;

        internal static string RoomName(string scene) => scene switch
        {
            FirstRoom => "Приёмная",
            "Laboratory" => "Лаборатория",
            "Nursery" => "Питомник",
            "Greenhouse" => "Оранжерея",
            _ => null
        };

        private string SlotPath(int slot) => Path.Combine(directory, $"slot-{slot + 1}.json");

        internal SlotStatus Read(int slot, out Save saved)
        {
            saved = null;
            try
            {
                var file = JsonUtility.FromJson<Save>(File.ReadAllText(SlotPath(slot)));
                if (file == null || file.version != Version || file.progress == null ||
                    RoomName(file.scene) == null || file.savedAtUtcTicks <= 0 || file.savedAtUtcTicks > DateTime.MaxValue.Ticks)
                    return SlotStatus.Unavailable;

                saved = file;
                return SlotStatus.Saved;
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                return SlotStatus.Empty;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning($"Failed to read save slot {slot + 1}: {error.Message}");
                return SlotStatus.Unavailable;
            }
        }

        internal int ReadLatest(out Save latest)
        {
            latest = null;
            int latestSlot = -1;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (Read(slot, out Save candidate) != SlotStatus.Saved ||
                    latest != null && candidate.savedAtUtcTicks <= latest.savedAtUtcTicks)
                    continue;

                latest = candidate;
                latestSlot = slot;
            }
            return latestSlot;
        }

        internal bool Write(int slot, string scene, FizzNurseryState state)
        {
            var saved = new Save
            {
                version = Version,
                scene = scene,
                savedAtUtcTicks = DateTime.UtcNow.Ticks,
                progress = state.Capture()
            };
            string path = SlotPath(slot);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllText(temporary, JsonUtility.ToJson(saved));
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Failed to write save slot {slot + 1}: {error.Message}");
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
                {
                    Debug.LogWarning($"Failed to remove temporary save: {cleanupError.Message}");
                }
                return false;
            }
        }
    }
}
