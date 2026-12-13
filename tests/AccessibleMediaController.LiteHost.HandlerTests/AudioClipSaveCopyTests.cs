using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using AccessibleMediaController.LiteHost;
using AccessibleMediaController.LiteHost.Protocol;
using AccessibleMediaController.Windows.Services;
using Assert = AccessibleMediaController.LiteHost.HandlerTests.Program.Assert;

namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class AudioClipSaveCopyTests
{
    internal static async Task Run()
    {
        var executable = FfmpegRadioWaveProvider.FindExecutable()
            ?? throw new InvalidOperationException("FFmpeg jest wymagany do próby cięcia.");
        var root = Directory.CreateTempSubdirectory("amc-audio-cut-").FullName;
        try
        {
            var cloud = Directory.CreateDirectory(Path.Combine(root, "iCloud", "iCloudDrive"));
            string sourcePath = Path.Combine(cloud.FullName, "Próba długa.mp3");
            string destination = Path.Combine(root, "Próba po edycji.mp3");
            var generator = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var value in new[] {
                "-hide_banner", "-loglevel", "error", "-f", "lavfi", "-i",
                "anullsrc=r=16000:cl=mono", "-t", "19020", "-c:a", "libmp3lame",
                "-b:a", "32k", sourcePath })
                generator.ArgumentList.Add(value);
            using (var process = Process.Start(generator) ?? throw new InvalidOperationException("FFmpeg"))
            {
                await process.WaitForExitAsync();
                Assert.Equal(0, process.ExitCode, "wygenerowanie MP3 5:17:00");
            }

            var originalHash = Hash(sourcePath);
            var configuredRoot = Directory.CreateDirectory(Path.Combine(root, "dysk firmowy")).FullName;
            var ordinaryFile = Path.Combine(configuredRoot, "dźwięk.mp3");
            File.WriteAllBytes(ordinaryFile, [1]);
            var previousOneDrive = Environment.GetEnvironmentVariable("OneDriveCommercial");
            try
            {
                Environment.SetEnvironmentVariable("OneDriveCommercial", configuredRoot);
                var configuredCapability = JsonSerializer.SerializeToElement(
                    LiteAudioClipOperations.RemoveCapabilities(
                        JsonSerializer.SerializeToElement(new { sourcePath = ordinaryFile })));
                Assert.Equal(true, configuredCapability.GetProperty("forceBackup").GetBoolean(),
                    "konfiguracja OneDrive rozpoznaje plik bez specjalnych atrybutów");
            }
            finally
            {
                Environment.SetEnvironmentVariable("OneDriveCommercial", previousOneDrive);
            }
            using var request = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                sourcePath,
                copyDestination = destination,
                startSeconds = 13_200,
                endSeconds = 19_020,
                sourceDurationSeconds = 19_020,
                operationId = "test-save-copy"
            }));
            var args = request.RootElement;
            var capability = JsonSerializer.SerializeToElement(LiteAudioClipOperations.RemoveCapabilities(args));
            Assert.Equal(true, capability.GetProperty("available").GetBoolean(), "edycja pliku iCloud");
            Assert.Equal(true, capability.GetProperty("forceBackup").GetBoolean(), "lokalny plik w iCloud z kopią ochronną");
            Assert.Equal(false, capability.TryGetProperty("copyRequired", out _), "bez okna Zapisz jako");
            File.SetAttributes(sourcePath, File.GetAttributes(sourcePath) | FileAttributes.ReadOnly);
            var locked = JsonSerializer.SerializeToElement(LiteAudioClipOperations.RemoveCapabilities(args));
            Assert.Equal(true, locked.GetProperty("copyRequired").GetBoolean(), "tylko do odczytu");
            File.SetAttributes(sourcePath, File.GetAttributes(sourcePath) & ~FileAttributes.ReadOnly);
            var events = new LiteEventSink(_ => { });
            using (var reader = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var result = LiteAudioClipOperations.Remove(args, events);
                Assert.Equal(destination, result.CopyPath, "nowy plik docelowy");
                Assert.Equal("", result.BackupPath, "oryginał jest zachowany pod swoją nazwą");
                Assert.Equal(true, Math.Abs(13_200 - result.DurationSeconds) <= 0.3,
                    "po usunięciu zakresu od 3:40 do końca kopia trwa 3:40");
            }
            Assert.Equal(originalHash, Hash(sourcePath), "SHA-256 oryginału pozostaje identyczny");
            var copyHash = Hash(destination);
            var sibling = Path.Combine(cloud.FullName, "Próba długa - po edycji.mp3");
            var adjacent = new AudioClipRemovalRequest(sourcePath, TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(19020), TimeSpan.FromSeconds(19020), sibling);
            using (var reader = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var saved = await AudioClipOriginalEditor.RemoveAsync(adjacent, null, CancellationToken.None);
                Assert.Equal(true, Math.Abs(saved.Duration.TotalSeconds - 10) < 0.3, "czas sąsiedniej kopii");
            }
            Assert.Equal(true, File.Exists(sibling), "kopia w folderze źródła");
            Assert.Equal(originalHash, Hash(sourcePath), "oryginał bez zmian po kopii obok");
            var siblingHash = Hash(sibling);
            try
            {
                await AudioClipOriginalEditor.RemoveAsync(adjacent, null, CancellationToken.None);
                throw new InvalidOperationException("Nadpisano kopię obok nagrania.");
            }
            catch (IOException ex) when (ex.Message.Contains("już istnieje", StringComparison.Ordinal)) { }
            Assert.Equal(siblingHash, Hash(sibling), "bez podmiany istniejącej kopii");
            Assert.Equal(0, Directory.GetFiles(cloud.FullName, "*.part").Length, "brak częściowego zapisu");
            try
            {
                await AudioClipOriginalEditor.RemoveAsync(
                    adjacent with { CopyDestination = Path.Combine(root, "missing", "result.mp3") },
                    null, CancellationToken.None);
                throw new InvalidOperationException("Nie zgłoszono niedostępnego folderu.");
            }
            catch (AudioClipDestinationException) { }
            var resident = Path.Combine(cloud.FullName, "Plik przypięty.mp3");
            File.Copy(destination, resident);
            var edited = await AudioClipOriginalEditor.RemoveAsync(
                new AudioClipRemovalRequest(resident, TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(13200), TimeSpan.FromSeconds(13200)),
                null, CancellationToken.None, keepBackup: false);
            Assert.Equal(true, File.Exists(resident) && Hash(resident) != copyHash, "podmiana pod tą samą nazwą");
            Assert.Equal(copyHash, Hash(edited.BackupPath), "zachowano pierwotną treść w folderze synchronizowanym");
            try
            {
                LiteAudioClipOperations.Remove(args, events);
                throw new InvalidOperationException("Nadpisano istniejącą kopię.");
            }
            catch (IOException exception) when (exception.Message.Contains("już istnieje", StringComparison.Ordinal))
            {
            }
            Assert.Equal(copyHash, Hash(destination), "istniejący plik docelowy pozostaje identyczny");
            var secondDestination = Path.Combine(root, "niezapisany.mp3");
            using (var writer = new FileStream(sourcePath, FileMode.Open, FileAccess.Write, FileShare.Read))
            {
                try
                {
                    await AudioClipOriginalEditor.RemoveAsync(
                        new AudioClipRemovalRequest(sourcePath, TimeSpan.FromSeconds(13200),
                            TimeSpan.FromSeconds(19020), TimeSpan.FromSeconds(19020), secondDestination),
                        null, CancellationToken.None);
                    throw new InvalidOperationException("Edytor przyjął plik otwarty do zapisu.");
                }
                catch (IOException exception) when (exception.Message.Contains("nie można go teraz odczytać",
                    StringComparison.Ordinal))
                {
                }
            }
            Assert.Equal(false, File.Exists(secondDestination), "zajęty plik nie zostawia pozornego wyniku");
            Assert.Equal(originalHash, Hash(sourcePath), "błąd odczytu nie zmienił źródła");
            Assert.Equal(0, Directory.GetFiles(root, "*.amc-cut-*").Length, "usunięto pliki robocze");

            // After a successful copy, the regular original-edit path still
            // works on a local MP3 in the same format, with backup retention.
            var localResult = await AudioClipOriginalEditor.RemoveAsync(
                new AudioClipRemovalRequest(destination, TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(13199), TimeSpan.FromSeconds(13199)),
                null, CancellationToken.None, keepBackup: true);
            Assert.Equal(true, Math.Abs(10 - localResult.Duration.TotalSeconds) <= 0.3,
                "lokalna edycja nadal zmienia oryginał");
            Assert.Equal(copyHash, Hash(localResult.BackupPath), "kopia zapasowa lokalnego pliku");
            Console.WriteLine("OK: 5:17 MP3, cięcie 3:40–koniec, blokada Windows, SHA-256, lokalny zapis.");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
