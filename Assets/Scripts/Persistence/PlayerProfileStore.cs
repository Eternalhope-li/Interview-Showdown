using System;
using System.IO;
using System.Text;
using InterviewSimulator.Core;
using UnityEngine;

namespace InterviewSimulator.Persistence
{
    public enum PlayerProfileLoadOutcome
    {
        CreatedDefaults,
        LoadedPrimary,
        RecoveredBackup,
        MigratedLegacy,
        RecoveredDefaults,
        MigrationNotSaved
    }

    public sealed class PlayerProfileStore
    {
        private const string FileName = "player-profile.json";
        private const string BackupSuffix = ".bak";
        private const string TempSuffix = ".tmp";
        private const string CorruptSuffix = ".corrupt";
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly string profilePath;
        private readonly string backupPath;
        private readonly string tempPath;
        private readonly string corruptPath;

        public PlayerProfileStore()
            : this(ProfileDirectory())
        {
        }

        private static string ProfileDirectory()
        {
            string current = Application.persistentDataPath;
#if UNITY_STANDALONE_WIN
            // Keep established Windows profiles and their recovery files together across the rename.
            var parent = Directory.GetParent(current);
            if (parent != null && !File.Exists(Path.Combine(current, FileName)) &&
                !File.Exists(Path.Combine(current, FileName + BackupSuffix)))
            {
                string previous = Path.Combine(parent.FullName, "面试模拟器");
                if (File.Exists(Path.Combine(previous, FileName)) || File.Exists(Path.Combine(previous, FileName + BackupSuffix)))
                    return previous;
            }
#endif
            return current;
        }

        public PlayerProfileStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("Profile directory is required.", "directory");
            }
            profilePath = Path.Combine(directory, FileName);
            backupPath = profilePath + BackupSuffix;
            tempPath = profilePath + TempSuffix;
            corruptPath = profilePath + CorruptSuffix;
            Profile = PlayerProfileRules.CreateDefault();
        }

        public PlayerProfileData Profile { get; private set; }

        public string ProfilePath
        {
            get { return profilePath; }
        }

        public PlayerProfileLoadOutcome LoadOrMigrate(LegacyProfileSnapshot legacy)
        {
            Profile = PlayerProfileRules.CreateDefault();
            PlayerProfileData loaded;
            string error;
            bool upgraded;
            if (TryRead(profilePath, out loaded, out upgraded, out error))
            {
                Profile = loaded;
                if (upgraded)
                {
                    Save();
                }
                return PlayerProfileLoadOutcome.LoadedPrimary;
            }

            bool primaryExists = File.Exists(profilePath);
            if (primaryExists)
            {
                TryPreserveCorruptPrimary();
            }

            bool backupUpgraded;
            if (TryRead(backupPath, out loaded, out backupUpgraded, out error))
            {
                Profile = loaded;
                Save();
                return PlayerProfileLoadOutcome.RecoveredBackup;
            }

            if (legacy != null && legacy.HasAnyData)
            {
                Profile = PlayerProfileRules.FromLegacy(legacy);
                if (Save())
                {
                    return PlayerProfileLoadOutcome.MigratedLegacy;
                }
                return PlayerProfileLoadOutcome.MigrationNotSaved;
            }

            return primaryExists
                ? PlayerProfileLoadOutcome.RecoveredDefaults
                : PlayerProfileLoadOutcome.CreatedDefaults;
        }

        public bool Save()
        {
            string validationError;
            if (!PlayerProfileRules.TryValidate(Profile, out validationError))
            {
                Debug.LogError("拒绝写入无效档案：" + validationError);
                return false;
            }

            try
            {
                string directory = Path.GetDirectoryName(profilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json;
                string encodeError;
                if (!PlayerProfileFileCodec.TryEncode(Profile, out json, out encodeError))
                {
                    Debug.LogError("档案无法编码：" + encodeError);
                    return false;
                }
                PlayerProfileData verification;
                string verificationError;
                if (!PlayerProfileFileCodec.TryDecode(json, out verification, out verificationError))
                {
                    TryWriteDiagnostic(profilePath + ".validation-failed", json);
                    Debug.LogError("档案序列化后无法通过校验：" + verificationError);
                    return false;
                }

                WriteDurable(tempPath, json);
                bool primaryIsValid = false;
                PlayerProfileData ignored;
                string ignoredError;
                if (File.Exists(profilePath))
                {
                    primaryIsValid = TryRead(profilePath, out ignored, out ignoredError);
                }

                if (!File.Exists(profilePath))
                {
                    File.Move(tempPath, profilePath);
                }
                else if (primaryIsValid)
                {
                    try
                    {
                        // ReplaceFile keeps the previous healthy primary as the backup.
                        File.Replace(tempPath, profilePath, backupPath, true);
                    }
                    catch (Exception exception) when (
                        exception is PlatformNotSupportedException ||
                        exception is IOException)
                    {
                        File.Copy(profilePath, backupPath, true);
                        File.Delete(profilePath);
                        File.Move(tempPath, profilePath);
                    }
                }
                else
                {
                    // Never replace a healthy backup with the corrupt primary.
                    File.Delete(profilePath);
                    File.Move(tempPath, profilePath);
                }
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("保存档案失败：" + exception.Message);
                TryDelete(tempPath);
                return false;
            }
        }

        public bool RecordEnding(
            string endingId,
            int offer,
            string campaignLevelId,
            bool campaignPassed)
        {
            if (!PlayerProfileRules.RecordEnding(
                    Profile,
                    endingId,
                    offer,
                    campaignLevelId,
                    campaignPassed))
            {
                return false;
            }
            return Save();
        }

        public bool ResetProgress()
        {
            PlayerProfileRules.ResetProgress(Profile);
            return Save();
        }

        private bool TryRead(string path, out PlayerProfileData profile, out string error)
        {
            bool upgraded;
            return TryRead(path, out profile, out upgraded, out error);
        }

        private bool TryRead(
            string path,
            out PlayerProfileData profile,
            out bool upgraded,
            out string error)
        {
            profile = null;
            upgraded = false;
            error = "";
            if (!File.Exists(path))
            {
                error = "文件不存在。";
                return false;
            }
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                return PlayerProfileFileCodec.TryDecode(json, out profile, out upgraded, out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static void WriteDurable(string path, string content)
        {
            byte[] bytes = Utf8NoBom.GetBytes(content);
            using (FileStream stream = new FileStream(
                       path,
                       FileMode.Create,
                       FileAccess.Write,
                       FileShare.None,
                       4096,
                       FileOptions.SequentialScan))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        private void TryPreserveCorruptPrimary()
        {
            try
            {
                if (File.Exists(profilePath))
                {
                    File.Copy(profilePath, corruptPath, true);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("无法保留损坏档案副本：" + exception.Message);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Best-effort cleanup; the next save can overwrite the temp file.
            }
        }

        private static void TryWriteDiagnostic(string path, string content)
        {
            try
            {
                File.WriteAllText(path, content, Utf8NoBom);
            }
            catch
            {
                // Diagnostics must never prevent the normal save failure path.
            }
        }
    }
}
