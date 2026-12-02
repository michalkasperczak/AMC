using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using AccessibleMediaController.Core.Commands;
using AccessibleMediaController.Core.Configuration;
using AccessibleMediaController.Core.Devices.WiiM;
using AccessibleMediaController.Core.Input;
using AccessibleMediaController.Core.LocalMedia;
using AccessibleMediaController.Core.Playback;
using AccessibleMediaController.Core.Podcasts;
using AccessibleMediaController.Core.Presentation;
using AccessibleMediaController.Core.Sessions;
using AccessibleMediaController.Windows;
using AccessibleMediaController.Windows.Controls;
using AccessibleMediaController.Windows.Services;
using NAudio.Wave;
using NLayer.NAudioSupport;
using SoundTouch.Net.NAudioSupport;

if (Environment.GetEnvironmentVariable("AMC_YOUTUBE_CHAPTER_FIXTURE_MODE") is not null)
    return YouTubeChapterProcessTests.RunFixture();

return SmokeTestRunner.Run(() => RunTests(args));

static int RunTests(string[] args)
{
if (args.Length == 2 && args[0] == "--nvda-interop-host")
{
    NvdaBridgeSmokeTests.RunInteropHost(args[1]);
    return 0;
}
if (args.Contains("--periodic-playback-checkpoint", StringComparer.Ordinal))
{
    PeriodicPlaybackCheckpointTests.Run();
    return 0;
}
if (args.Contains("--resume-in-place-only", StringComparer.Ordinal))
{
    ResumeInPlaceTests.Run();
    return 0;
}
if (args.Contains("--default-output-follow-only", StringComparer.Ordinal))
{
    DefaultOutputFollowTests.Run();
    return 0;
}
if (args.Contains("--ffmpeg-component-security-only", StringComparer.Ordinal))
{
    TestFfmpegComponentSecurity();
    return 0;
}
if (args.Contains("--mp3-peaks-only", StringComparer.Ordinal))
{
    Mp3PeakPlaybackTests.Run();
    return 0;
}
if (args.Contains("--reader-native-gestures", StringComparer.Ordinal))
{
    NativeReaderGesturePassThroughTests.Run();
    return 0;
}
if (args.Contains("--nvda-bridge-smoke", StringComparer.Ordinal))
{
    NvdaBridgeSmokeTests.Run();
    return 0;
}
if (args.Length == 1 && args[0] == "--smoke-runner-self-test")
{
    SmokeTestRunnerTests.Run();
    return 0;
}
if (args.Length == 1 && args[0].StartsWith("--smoke-runner-failure=", StringComparison.Ordinal))
{
    SmokeTestRunnerTests.SimulateFailure(args[0]["--smoke-runner-failure=".Length..]);
    throw new InvalidOperationException("Symulowane niepowodzenie nie zostało zgłoszone.");
}
if (args.Contains("--youtube-format-variants-only", StringComparer.Ordinal))
{
    YouTubeFormatVariantTests.Run();
    return 0;
}
if (args.Contains("--youtube-chapters-only", StringComparer.Ordinal))
{
    YouTubeChapterProcessTests.Run();
    return 0;
}
var youtubeAudioProbe = args.FirstOrDefault(argument =>
    argument.StartsWith("--youtube-audio-only-url=", StringComparison.OrdinalIgnoreCase));
if (youtubeAudioProbe is not null)
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
    var resolved = YouTubeSourceResolver.ResolveAudioAsync(
        youtubeAudioProbe["--youtube-audio-only-url=".Length..], timeout.Token)
        .GetAwaiter().GetResult();
    Console.WriteLine($"OK: audio YouTube, czas {resolved.Duration}, format {resolved.Codec}");
    return 0;
}
if (args.Contains("--youtube-source-resolver-only", StringComparer.Ordinal))
{
    TestYouTubeSourceResolver();
    return 0;
}
if ((args.Length == 4 || args.Length == 5 && args[4] == "--no-recognition"
        || args.Length == 6 && args[4] == "--no-recognition"
            && args[5] == "--capture-transitions")
    && args[0] == "--radio-live-timing-probe")
{
    RadioLiveTimingProbe.Run(args[1], int.Parse(args[2]), args[3],
        recognize: args.Length == 4, captureTransitions: args.Length == 6);
    return 0;
}
if (args.Length == 3 && args[0] == "--radio-private-recording-probe")
{
    RadioPrivateRecordingProbe.Run(args[1], args[2]);
    return 0;
}
if (args.Contains("--radio-stream-title-only", StringComparer.Ordinal))
{
    TestRadioStreamTitleMetadata();
    return 0;
}
if (args.Contains("--radio-sample-anchors-only", StringComparer.Ordinal))
{
    RadioAudioSampleAnchorTests.Run();
    return 0;
}
if (args.Contains("--recording-monitor-only", StringComparer.Ordinal))
{
    RecordingMonitorTests.Run();
    return 0;
}
if (args.Contains("--radio-audio-metadata-only", StringComparer.Ordinal))
{
    TestRadioAudioMetadataValidation();
    return 0;
}
if (args.Contains("--podcast-downloader-only", StringComparer.Ordinal))
{
    TestPodcastEpisodeDownloader();
    return 0;
}
if (args.Contains("--radio-browser-browse-only", StringComparer.Ordinal))
{
    TestRadioBrowserBrowseMapping();
    return 0;
}
if (args.Contains("--soundcloud-podcast-client", StringComparer.Ordinal))
{
    TestSoundCloudPodcastClient();
    TestSoundCloudPodcastDirectoryClient();
    return 0;
}
if (args.FirstOrDefault(argument =>
        argument.StartsWith("--soundcloud-live-profile=", StringComparison.OrdinalIgnoreCase))
    is { } soundCloudProfileArgument)
{
    TestLiveSoundCloudPodcast(
        soundCloudProfileArgument["--soundcloud-live-profile=".Length..]);
    return 0;
}
if (args.FirstOrDefault(argument =>
        argument.StartsWith("--soundcloud-search-query=", StringComparison.OrdinalIgnoreCase))
    is { } soundCloudSearchArgument)
{
    TestLiveSoundCloudSearch(
        soundCloudSearchArgument["--soundcloud-search-query=".Length..]);
    return 0;
}
if (args.Contains("--youtube-collection-normalization", StringComparer.Ordinal))
{
    TestYouTubeCollectionResults();
    return 0;
}
if (args.FirstOrDefault(argument =>
        argument.StartsWith("--youtube-collection-only-url=", StringComparison.OrdinalIgnoreCase))
    is { } youtubeCollectionArgument)
{
    TestLiveYouTubeCollection(
        youtubeCollectionArgument["--youtube-collection-only-url=".Length..]);
    return 0;
}
if (args.Contains("--youtube-credential-boundary", StringComparer.Ordinal))
{
    YouTubeCredentialBoundaryTests.Run();
    return 0;
}
if (args.Contains("--diagnostic-redaction", StringComparer.Ordinal))
{
    DiagnosticLogRedactionTests.Run();
    return 0;
}
if (args.Contains("--transient-flac-output", StringComparer.Ordinal))
{
    TransientFlacOutputTests.Run();
    return 0;
}
if (args.Contains("--radio-publish-only", StringComparer.Ordinal))
{
    TestRadioRecordingPublicationCollision();
    return 0;
}
if (args.Contains("--radio-recording-stream-failure-only", StringComparer.Ordinal))
{
    TestRadioRecordingControlKeepsPublishedFileAfterStreamFailure();
    return 0;
}
if (args.Contains("--radio-icy-only", StringComparer.Ordinal))
{
    TestIcyFrameRadio();
    TestLegacyIcyMp3Stream();
    TestRadioPlaylistImport();
    return 0;
}
if (args.FirstOrDefault(argument =>
        argument.StartsWith("--youtube-live-only-url=", StringComparison.OrdinalIgnoreCase))
    is { } youtubeLiveArgument)
{
    TestLiveYouTubeRadio(youtubeLiveArgument["--youtube-live-only-url=".Length..]);
    return 0;
}
if (args.Contains("--spotify-account-routing-gui", StringComparer.Ordinal))
{
    SpotifyAccountRoutingTests.ShowForNvda(); return 0;
}
if (args.Contains("--spotify-playlist-fresh-creation", StringComparer.Ordinal))
{
    SpotifyPlaylistFreshCreationTests.Run(); return 0;
}
if (args.Contains("--clipboard-locations-ui", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunClipboardLocations(); return 0;
}
if (args.Length == 2 && args[0] == "--sonos-final-gui")
{
    SonosFavoritePlayRealOwnerTests.ShowFinalForNvda(int.Parse(args[1])); return 0;
}
if (args.Contains("--sonos-account-wiring", StringComparer.Ordinal))
{
    SonosAccountWiringTests.Run(); return 0;
}
if (args.Contains("--sonos-session-ui", StringComparer.Ordinal))
{
    SonosSessionUiTests.Run(); return 0;
}
if (args.Contains("--sonos-session-entry-ui", StringComparer.Ordinal))
{
    SonosSessionEntryUiTests.Run(); return 0;
}
if (args.Contains("--sonos-session-polling-ui", StringComparer.Ordinal))
{
    SonosSessionPollingUiTests.Run(); return 0;
}
if (args.Contains("--sonos-session-account-ui", StringComparer.Ordinal))
{
    SonosSessionAccountUiTests.Run(); return 0;
}
if (args.Contains("--sonos-topology-refresh-ui", StringComparer.Ordinal))
{
    SonosTopologyRefreshUiTests.Run(); return 0;
}
if (args.Contains("--sonos-household-choice-ui", StringComparer.Ordinal))
{
    SonosHouseholdChoiceUiTests.Run(); return 0;
}
if (args.Contains("--sonos-favorites-ui", StringComparer.Ordinal))
{
    SonosFavoritesUiTests.Run(); return 0;
}
if (args.Contains("--sonos-player-ui", StringComparer.Ordinal))
{
    SonosPlayerUiTests.Run(); return 0;
}
if (args.Contains("--sonos-devices-window", StringComparer.Ordinal))
{
    SonosDevicesWindowTests.Run(); return 0;
}
if (args.Contains("--sonos-navigation-ux", StringComparer.Ordinal))
{
    SonosNavigationUxTests.Run(); return 0;
}
if (args.Contains("--sonos-favorite-play-ui", StringComparer.Ordinal))
{
    SonosFavoritePlayUiTests.Run(); return 0;
}
if (args.Contains("--sonos-favorite-play-real-owner", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.Run(); return 0;
}
if (args.Contains("--sonos-quiet-progress", StringComparer.Ordinal))
{
    // ZGLOSZENIE PO 4.1.9: rutynowe zapowiedzi postepu Sonosa w ZWYKLYM AMC.
    SonosFavoritePlayRealOwnerTests.RunQuietProgress(); return 0;
}
if (args.Contains("--sonos-space-volume-repeat", StringComparer.Ordinal))
{
    // ZGLOSZENIE PO 4.2.1: Spacja z nieaktualnej kopii stanu oraz gubione
    // szybkie powtorzenia Ctrl+Win+dol z wtyczki NVDA.
    SonosFavoritePlayRealOwnerTests.RunSpaceAndVolumeRepeatAfter421(); return 0;
}
if (args.Contains("--sonos-own-streams-order-window", StringComparer.Ordinal))
{
    // ZGLOSZENIE PO 4.2.1: kolejnosc Moich stacji MIERZONA NA PRAWDZIWYM MODALU
    // (Alt+1/2/3, Alt+strzalki, Ctrl+X/V, trwalosc po ponownym otwarciu).
    SonosFavoritePlayRealOwnerTests.RunOwnStreamsOrderInRealWindow(); return 0;
}
if (args.Contains("--sonos-details-gestures-nvda-gui", StringComparer.Ordinal))
{
    // POKAZ NA PULPICIE dla ZYWEGO NVDA: Strzalka w lewo oraz Ctrl+C/Ctrl+Shift+C
    // w PRODUKCYJNYCH oknach Moich stacji i Ulubionych. Bez sieci, konta i IPC.
    SonosDetailsGesturesNvdaGui.Run(args); return 0;
}
if (args.Contains("--sonos-details-gestures", StringComparer.Ordinal))
{
    // DOMKNIECIE PO 4.2.1: Strzalka w lewo (parametry) oraz Ctrl+C / Ctrl+Shift+C
    // (nazwa / adres) MIERZONE NA PRAWDZIWYCH MODALACH Moich stacji i Ulubionych,
    // z PRAWDZIWYM schowkiem Windows. Nie jest to odsluch zadnego glosnika.
    SonosFavoritePlayRealOwnerTests.RunDetailsGestures(); return 0;
}
if (args.Contains("--sonos-own-streams-main", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunOwnStreams(); return 0;
}
if (args.Contains("--sonos-own-streams-import", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunOwnStreamsImport(); return 0;
}
if (args.Contains("--sonos-sublist-session-switch", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunSublistSessionSwitch(); return 0;
}
if (args.Contains("--sonos-sublist-all-three", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunSublistAllThree(); return 0;
}
if (args.Contains("--sonos-speaker-selection", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunSpeakerSelection(); return 0;
}
if (args.Contains("--sonos-presets-real", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunPresets(); return 0;
}
if (args.Contains("--sonos-after417-three-parts", StringComparer.Ordinal))
{
    // ZAWEZENIE do wybranych czesci: --sonos-after417-parts=1b,2 . Sluzy do
    // ODTWORZENIA kazdego zgloszonego punktu OSOBNO, zeby pierwszy czerwony nie
    // przykryl pozostalych. Bez tego argumentu mierzone sa WSZYSTKIE.
    if (args.FirstOrDefault(a => a.StartsWith("--sonos-after417-parts=", StringComparison.Ordinal))
        is { } selection)
    {
        SonosFavoritePlayRealOwnerTests.After417PartsToMeasure =
            selection["--sonos-after417-parts=".Length..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    SonosFavoritePlayRealOwnerTests.RunAfter417ThreeParts(); return 0;
}
if (args.Contains("--sonos-after417-transport-presets", StringComparer.Ordinal))
{
    // WASKI POMIAR pozostalego transportu i presetow po 4.1.7 na WSZYSTKICH
    // TRZECH podlistach. ZAWEZENIE: --sonos-after417-transport-parts=T1,T4 .
    if (args.FirstOrDefault(a =>
            a.StartsWith("--sonos-after417-transport-parts=", StringComparison.Ordinal))
        is { } transportSelection)
    {
        SonosFavoritePlayRealOwnerTests.After417TransportPartsToMeasure =
            transportSelection["--sonos-after417-transport-parts=".Length..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    SonosFavoritePlayRealOwnerTests.RunAfter417TransportPresets(); return 0;
}
if (args.Contains("--sonos-favorite-repeat", StringComparer.Ordinal))
{
    SonosFavoritePlayRealOwnerTests.RunFavoriteRepeat(); return 0;
}
if (args.Contains("--sonos-library-ui", StringComparer.Ordinal))
{
    SonosLibraryUiTests.Run(); return 0;
}
// POKAZ DLA ZYWEGO NVDA: stawia prawdziwe okna na pulpicie. NIE nalezy do
// pelnej tabeli zestawow, bo wymaga czlowieka/czytnika przy ekranie.
if (args.Contains("--sonos-content-root-nvda-gui", StringComparer.Ordinal))
{
    var index = Array.IndexOf(args, "--sonos-content-root-nvda-gui");
    var seconds = index + 1 < args.Length && int.TryParse(args[index + 1], out var parsed) ? parsed : 150;
    SonosNavigationUxTests.ShowContentRootForNvda(seconds); return 0;
}
if (args.Contains("--rename-case-nvda-gui", StringComparer.Ordinal))
{
    RenameCaseNvdaGui.Run(args); return 0;
}
if (args.Contains("--sonos-library-nvda-gui", StringComparer.Ordinal))
{
    SonosLibraryNvdaGui.Run(args); return 0;
}

if (args.Contains("--spotify-account-routing", StringComparer.Ordinal))
{
    SpotifyAccountRoutingTests.Run(); return 0;
}
if (args.Contains("--librespot-account-window-gui", StringComparer.Ordinal))
{
    SpotifyLibrespotAccountWindowTests.ShowForNvda(); return 0;
}
if (args.Contains("--librespot-account-window", StringComparer.Ordinal))
{
    try { SpotifyLibrespotAccountWindowTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--librespot-review-regressions", StringComparer.Ordinal))
{
    try { SpotifyLibrespotLifecycleTests.RunReviewRegressions(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--timeshift-percent-nvda", StringComparer.Ordinal))
{
    TimeshiftPercentageTests.RunNvda(args[Array.IndexOf(args, "--timeshift-percent-nvda") + 1]); return 0;
}
if (args.Contains("--timeshift-percent-ui", StringComparer.Ordinal))
{
    TimeshiftPercentageTests.RunUi(); return 0;
}
if (args.Contains("--timeshift-percent", StringComparer.Ordinal))
{
    TimeshiftPercentageTests.Run(); return 0;
}
if (args.Contains("--timeshift-rate-integration", StringComparer.Ordinal))
{
    TimeshiftRateIntegrationTests.Run(); return 0;
}
if (args.Contains("--spotify-description-slots", StringComparer.Ordinal))
{
    try { SpotifyDescriptionAndSlotUiTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--spotify-podcast-parent", StringComparer.Ordinal))
{
    try { SpotifyPodcastParentTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--spotify-podcasts", StringComparer.Ordinal))
{
    try { SpotifyPodcastsTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--search-result-open-without-library", StringComparer.Ordinal))
{
    try { SearchResultOpenWithoutLibraryTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--youtube-premiere-gui", StringComparer.Ordinal))
{
    YouTubePremiereTests.ShowForNvda(); return 0;
}
if (args.Contains("--youtube-premiere", StringComparer.Ordinal))
{
    YouTubePremiereTests.Run(); return 0;
}
if (args.Contains("--youtube-premiere-live-play", StringComparer.Ordinal))
{
    YouTubePremiereTests.RunLive(includeDownload: false); return 0;
}
if (args.Contains("--youtube-premiere-live-download", StringComparer.Ordinal))
{
    YouTubePremiereTests.RunLive(includeDownload: true); return 0;
}
if (args.Contains("--status-read-once", StringComparer.Ordinal))
{
    try { TestAccessiblePlaybackStatusStrip(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--spotify-engine-settings", StringComparer.Ordinal))
{
    try { SpotifyEngineSettingsTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--timeshift-lifetime", StringComparer.Ordinal))
{
    AccessibleMediaController.Windows.SmokeTests.TimeshiftTempoLifetimeTests.Run(); return 0;
}
if (args.Contains("--timeshift-audio", StringComparer.Ordinal))
{
    return AccessibleMediaController.Windows.SmokeTests.TimeshiftTempoAudioTests.Run();
}
if (args.Contains("--timeshift-rate-help", StringComparer.Ordinal))
{
    TimeshiftRateHelpTests.Run(); return 0;
}
if (args.Contains("--tempo-algorithm-choice", StringComparer.Ordinal))
{
    try { AccessibleMediaController.Windows.SmokeTests.TempoAlgorithmChoiceUiTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--application-update-main-gui", StringComparer.Ordinal))
{
    ApplicationUpdateRoutingTests.ShowForNvda(); return 0;
}
if (args.Contains("--application-update-manager", StringComparer.Ordinal))
{
    ApplicationUpdateManagerTests.Run(); return 0;
}
if (args.Contains("--application-update-window-gui", StringComparer.Ordinal))
{
    ApplicationUpdateWindowTests.ShowForNvda(); return 0;
}
if (args.Contains("--application-update-window", StringComparer.Ordinal))
{
    ApplicationUpdateWindowTests.Run(); return 0;
}
if (args.Contains("--application-update-routing", StringComparer.Ordinal))
{
    ApplicationUpdateRoutingTests.Run(); return 0;
}
if (args.Contains("--application-update-save-failure-gui", StringComparer.Ordinal))
{
    ApplicationUpdateSaveFailureTests.ShowForNvda(args.Contains("--late-failure", StringComparer.Ordinal)); return 0;
}
if (args.Contains("--application-update-save-failure", StringComparer.Ordinal))
{
    try { ApplicationUpdateSaveFailureTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Length == 2 && args[0] == "--spotify-relations-nvda")
{
    SpotifyRelationsAcceptanceTests.RunInteractive(args[1]); return 0;
}
if (args.Length == 2 && args[0] == "--schedule-copy-nvda")
{
    RadioScheduleCopyTests.RunInteractive(args[1]); return 0;
}
if (args.Contains("--schedule-copy", StringComparer.Ordinal))
{
    RadioScheduleCopyTests.Run(); return 0;
}
if (args.Contains("--spotify-relations", StringComparer.Ordinal))
{
    SpotifyRelationsAcceptanceTests.Run(); return 0;
}
if (args.Contains("--audio-clip-append", StringComparer.Ordinal))
{
    Task.Run(AudioClipAppendTests.Run).GetAwaiter().GetResult(); return 0;
}
if (args.Contains("--cloud-edit-native", StringComparer.Ordinal))
{
    return Task.Run(CloudEditNativeGuardTests.Run).GetAwaiter().GetResult();
}
if (args.Contains("--audio-edit-backup-settings", StringComparer.Ordinal))
{
    AudioEditBackupSettingsTests.Run(); return 0;
}
// Waskie przelaczniki opcji „Pozostawaj na liscie po uruchomieniu stacji
// Enterem”: --radio-enter-stay-model mierzy model, zapis i palete bez okien,
// --radio-enter-stay-controls samo okno Ustawien, --radio-enter-stay komplet.
if (args.Contains("--radio-enter-stay-model", StringComparer.Ordinal))
{
    RadioEnterStaysOnListTests.RunModel(); return 0;
}
if (args.Contains("--radio-enter-stay-controls", StringComparer.Ordinal))
{
    RadioEnterStaysOnListTests.RunControls(); return 0;
}
if (args.Contains("--radio-enter-stay", StringComparer.Ordinal))
{
    RadioEnterStaysOnListTests.Run(); return 0;
}
if (args.Contains("--audio-edit-backups", StringComparer.Ordinal))
{
    return Task.Run(AudioEditBackupRetentionTests.Run).GetAwaiter().GetResult();
}
// Pozwala zmierzyc same proby ciecia oryginalu bez uruchamiania calego zestawu
// z okienkami WPF.
if (args.Contains("--audio-clip-original", StringComparer.Ordinal))
{
    try { TestAudioClipOriginalEditor(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--audio-clip-double-cut", StringComparer.Ordinal))
{
    try { TestAudioClipDoubleCut(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--audio-clip-long-mp3", StringComparer.Ordinal))
{
    try { AudioClipLongMp3Tests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--audio-clip-shortcuts", StringComparer.Ordinal))
{
    AudioClipShortcutAcceptanceTests.Run(); return 0;
}
if (args.Contains("--recording-files-acceptance", StringComparer.Ordinal))
{
    try { RecordingFilesAcceptanceTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--transient-preview-acceptance", StringComparer.Ordinal))
{
    try { TransientPreviewAcceptanceTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--transient-previews", StringComparer.Ordinal))
{
    try { TransientPreviewShortcutTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--session-menu-scope", StringComparer.Ordinal))
{
    try { SessionMenuScopeTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--dynamic-menu-shortcut-names", StringComparer.Ordinal))
{
    try { DynamicMenuShortcutNameTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--tidal-presets", StringComparer.Ordinal))
{
    try { TidalPresetRoutingTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--podcast-session-resume-capture", StringComparer.Ordinal))
{
    try { PodcastSessionResumeCaptureTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--session-options-consumer", StringComparer.Ordinal))
{
    SessionOptionsInSettingsTests.RunConsumer();
    return 0;
}
if (args.Contains("--session-options-headless", StringComparer.Ordinal))
{
    SessionOptionsInSettingsTests.RunHeadless();
    return 0;
}
if (args.Contains("--session-options-settings", StringComparer.Ordinal))
{
    SessionOptionsInSettingsTests.Run();
    return 0;
}
if (args.Length == 2 && args[0] == "--tidal-track-expression")
{
    File.WriteAllText(args[1], AccessibleMediaController.Core.Tidal.TidalDesktopPlaybackPlan.PlayTrackExpression("Hard Times"));
    return 0;
}
if (args.Contains("--spotify-queue-lifecycle", StringComparer.Ordinal))
{
    try { SpotifyQueueLifecycleTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--preset-announcements", StringComparer.Ordinal))
{
    try { LocalFolderPresetAnnouncementTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--queue-remote-copy", StringComparer.Ordinal))
{
    try { QueueRemoteCopyConsistencyTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--spotify-album-preset", StringComparer.Ordinal))
{
    try { SpotifyAlbumPresetTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--spotify-native-startup", StringComparer.Ordinal))
{
    try { SpotifyStartupEngineTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--spotify-native-collection", StringComparer.Ordinal))
{
    try { SpotifyNativeCollectionTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--librespot-preparation-races", StringComparer.Ordinal))
{
    try { SpotifyLibrespotPreparationRaceTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--librespot-auth", StringComparer.Ordinal))
{
    try { SpotifyLibrespotAuthenticationTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--librespot-lifecycle", StringComparer.Ordinal))
{
    try { SpotifyLibrespotLifecycleTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--librespot-output-smoke", StringComparer.Ordinal))
{
    SpotifyLibrespotOutputTests.Run();
    return 0;
}
if (args.Contains("--tidal-webview-smoke", StringComparer.Ordinal))
{
    TidalWebViewSmokeTests.Run();
    return 0;
}
if (args.Contains("--tidal-interaction-smoke", StringComparer.Ordinal))
{
    TidalInteractionSmokeTests.Run();
    return 0;
}
if (args.Contains("--opened-search-result-library", StringComparer.Ordinal))
{
    try { OpenedSearchResultLibraryTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--spotify-artist-rows", StringComparer.Ordinal))
{
    try { SpotifyArtistRowsTests.Run(); return 0; }
    catch (Exception exception) { Console.Error.WriteLine(exception); return 1; }
}
if (args.Contains("--tidal-playback-smoke", StringComparer.Ordinal))
{
    TidalPlaybackSmokeTests.Run();
    return 0;
}

// Stale na poziomie pliku, zeby byly widoczne w wydzielonych funkcjach testow.
const string VorbisFixtureBase64 = """
T2dnUwACAAAAAAAAAAC43PvDAAAAAHCxeIUBHgF2b3JiaXMAAAAAAUAfAAAAAAAAgFcAAAAAAACZAU9nZ1MAAAAAAAAAAAAAuNz7wwEAAABjSiSUCz////////////+1A3ZvcmJpcwwAAABMYXZmNjIuMy4xMDABAAAAHwAAAGVuY29kZXI9TGF2YzYyLjExLjEwMCBsaWJ2b3JiaXMBBXZvcmJpcxJCQ1YBAAABAAxSFCElGVNKYwiVUlIpBR1jUFtHHWPUOUYhZBBTiEkZpXtPKpVYSsgRUlgpRR1TTFNJlVKWKUUdYxRTSCFT1jFloXMUS4ZJCSVsTa50FkvomWOWMUYdY85aSp1j1jFFHWNSUkmhcxg6ZiVkFDpGxehifDA6laJCKL7H3lLpLYWKW4q91xpT6y2EGEtpwQhhc+211dxKasUYY4wxxsXiUyiC0JBVAAABAABABAFCQ1YBAAoAAMJQDEVRgNCQVQBABgCAABRFcRTHcRxHkiTLAkJDVgEAQAAAAgAAKI7hKJIjSZJkWZZlWZameZaouaov+64u667t6roOhIasBADIAAAYhiGH3knMkFOQSSYpVcw5CKH1DjnlFGTSUsaYYoxRzpBTDDEFMYbQKYUQ1E45pQwiCENInWTOIEs96OBi5zgQGrIiAIgCAACMQYwhxpBzDEoGIXKOScggRM45KZ2UTEoorbSWSQktldYi55yUTkompbQWUsuklNZCKwUAAAQ4AAAEWAiFhqwIAKIAABCDkFJIKcSUYk4xh5RSjinHkFLMOcWYcowx6CBUzDHIHIRIKcUYc0455iBkDCrmHIQMMgEAAAEOAAABFkKhISsCgDgBAIMkaZqlaaJoaZooeqaoqqIoqqrleabpmaaqeqKpqqaquq6pqq5seZ5peqaoqp4pqqqpqq5rqqrriqpqy6ar2rbpqrbsyrJuu7Ks256qyrapurJuqq5tu7Js664s27rkearqmabreqbpuqrr2rLqurLtmabriqor26bryrLryratyrKua6bpuqKr2q6purLtyq5tu7Ks+6br6rbqyrquyrLu27au+7KtC7vourauyq6uq7Ks67It67Zs20LJ81TVM03X9UzTdVXXtW3VdW1bM03XNV1XlkXVdWXVlXVddWVb90zTdU1XlWXTVWVZlWXddmVXl0XXtW1Vln1ddWVfl23d92VZ133TdXVblWXbV2VZ92Vd94VZt33dU1VbN11X103X1X1b131htm3fF11X11XZ1oVVlnXf1n1lmHWdMLqurqu27OuqLOu+ruvGMOu6MKy6bfyurQvDq+vGseu+rty+j2rbvvDqtjG8um4cu7Abv+37xrGpqm2brqvrpivrumzrvm/runGMrqvrqiz7uurKvm/ruvDrvi8Mo+vquirLurDasq/Lui4Mu64bw2rbwu7aunDMsi4Mt+8rx68LQ9W2heHVdaOr28ZvC8PSN3a+AACAAQcAgAATykChISsCgDgBAAYhCBVjECrGIIQQUgohpFQxBiFjDkrGHJQQSkkhlNIqxiBkjknIHJMQSmiplNBKKKWlUEpLoZTWUmotptRaDKG0FEpprZTSWmopttRSbBVjEDLnpGSOSSiltFZKaSlzTErGoKQOQiqlpNJKSa1lzknJoKPSOUippNJSSam1UEproZTWSkqxpdJKba3FGkppLaTSWkmptdRSba21WiPGIGSMQcmck1JKSamU0lrmnJQOOiqZg5JKKamVklKsmJPSQSglg4xKSaW1kkoroZTWSkqxhVJaa63VmFJLNZSSWkmpxVBKa621GlMrNYVQUgultBZKaa21VmtqLbZQQmuhpBZLKjG1FmNtrcUYSmmtpBJbKanFFluNrbVYU0s1lpJibK3V2EotOdZaa0ot1tJSjK21mFtMucVYaw0ltBZKaa2U0lpKrcXWWq2hlNZKKrGVklpsrdXYWow1lNJiKSm1kEpsrbVYW2w1ppZibLHVWFKLMcZYc0u11ZRai621WEsrNcYYa2415VIAAMCAAwBAgAlloNCQlQBAFAAAYAxjjEFoFHLMOSmNUs45JyVzDkIIKWXOQQghpc45CKW01DkHoZSUQikppRRbKCWl1losAACgwAEAIMAGTYnFAQoNWQkARAEAIMYoxRiExiClGIPQGKMUYxAqpRhzDkKlFGPOQcgYc85BKRljzkEnJYQQQimlhBBCKKWUAgAAChwAAAJs0JRYHKDQkBUBQBQAAGAMYgwxhiB0UjopEYRMSielkRJaCylllkqKJcbMWomtxNhICa2F1jJrJcbSYkatxFhiKgAA7MABAOzAQig0ZCUAkAcAQBijFGPOOWcQYsw5CCE0CDHmHIQQKsaccw5CCBVjzjkHIYTOOecghBBC55xzEEIIoYMQQgillNJBCCGEUkrpIIQQQimldBBCCKGUUgoAACpwAAAIsFFkc4KRoEJDVgIAeQAAgDFKOSclpUYpxiCkFFujFGMQUmqtYgxCSq3FWDEGIaXWYuwgpNRajLV2EFJqLcZaQ0qtxVhrziGl1mKsNdfUWoy15tx7ai3GWnPOuQAA3AUHALADG0U2JxgJKjRkJQCQBwBAIKQUY4w5h5RijDHnnENKMcaYc84pxhhzzjnnFGOMOeecc4wx55xzzjnGmHPOOeecc84556CDkDnnnHPQQeicc845CCF0zjnnHIQQCgAAKnAAAAiwUWRzgpGgQkNWAgDhAACAMZRSSimllFJKqKOUUkoppZRSAiGllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimllFJKKaWUUkoppZRSSimVUkoppZRSSimllFJKKaUAIN8KBwD/BxtnWEk6KxwNLjRkJQAQDgAAGMMYhIw5JyWlhjEIpXROSkklNYxBKKVzElJKKYPQWmqlpNJSShmElGILIZWUWgqltFZrKam1lFIoKcUaS0qppdYy5ySkklpLrbaYOQelpNZaaq3FEEJKsbXWUmuxdVJSSa211lptLaSUWmstxtZibCWlllprqcXWWkyptRZbSy3G1mJLrcXYYosxxhoLAOBucACASLBxhpWks8LR4EJDVgIAIQEABDJKOeecgxBCCCFSijHnoIMQQgghREox5pyDEEIIIYSMMecghBBCCKGUkDHmHIQQQgghhFI65yCEUEoJpZRSSucchBBCCKWUUkoJIYQQQiillFJKKSGEEEoppZRSSiklhBBCKKWUUkoppYQQQiillFJKKaWUEEIopZRSSimllBJCCKGUUkoppZRSQgillFJKKaWUUkooIYRSSimllFJKCSWUUkoppZRSSikhlFJKKaWUUkoppQAAgAMHAIAAI+gko8oibDThwgMQAAAAAgACTACBAYKCUQgChBEIAAAAAAAIAPgAAEgKgIiIaOYMDhASFBYYGhweICIkAAAAAAAAAAAAAAAABE9nZ1MABMADAAAAAAAAuNz7wwIAAAA/BbY+BTgUEhQjipUZ81O9AoBfTIZAZUAKGamKVqd3pxvYDz80TdNaaw3cSDfSdV3XdV3XdV2VNVjDYY7oiI7o7wSSlpndjVcA8FQBAAAAhBRyaT6lAJaWmX0brwBAVQAAAICQQioDNJKWmd2NVwDwWQUAAABirIh35xcKhstQWc0rAPSdGQByAGSIhp6Gv12MkxDV2lKimaT3PfLd2wU=
""";
const long VorbisLiveStreamSampleOffset = 2_256_060_119_296;

// KAZDY TEST ODDZIELNIE. Wczesniej cala lista stala w jednym wspolnym bloku try i
// PIERWSZA awaria konczyla caly przebieg - o pozostalych kilkudziesieciu testach nie
// dowiadywalismy sie niczego, wiec jedna usterka zaslaniala wszystkie nastepne.
// Teraz kazdy test ma wlasny blok, a na koncu wypisujemy PELNA liste awarii.
// Tak samo dziala zestaw Core (tests/AccessibleMediaController.Core.SmokeTests).
var tests = new (string Name, Action Test)[]
{
    ("Enter na wyniku: otwieranie bez Biblioteki na prawdziwym oknie", SearchResultOpenWithoutLibraryTests.Run),
    ("Sonos: lista głośników i grup w oknie konta", SonosDevicesWindowTests.Run),
    ("Sonos: sesja, aktywna grupa, odtwarzacz i polecenia", SonosSessionUiTests.Run),
    ("Sonos: wejście do sesji rzeczywistą drogą użytkownika", SonosSessionEntryUiTests.Run),
    ("Sonos: odświeżanie sesji prawdziwym licznikiem odtwarzacza", SonosSessionPollingUiTests.Run),
    ("Sonos: sesja wobec rzeczywistej zmiany konta", SonosSessionAccountUiTests.Run),
    ("Sonos: jawne odświeżanie grup i unieważnienie znikniętego celu", SonosTopologyRefreshUiTests.Run),
    ("Sonos: dostępny wybór domu, anulowanie bez zmian i zapis wyboru", SonosHouseholdChoiceUiTests.Run),
    ("Sonos: kontrolki odtwarzacza, przycisk i czas z odczytu grupy", SonosPlayerUiTests.Run),
    ("Sonos: dostępny podgląd ulubionych bieżącego domu (F2, tylko GET)", SonosFavoritesUiTests.Run),
    ("Sonos: układ nawigacji sesji rzeczywistą drogą użytkownika", SonosNavigationUxTests.Run),
    ("Sonos: uruchamianie ulubionego z okna - Odtwórz/Enter, spóźniony wynik (F3c)", SonosFavoritePlayUiTests.Run),
    ("Sonos: uruchamianie ulubionego realną drogą właściciela konta i HTTP (F3c)", SonosFavoritePlayRealOwnerTests.Run),
    ("Sonos: Biblioteka materiału (Ctrl+L), playlisty i wybór celu (Ctrl+F5)", SonosLibraryUiTests.Run),
    ("Sonos: Spacja z aktualnego stanu i szybkie powtórzenia głośności z wtyczki NVDA", SonosFavoritePlayRealOwnerTests.RunSpaceAndVolumeRepeatAfter421),
    ("Sonos: własne stacje przez rzeczywistego właściciela i HTTP", SonosFavoritePlayRealOwnerTests.RunOwnStreams),
    ("Sonos: import playlisty do Moich stacji - menu Plik, prawdziwy plik i zapis", SonosFavoritePlayRealOwnerTests.RunOwnStreamsImport),
    ("Sonos: Ctrl+cyfra z podlisty przełącza sesję i wraca w to samo miejsce", SonosFavoritePlayRealOwnerTests.RunSublistSessionSwitch),
    ("Sonos: powrót do wszystkich trzech podlist i granice wyboru sesji", SonosFavoritePlayRealOwnerTests.RunSublistAllThree),
    ("Sonos: wybór głośników (Ctrl+F5) - skład grupy realną drogą właściciela i HTTP", SonosFavoritePlayRealOwnerTests.RunSpeakerSelection),
    ("Sonos: presety sesji - przypisanie, trwałość i uruchomienie realną drogą i HTTP", SonosFavoritePlayRealOwnerTests.RunPresets),
    // Te dwa zestawy mialy dotad TYLKO wlasne przelaczniki (--sonos-after417-parts,
    // --sonos-after417-transport-presets), wiec pelny przebieg Windows ich nie
    // uruchamial i ich regresja nie zatrzymalaby wydania. Teraz sa w TABELI.
    ("Sonos: zbędne zapowiedzi postępu w zwykłym AMC są wyciszone, a wynik i błąd zostają", SonosFavoritePlayRealOwnerTests.RunQuietProgress),
    ("Sonos: granice po 4.1.7 - Ctrl+F5, odświeżanie okna celu i podlisty", SonosFavoritePlayRealOwnerTests.RunAfter417ThreeParts),
    ("Sonos: transport i presety po 4.1.7 na wszystkich trzech podlistach", SonosFavoritePlayRealOwnerTests.RunAfter417TransportPresets),
    // Te dwa zestawy mialy TYLKO wlasne przelaczniki (--sonos-details-gestures,
    // --sonos-own-streams-order-window), wiec PELNY przebieg Windows ich NIE
    // uruchamial i ich regresja nie zatrzymalaby wydania. Teraz sa w TABELI.
    // RunSpaceAndVolumeRepeatAfter421 JEST juz wyzej - nie dublowac.
    ("Sonos: Strzałka w lewo i Ctrl+C/Ctrl+Shift+C na prawdziwych modalach stacji i ulubionych", SonosFavoritePlayRealOwnerTests.RunDetailsGestures),
    ("Sonos: kolejność Moich stacji na prawdziwym modalu - Alt+cyfry, Alt+strzałki, Ctrl+X/V", SonosFavoritePlayRealOwnerTests.RunOwnStreamsOrderInRealWindow),
    ("Schowek: lokalizacje bez nazw w rzeczywistych handlerach", SonosFavoritePlayRealOwnerTests.RunClipboardLocations),
    ("Normalizacja osi czasu fragmentu OGG/Vorbis", () => TestNormalizedVorbisTimeline(VorbisFixtureBase64, VorbisLiveStreamSampleOffset)),
    ("Accessible Playback Status Strip", TestAccessiblePlaybackStatusStrip),
    ("Editable Field Replacement", TestEditableFieldReplacement),
    ("Global Prefix Capture", TestGlobalPrefixCapture),
    ("Menu Accessibility", TestMenuAccessibility),
    ("Session Selection Accessibility", TestSessionSelectionAccessibility),
    ("Segmented Date Time Digit Entry", TestSegmentedDateTimeDigitEntry),
    ("Radio Schedule Accessibility", TestRadioScheduleAccessibility),
    ("State Persistence Queue", TestStatePersistenceQueue),
    ("Periodic Playback Checkpoints", PeriodicPlaybackCheckpointTests.Run),
    ("Wznowienie po pauzie w tym samym miejscu nie przewija toru", ResumeInPlaceTests.Run),
    ("Wyjście bez wybranego urządzenia idzie za domyślnym w Windows", DefaultOutputFollowTests.Run),
    ("Radio Recognition Announcement Policy", TestRadioRecognitionAnnouncementPolicy),
    ("Radio Recognition Scheduling Policy", TestRadioRecognitionSchedulingPolicy),
    ("Radio Recognition Setting Accessibility", TestRadioRecognitionSettingAccessibility),
    ("Radio Recognition History Filter Accessibility", TestRadioRecognitionHistoryFilterAccessibility),
    ("Playback Audio Setting Accessibility", TestPlaybackAudioSettingAccessibility),
    ("Audio Output Device Accessibility", TestAudioOutputDeviceAccessibility),
    ("Wii M Device Manager Accessibility", TestWiiMDeviceManagerAccessibility),
    ("Nazwa odtwarzacza radia dla czytnika", TestRadioPlayerControlName),
    ("Podcast Episode File Action Keyboard Map", TestPodcastEpisodeFileActionKeyboardMap),
    ("Audio Output Pause Race Guard", TestAudioOutputPauseRaceGuard),
    ("Track Change Silences Previous Pipeline", TestTrackChangeSilencesPreviousPipeline),
    ("Podcast Network Source Policy", TestPodcastNetworkSourcePolicy),
    ("Komunikat oczekiwania na premierę YouTube", YouTubePremiereTests.Run),
    ("You Tube Channel Feed Addresses", TestYouTubeChannelFeedAddresses),
    ("You Tube Channel Feed Parsing", TestYouTubeChannelFeedParsing),
    ("Podcast Feed Client", TestPodcastFeedClient),
    ("SoundCloud Podcast Client", TestSoundCloudPodcastClient),
    ("SoundCloud Podcast Directory Client", TestSoundCloudPodcastDirectoryClient),
    ("Podcast Chapter Client", TestPodcastChapterClient),
    ("Podcast Episode Downloader", TestPodcastEpisodeDownloader),
    ("Apple Podcast Directory Client", TestApplePodcastDirectoryClient),
    ("Spreaker Podcast Directory Client", TestSpreakerPodcastDirectoryClient),
    ("Podcast OPML Import Selection Accessibility", TestPodcastOpmlImportSelectionAccessibility),
    ("TIDAL Refresh Request", TestTidalRefreshRequest),
    ("TIDAL Playback Smoke Tests", TidalPlaybackSmokeTests.Run),
    ("TIDAL Interaction Smoke Tests", TidalInteractionSmokeTests.Run),
    ("Enter na wyniku: Biblioteka radia, TIDAL i Spotify w obu trybach", OpenedSearchResultLibraryTests.Run),
    ("Widocznosc polecen menu wedlug sesji", SessionMenuScopeTests.Run),
    ("Wspolne podglady Alt+R, Alt+Shift+R i Ctrl+I ze wszystkich sesji", TransientPreviewShortcutTests.Run),
    ("Powrot z podgladu, fokus i ochrona odsluchu", TransientPreviewAcceptanceTests.Run),
    ("Historia nagran po zmianie plikow i ponownym starcie", RecordingFilesAcceptanceTests.Run),
    ("Bezpieczne powielanie planu nagrywania", RadioScheduleCopyTests.Run),
    ("Proste powiązania Spotify z klawiatury", SpotifyRelationsAcceptanceTests.Run),
    ("Spotify: nowa playlista pozostaje widoczna i przyjmuje element", SpotifyPlaylistFreshCreationTests.Run),
    ("Ustawienie kopii po edycji i jego dostępność", AudioEditBackupSettingsTests.Run),
    ("Pozostawanie na liście po uruchomieniu stacji Enterem", RadioEnterStaysOnListTests.Run),
    ("Bezpieczne sprzątanie nowych kopii po edycji", () => {
        if (Task.Run(AudioEditBackupRetentionTests.Run).GetAwaiter().GetResult() != 0)
            throw new Exception("Nie przeszły testy kopii po edycji");
    }),
    ("Skróty i eksport zaznaczonego audio", AudioClipShortcutAcceptanceTests.Run),
    ("Bezpieczne dopisanie fragmentu do istniejącego audio", () => Task.Run(AudioClipAppendTests.Run).GetAwaiter().GetResult()),
    ("Wspólna decyzja o edycji pliku chmurowego (natywnie, cięcie i dopisanie)", () =>
    {
        if (Task.Run(CloudEditNativeGuardTests.Run).GetAwaiter().GetResult() != 0)
            throw new Exception("Nie przeszły natywne testy decyzji o edycji pliku chmurowego");
    }),
    ("Skrot nie powtorzony w nazwie dynamicznego menu", DynamicMenuShortcutNameTests.Run),
    ("Presety TIDAL bez odtwarzacza probek", TidalPresetRoutingTests.Run),
    ("Opcje odtwarzania sesji w Ustawieniach", SessionOptionsInSettingsTests.Run),
    ("Zapis Podcastów stosuje politykę pamięci pozycji sesji", PodcastSessionResumeCaptureTests.Run),
    ("NVDA Bridge Smoke Tests", NvdaBridgeSmokeTests.Run),
    ("Folder nagran harmonogramu i preset TIDAL na WiiM", RadioFolderAndWiiMPresetTests.Run),
    ("Zapowiedz presetu folderu lokalnego bez numeru presetu", LocalFolderPresetAnnouncementTests.Run),
    ("Oczyszczone srodowisko skladnikow zewnetrznych", ExternalToolEnvironmentTests.Run),
        ("Kolejnosc odczytu w okienkach", AccessibleDialogOrderTests.Run),
    ("TIDAL Playlist Picker Accessibility", TestTidalPlaylistPickerAccessibility),
    ("Podcast Download Settings Accessibility", TestPodcastDownloadSettingsAccessibility),
    ("Podcast Description Text Order", TestPodcastDescriptionTextOrder),
    ("Radio Preset Accessible Labels", TestRadioPresetAccessibleLabels),
    ("Radio Preset Keyboard Map", TestRadioPresetKeyboardMap),
    ("Main Window Digit Shortcut Routing", TestMainWindowDigitShortcutRouting),
    ("Czas z oryginalnego TIDALa mowiony sama liczba", TestTidalDesktopCzasMowiSamaLiczbe),
    ("Player Departure Playback Policy", TestPlayerDeparturePlaybackPolicy),
    ("Active Radio Recording Focus Context", TestActiveRadioRecordingFocusContext),
    ("Search Navigation", TestSearchNavigation),
    ("Podcast Directory Search Merge", TestPodcastDirectorySearchMerge),
    ("Canonical Membership Resolution", TestCanonicalMembershipResolution),
    ("Player List Return Selection", TestPlayerListReturnSelection),
    ("Main Window Focus Recovery Policy", TestMainWindowFocusRecoveryPolicy),
    ("Podcast Download Start Announcement", TestPodcastDownloadStartAnnouncement),
    ("Player Audio Processing Keyboard Map", TestPlayerAudioProcessingKeyboardMap),
    ("Player Volume Keyboard Map", TestPlayerVolumeKeyboardMap),
    ("Playlist Presentation", TestPlaylistPresentation),
    ("Guard Does Not Block Position Reads", TestGuardDoesNotBlockPositionReads),
    ("Complete Output Chain Monitor", TestCompleteOutputChainMonitor),
    ("Invalid Samples Are Silenced", TestInvalidSamplesAreSilenced),
    ("Playback Audio Processors", TestPlaybackAudioProcessors),
    ("Guard Rejects Absurd Duration", TestGuardRejectsAbsurdDuration),
    ("Managed MP3 Fallback", TestManagedMp3Fallback),
    ("Audio Clip Exporter", TestAudioClipExporter),
    ("Audio Clip Original Editor", TestAudioClipOriginalEditor),
    ("Audio Clip Export Accessibility", TestAudioClipExportAccessibility),
    ("Chapter Window Accessibility", TestChapterWindowAccessibility),
    ("Embedded Media Chapters", TestEmbeddedMediaChapters),
    ("FFmpeg Component Security", TestFfmpegComponentSecurity),
    ("Yt-dlp Component Security", TestYtDlpComponentSecurity),
    ("You Tube Source Resolver", TestYouTubeSourceResolver),
    ("YouTube: osobne i chronione poświadczenia profili", YouTubeCredentialBoundaryTests.Run),
    ("You Tube Search Results", TestYouTubeSearchResults),
    ("You Tube Collection Results", TestYouTubeCollectionResults),
    ("Radio You Tube Address Accessibility", TestRadioYouTubeAddressAccessibility),
    ("Wave Metadata And Damaged Containers", TestWaveMetadataAndDamagedContainers),
    ("Local Video Audio Extraction", TestLocalVideoAudioExtraction),
    ("Local Transport Stream Recovery", TestLocalTransportStreamRecovery),
    ("Radio Browser Search Mapping", TestRadioBrowserSearchMapping),
    ("Radio Schedule Station Scope", TestRadioScheduleStationScope),
    ("Radio Playlist Import", TestRadioPlaylistImport),
    ("Radio Playlist Resolution", TestRadioPlaylistResolution),
    ("Radio Audio Metadata Validation", TestRadioAudioMetadataValidation),
    ("Radio Stream Title Metadata", TestRadioStreamTitleMetadata),
    ("Legacy Radio Content Types", TestLegacyRadioContentTypes),
    ("Radio Compatibility Candidates", TestRadioCompatibilityCandidates),
    ("Radio Reconnect Format Compatibility", TestRadioReconnectFormatCompatibility),
    ("Radio Recording Folder Fallback", TestRadioRecordingFolderFallback),
    ("Radio Recording Split Control", TestRadioRecordingSplitControl),
    ("Radio Recording Published File After Stream Failure", TestRadioRecordingControlKeepsPublishedFileAfterStreamFailure),
    ("Recording monitor timeline and active rename", RecordingMonitorTests.Run),
    ("Radio Recording Split Pipeline", TestRadioRecordingSplitPipeline),
    ("Radio Recording Staging Publication", TestRadioRecordingStagingPublication),
    ("Scheduled Radio Segmentation", TestScheduledRadioSegmentation),
    ("Scheduled Radio Recording Interruption Tracker", TestScheduledRadioRecordingInterruptionTracker),
    ("Shazam Fingerprint", TestShazamFingerprint),
    ("Recognition Search Links", TestRecognitionSearchLinks),
    ("Radio MP3 Recording", TestRadioMp3Recording),
    ("ICY Frame Radio", TestIcyFrameRadio),
    ("Legacy ICY MP3 Stream", TestLegacyIcyMp3Stream),
    ("Legacy ICY Cancellation", TestLegacyIcyCancellation),
    ("BASS Cancellation", TestBassCancellation),
    ("Skrot Alt+Shift+R naprawde wywoluje historie nagrywania", TestSkrotHistoriiNagrywaniaJestWywolywany),
    ("Zywa transmisja ma zapas dzwieku przeciw zacieciom", TestZywaTransmisjaMaZapasDzwieku),
    ("Opis podcastu: strzalka w prawo i tryb przegladania", TestOpisPodcastuStrzalkaWPrawoIPrzegladanie),
    ("Historia nagrywania bez pobranych podcastow", TestHistoriaNagrywaniaBezPobranychPodcastow),
    ("Okno stacji bez martwych pol odtwarzania", TestOknoStacjiBezMartwychPolOdtwarzania),
    ("Stacja gra gdy format nie obsluguje regulacji predkosci", TestStacjaGraGdyFormatBezRegulacjiPredkosci),
    ("Log radia zapisuje tresc bledu, nie tylko typ", TestLogRadiaZapisujeTrescBledu),
    ("Opcje strumienia stacji radiowej dzialaja", TestOpcjeStrumieniaStacjiRadiowej),
    ("Transmisja z obrazem i dzwiekiem daje dzwiek", TestTransmisjaZObrazemDajeDzwiek),
    ("Duzy bufor transmisji lezy na dysku, maly w pamieci", TestBuforTransmisjiLezyNaDyskuGdyDuzy),
    ("Bufor transmisji ma regulacje predkosci", TestBuforTransmisjiMaRegulacjePredkosci),
    ("Pomoc TimeShift podaje właściwe skróty", TimeshiftRateHelpTests.Run),
    ("Koszt i zgodnosc zapisu lokalnego stanu", CaptureLocalMediaStateCostTests.Run),
    ("TimeShift: procent aktualnego bufora", TimeshiftPercentageTests.Run),
    ("TimeShift: cyfry w oknie odtwarzacza", TimeshiftPercentageTests.RunUi),
    ("TimeShift: bezpieczne zatrzymanie i długie okno tempa", AccessibleMediaController.Windows.SmokeTests.TimeshiftTempoLifetimeTests.Run),
    ("Spotify: trwały wybór odtwarzacza w ustawieniach", SpotifyEngineSettingsTests.Run),
    ("Pomoc kontekstowa dziala pod Shift+F1", TestPomocKontekstowaPodShiftF1),
    ("Natywne gesty czytnika nie uruchamiają poleceń AMC", NativeReaderGesturePassThroughTests.Run),
    ("Brak dysku chmurowego mowi prawde, nie radzi czekac", TestBrakDyskuChmurowegoMowiPrawde),
    ("Zywa transmisja YouTube nie cofa dzwieku", TestLiveYouTubeUsesFfmpegAndDoesNotSeek),
    ("Spotify zachowuje pozycję także poprzedniego utworu", SpotifyOptionsPersistenceTests.Run),
    ("Zdalne wyszukiwanie Spotify jak TIDAL", SpotifySearchTests.Run),
    ("Albumy wykonawcy Spotify w granicach limitu endpointu", SpotifyArtistAlbumPagingTests.Run),
    ("Przeglad wykonawcy Spotify: kategorie, utwory z katalogu, powrot i guardy", SpotifyArtistRowsTests.Run),
    ("Podcasty Spotify: zapisane podcasty, odcinki i oba silniki", SpotifyPodcastsTests.Run),
    ("Odcinek Spotify prowadzi do podcastu zamiast albumu", SpotifyPodcastParentTests.Run),
    ("Wyjście sesji Spotify — Librespot", SpotifyLibrespotOutputTests.Run),
    ("Jedna kolekcja i kolejka Spotify dla obu silników", SpotifyNativeCollectionTests.Run),
    ("Jedna sesja Spotify i silnik z zapisu w rzeczywistym oknie", SpotifyStartupEngineTests.Run),
    ("Cykl zycia kolejki Spotify: zmiana, zapis, restart, pierwsza synchronizacja", SpotifyQueueLifecycleTests.Run),
    ("Druga kopia kolejki zgodna ze snapshotem Capture w rzeczywistym EnsureQueueOrder", QueueRemoteCopyConsistencyTests.Run),
    ("Preset albumu Spotify gra album bez ruszania listy", SpotifyAlbumPresetTests.Run),
    ("Alt+D w obu handlerach i numery sesji z dziurami w UI", SpotifyDescriptionAndSlotUiTests.Run),
    ("F11 otwiera aktualizacje z głównego okna", ApplicationUpdateRoutingTests.Run),
    ("Dostępne okno aktualizacji AMC", ApplicationUpdateWindowTests.Run),
    ("Sprawdzona paczka i cykl instalatora AMC", ApplicationUpdateManagerTests.Run),
    ("Nieudany zapis stanu nie zamyka AMC po cichu przy aktualizacji", ApplicationUpdateSaveFailureTests.Run),
    ("Librespot: pauza, stop i nowy utwór podczas ustawiania głośności", SpotifyLibrespotPreparationRaceTests.Run),
    ("Librespot: cykl życia hosta, wyjście dźwięku i straż przygotowania", SpotifyLibrespotLifecycleTests.Run),
    ("Librespot: regresje odbioru cyklu życia", SpotifyLibrespotLifecycleTests.RunReviewRegressions),
    ("Librespot: oddzielne logowanie natywnej sesji Spotify", SpotifyLibrespotAuthenticationTests.Run),
    ("Librespot: dostępne okno parowania i anulowanie", SpotifyLibrespotAccountWindowTests.Run),
    ("Spotify: logowanie biblioteki bezpośrednio i osobne parowanie odtwarzacza", SpotifyAccountRoutingTests.Run),
    ("Sesja Spotify ma konto pod Ctrl+F5", TestSpotifyKontoPodCtrlF5),
    ("Spotify nie przesuwa numerow istniejacych sesji", TestSpotifyNiePrzesuwaNumerowSesji),
    ("Adres powrotu Spotify nie uzywa nazwy localhost", TestSpotifyAdresPowrotuBezLocalhost),
    ("Okno konta Spotify nie da sie zamknac w trakcie logowania", TestSpotifyOknoNieZamykaSieWTrakcie),
    ("Pobieranie biblioteki Spotify trafia do sesji", TestSpotifyBibliotekaTrafiaDoSesji),
    ("Czesciowa awaria pobierania Spotify nie kasuje wyniku", TestSpotifyCzesciowyWynikZachowany),
    ("Obsluga listy Spotify jest taka jak w TIDAL", TestSpotifyObslugaListyJakTidal),
    ("Album Spotify pokazuje tytuly utworow", TestSpotifyAlbumPokazujeTytulyUtworow),
    ("Okno opcji Spotify daje pamiec pozycji bez martwych DSP", TestSpotifyOknoOpcjiBezMartwychDsp),
};

var failures = new List<string>();
foreach (var (name, test) in tests)
{
    try
    {
        // Testy same wypisuja szczegolowe "OK: ..." ze swoim wlasnym opisem, wiec
        // tutaj NIE powtarzamy - inaczej czytnik ekranu czyta kazdy test dwa razy.
        test();
    }
    catch (Exception exception)
    {
        // Krotki komunikat na liste, pelny slad stosu osobno - zeby czytnik ekranu
        // nie musial brnac przez slad stosu, szukajac nazwy testu.
        failures.Add($"BLAD: {name}: {exception.Message}");
        Console.Error.WriteLine($"BLAD: {name}: {exception}");
    }
}

// Testy zywe (siec, prawdziwe adresy) tylko na zadanie, podane argumentami.
foreach (var mediaPath in args)
{
    var etykieta = $"test zywy {mediaPath}";
    try
    {
        RunLiveTest(mediaPath);
        Console.WriteLine($"OK: {etykieta}");
    }
    catch (Exception exception)
    {
        failures.Add($"BLAD: {etykieta}: {exception.Message}");
        Console.Error.WriteLine($"BLAD: {etykieta}: {exception}");
    }
}

if (failures.Count == 0)
{
    Console.WriteLine($"WSZYSTKIE TESTY OK: {tests.Length + args.Length}");
    return 0;
}

Console.Error.WriteLine();
Console.Error.WriteLine($"PODSUMOWANIE: nie przeszlo {failures.Count} z {tests.Length + args.Length}:");
foreach (var failure in failures) Console.Error.WriteLine(failure);
return 1;
}

static void TestNormalizedVorbisTimeline(string fixtureBase64, long liveStreamSampleOffset)
{
    var path = Path.Combine(Path.GetTempPath(), $"amc-offset-vorbis-{Guid.NewGuid():N}.ogg");
    try
    {
        var bytes = Convert.FromBase64String(fixtureBase64);
        AddGranuleOffset(bytes, liveStreamSampleOffset);
        File.WriteAllBytes(path, bytes);

        using var reader = new NormalizedVorbisWaveReader(path);
        Assert(reader.HasNormalizedTimeline, "Nie rozpoznano osi czasu fragmentu transmisji.");
        Assert(
            Math.Abs(reader.SampleOrigin - liveStreamSampleOffset) < reader.WaveFormat.SampleRate * 2L,
            $"Nie odjeto poczatkowego numeru probki: {reader.SampleOrigin}.");
        Assert(reader.TotalTime > TimeSpan.Zero && reader.TotalTime < TimeSpan.FromSeconds(1),
            $"Nieprawidlowy czas fragmentu: {reader.TotalTime}.");

        reader.CurrentTime = TimeSpan.FromTicks(reader.TotalTime.Ticks / 2);
        var buffer = new byte[16_384];
        Assert(reader.Read(buffer, 0, buffer.Length) > 0, "Przewiniety fragment nie zwrocil dzwieku.");

        reader.Position = 0;
        long totalRead = 0;
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            totalRead += read;
            Assert(totalRead <= reader.Length, "Czytnik przekroczyl rzeczywisty koniec fragmentu.");
        }
        Assert(totalRead == reader.Length, "Czytnik nie zatrzymal sie dokladnie na koncu fragmentu.");
        Console.WriteLine("OK: normalizacja osi czasu fragmentu OGG/Vorbis");
    }
    finally
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

static void RunLiveTest(string mediaPath)
{
    if (mediaPath.StartsWith("--bass-radio-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveBassRadio(mediaPath["--bass-radio-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--system-radio-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveSystemRadio(mediaPath["--system-radio-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--radio-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveLegacyRadio(mediaPath["--radio-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--hls-radio-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveHlsRadio(mediaPath["--hls-radio-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--youtube-live-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveYouTubeRadio(mediaPath["--youtube-live-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--youtube-search-query=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveYouTubeSearch(mediaPath["--youtube-search-query=".Length..]);
    }
    else if (mediaPath.StartsWith("--youtube-collection-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveYouTubeCollection(mediaPath["--youtube-collection-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--youtube-seek-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveYouTubeSeek(mediaPath["--youtube-seek-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--radio-metadata-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveRadioMetadata(mediaPath["--radio-metadata-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--ffmpeg-local-path=", StringComparison.OrdinalIgnoreCase))
    {
        TestFfmpegLocalFile(mediaPath["--ffmpeg-local-path=".Length..]);
    }
    else if (mediaPath.StartsWith("--podcast-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLivePodcast(mediaPath["--podcast-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--podcast-chapter-page-url=", StringComparison.OrdinalIgnoreCase))
    {
        TestLivePodcastChapterPage(mediaPath["--podcast-chapter-page-url=".Length..]);
    }
    else if (mediaPath.StartsWith("--apple-podcast-query=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveApplePodcastDirectory(mediaPath["--apple-podcast-query=".Length..]);
    }
    else if (mediaPath.StartsWith("--spreaker-podcast-query=", StringComparison.OrdinalIgnoreCase))
    {
        TestLiveSpreakerPodcastDirectory(mediaPath["--spreaker-podcast-query=".Length..]);
    }
    else if (mediaPath.Equals("--install-ffmpeg", StringComparison.OrdinalIgnoreCase))
    {
        var result = FfmpegComponentManager.CheckAndUpdateAsync(
                installAvailable: true,
                cancellationToken: CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        Assert(result.Success && result.Status.Installed, result.Message);
        Console.WriteLine($"OK: {result.Message}");
    }
    else if (mediaPath.Equals("--install-yt-dlp", StringComparison.OrdinalIgnoreCase))
    {
        var result = YtDlpComponentManager.CheckAndUpdateAsync(
                installAvailable: true,
                cancellationToken: CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        Assert(result.Success && result.Status.Installed, result.Message);
        Console.WriteLine($"OK: {result.Message}");
    }
    else
    {
        TestFormatMetadata(mediaPath);
    }
}

static void TestMenuAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            var mainMenu = new Menu();
            var topLevel = new MenuItem { Header = "_Odtwarzanie" };
            var command = new MenuItem
            {
                Header = "Wycisz lub przywróć dźwięk _bieżącej sesji",
                InputGestureText = "Ctrl+M"
            };
            AutomationProperties.SetName(command, "Wycisz lub przywróć dźwięk bieżącej sesji, Ctrl+M");
            topLevel.Items.Add(command);
            var sessionsCommand = new MenuItem
            {
                Header = "_Lista sesji",
                InputGestureText = "Ctrl+Shift+S"
            };
            AutomationProperties.SetName(sessionsCommand, "Lista sesji");
            AutomationProperties.SetAcceleratorKey(sessionsCommand, "Ctrl+Shift+S");
            topLevel.Items.Add(sessionsCommand);
            var globalAudioMenu = new MenuItem
            {
                Header = "Cisza między utworami — ustawienie globalne: bez dodatkowej ciszy",
                InputGestureText = "prefiks C"
            };
            AutomationProperties.SetAcceleratorKey(globalAudioMenu, "po prefiksie C");
            topLevel.Items.Add(globalAudioMenu);
            var hiddenCommand = new MenuItem
            {
                Header = "Ukryte polecenie innej sesji",
                Visibility = System.Windows.Visibility.Collapsed
            };
            topLevel.Items.Add(hiddenCommand);
            mainMenu.Items.Add(topLevel);

            MenuAccessibility.NormalizeMainMenu(mainMenu);

            Assert(topLevel.Header?.ToString() == "_Odtwarzanie", "Usunięto literę dostępu z głównej kategorii menu.");
            Assert(AutomationProperties.GetName(topLevel) == "Odtwarzanie", "Nazwa kategorii menu zawiera znak mnemonika.");
            Assert(command.Header?.ToString() == "Wycisz lub przywróć dźwięk bieżącej sesji", "Nie usunięto mnemonika z polecenia menu.");
            Assert(AutomationProperties.GetName(command) == "Wycisz lub przywróć dźwięk bieżącej sesji", "Nazwa polecenia powtarza skrót.");
            Assert(command.InputGestureText == "Ctrl+M", "Usunięto widoczny skrót polecenia.");
            Assert(AutomationProperties.GetAcceleratorKey(command) == "Ctrl+M",
                "Skrót widoczny w menu nie został przekazany do UI Automation.");
            Assert(AutomationProperties.GetName(sessionsCommand) == "Lista sesji",
                "Menu sesji nie ma pojedynczej nazwy użytkowej.");
            Assert(AutomationProperties.GetAcceleratorKey(sessionsCommand) == "Ctrl+Shift+S",
                "Menu sesji nie podaje głównego skrótu Ctrl+Shift+S.");
            Assert(AutomationProperties.GetName(globalAudioMenu) == "Cisza między utworami — ustawienie globalne: bez dodatkowej ciszy",
                "Globalne menu ciszy nie ma jednoznacznej nazwy.");
            Assert(AutomationProperties.GetAcceleratorKey(globalAudioMenu) == "po prefiksie C",
                "Globalne menu ciszy utraciło informację o prefiksie.");
            Assert(AutomationProperties.GetPositionInSet(command) == 1,
                "Pierwsza widoczna pozycja menu ma błędny numer w zestawie.");
            Assert(AutomationProperties.GetPositionInSet(sessionsCommand) == 2,
                "Druga widoczna pozycja menu ma błędny numer w zestawie.");
            Assert(AutomationProperties.GetPositionInSet(globalAudioMenu) == 3,
                "Trzecia widoczna pozycja menu ma błędny numer w zestawie.");
            Assert(AutomationProperties.GetSizeOfSet(command) == 3
                && AutomationProperties.GetSizeOfSet(globalAudioMenu) == 3,
                "Ukryte polecenie jest wliczane do rozmiaru dostępnego menu.");
            Assert(AutomationProperties.GetPositionInSet(hiddenCommand) == -1
                && AutomationProperties.GetSizeOfSet(hiddenCommand) == -1,
                "Ukryte polecenie zachowało metadane widocznego zestawu.");

            var contextMenu = new ContextMenu();
            var contextCommand = new MenuItem
            {
                Header = "_Rozpoznane utwory",
                InputGestureText = "Ctrl+Alt+S"
            };
            AutomationProperties.SetName(contextCommand, "Rozpoznane utwory, Ctrl+Alt+S");
            contextMenu.Items.Add(contextCommand);
            var audioMenu = new MenuItem
            {
                Header = "Cisza między utworami: bez dodatkowej ciszy",
                InputGestureText = "Shift+C"
            };
            AutomationProperties.SetAcceleratorKey(audioMenu, "Shift+C");
            var noSilenceChoice = new MenuItem
            {
                Header = "Bez dodatkowej ciszy",
                IsCheckable = true,
                IsChecked = true
            };
            audioMenu.Items.Add(noSilenceChoice);
            contextMenu.Items.Add(audioMenu);
            var hiddenContextCommand = new MenuItem
            {
                Header = "Ukryte polecenie innej sesji",
                Visibility = System.Windows.Visibility.Collapsed
            };
            contextMenu.Items.Add(hiddenContextCommand);

            MenuAccessibility.NormalizeContextMenu(contextMenu);

            Assert(contextCommand.Header?.ToString() == "Rozpoznane utwory", "Nie usunięto mnemonika z menu kontekstowego.");
            Assert(AutomationProperties.GetName(contextCommand) == "Rozpoznane utwory", "Menu kontekstowe powtarza skrót w nazwie.");
            Assert(contextCommand.InputGestureText == "Ctrl+Alt+S", "Usunięto skrót menu kontekstowego.");
            Assert(AutomationProperties.GetName(audioMenu) == "Cisza między utworami: bez dodatkowej ciszy",
                "Nazwa menu ciszy nie opisuje jednoznacznie wartości neutralnej.");
            Assert(AutomationProperties.GetAcceleratorKey(audioMenu) == "Shift+C",
                "Lokalny skrót odtwarzacza nie jest oddzielony od nazwy menu.");
            Assert(AutomationProperties.GetName(noSilenceChoice) == "Bez dodatkowej ciszy",
                "Wybór ciszy nie ma jawnej nazwy użytkowej.");
            Assert(noSilenceChoice.IsChecked, "Normalizacja menu zmieniła zaznaczoną wartość ciszy.");
            Assert(AutomationProperties.GetPositionInSet(contextCommand) == 1
                   && AutomationProperties.GetPositionInSet(audioMenu) == 2
                   && AutomationProperties.GetSizeOfSet(contextCommand) == 2,
                "Menu kontekstowe wlicza ukryte polecenia do informacji o pozycji.");
            Assert(AutomationProperties.GetPositionInSet(hiddenContextCommand) == -1
                   && AutomationProperties.GetSizeOfSet(hiddenContextCommand) == -1,
                "Ukryte polecenie menu kontekstowego zachowało metadane widocznego zestawu.");

            MenuAccessibility.SetPresentation(contextCommand, "Nagrywaj tę stację w tle");
            Assert(AutomationProperties.GetName(contextCommand) == "Nagrywaj tę stację w tle", "Dynamiczna nazwa menu powtarza skrót.");
            Assert(contextCommand.InputGestureText == "Ctrl+Alt+S", "Dynamiczna prezentacja usunęła skrót.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (failure is not null)
    {
        throw new InvalidOperationException("Test dostępności menu nie powiódł się.", failure);
    }

    Console.WriteLine("OK: pojedyncze oznajmianie skrótów w menu");
}

static void TestEditableFieldReplacement()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            var text = new TextBox { Text = "3000" };
            EditableFieldSelection.SelectAllForKeyboardEntry(text);
            Assert(text.SelectionStart == 0 && text.SelectionLength == text.Text.Length,
                "Wejście klawiaturą nie zaznacza całej dotychczasowej wartości tekstowej.");

            text.IsReadOnly = true;
            text.Select(2, 0);
            EditableFieldSelection.SelectAllForKeyboardEntry(text);
            Assert(text.SelectionStart == 2 && text.SelectionLength == 0,
                "Wspólna reguła niepotrzebnie zmienia zaznaczenie pola tylko do odczytu.");

            using var number = new System.Windows.Forms.NumericUpDown
            {
                Minimum = 1,
                Maximum = 10_080,
                Value = 60
            };
            number.CreateControl();
            EditableFieldSelection.SelectAllForKeyboardEntry(number);
            var numberEditor = number.Controls
                .OfType<System.Windows.Forms.TextBox>()
                .Single();
            Assert(numberEditor.SelectionStart == 0
                   && numberEditor.SelectionLength == numberEditor.Text.Length,
                "Wejście do pola liczbowego nie zaznacza poprzedniej liczby do zastąpienia.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (failure is not null)
        throw new InvalidOperationException("Test zastępowania wartości pola nie powiódł się.", failure);
    Console.WriteLine("OK: wpisywanie po wejściu klawiaturą zastępuje całą poprzednią wartość pola");
}

static void TestSessionSelectionAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        SessionSelectionWindow? window = null;
        try
        {
            var settings = new AppSettings();
            var sessions = new SessionManager(settings);
            sessions.AddOrUpdateTransientSession(
                "local",
                "Pliki lokalne",
                [],
                null,
                1);
            window = new SessionSelectionWindow(sessions);
            var orderChangeCount = 0;
            window.OrderChangedCommitted += (_, _) => orderChangeCount++;
            window.Show();
            window.Dispatcher.Invoke(
                () => { },
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            var list = (ListBox)window.FindName("SessionList");
            var status = (AccessibleStatusTextBlock)window.FindName("SessionOrderStatus");
            Assert(AutomationProperties.GetName(list) == "Sesje"
                   && (AutomationProperties.GetHelpText(list) ?? string.Empty)
                       .Contains("Alt+Strzałka", StringComparison.Ordinal),
                "Lista sesji nie opisuje dostępnego przenoszenia Alt+strzałkami.");
            Assert(list.SelectedItem is SessionSelectionWindow.SessionRow selected
                   && selected.SessionId == sessions.Current.Id,
                "Lista sesji nie wybiera bieżącej sesji przy otwarciu.");

            list.SelectedIndex = 2;
            var movedRow = (SessionSelectionWindow.SessionRow)list.SelectedItem;
            Assert(movedRow.SessionId == "tidal" && window.MoveSelectedSession(1),
                "Alt+strzałka nie może przenieść wybranej sesji w dół.");
            window.Dispatcher.Invoke(
                () => { },
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Assert(window.OrderChanged
                   && orderChangeCount == 1
                   && list.SelectedItem == movedRow
                   && movedRow.Slot == 4
                   && sessions.FindSlot("tidal") == 4
                   && settings.SessionSlots[4] == "tidal",
                "Przeniesienie nie zachowuje fokusu, numeru skrótu lub ustawień sesji.");
            Assert(status.Text == "Przeniesiono TIDAL pod Apple Music. Ctrl+4",
                "Komunikat przeniesienia sesji nie podaje sąsiada i nowego skrótu.");
            var movedContainer = list.ItemContainerGenerator.ContainerFromItem(movedRow) as ListBoxItem;
            Assert(movedContainer is not null
                   && AutomationProperties.GetName(movedContainer) == movedRow.Label
                   && !AutomationProperties.GetName(movedContainer).Contains('{', StringComparison.Ordinal),
                "Po przeniesieniu NVDA nie otrzymuje aktualnej, użytkowej etykiety sesji.");

            list.SelectedIndex = list.Items.Count - 1;
            Assert(!window.MoveSelectedSession(1)
                   && status.Text == "Ta sesja jest już ostatnia"
                   && orderChangeCount == 1,
                "Granica listy sesji zmienia kolejność albo nie ma jasnego komunikatu.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            window?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (failure is not null)
        throw new InvalidOperationException("Test dostępności listy sesji nie powiódł się.", failure);
    Console.WriteLine("OK: przenoszenie sesji Alt+strzałkami na liście Ctrl+Shift+S");
}

static void TestPodcastDescriptionTextOrder()
{
    var details = string.Join(
        Environment.NewLine,
        "Odcinek podcastu",
        "Tytuł: Próba odcinka",
        "Podcast: Próba audycji",
        "Źródło audio: https://cdn.example.test/episode.mp3");
    var result = PodcastDescriptionText.Compose(
        "Pierwsze zdanie opisu.\nDrugi akapit.",
        details);

    Assert(result.StartsWith("Pierwsze zdanie opisu.", StringComparison.Ordinal),
        "Alt+D powinien rozpoczynać pole tekstowe od właściwego opisu.");
    Assert(result.IndexOf("Drugi akapit.", StringComparison.Ordinal)
        < result.IndexOf("Tytuł: Próba odcinka", StringComparison.Ordinal),
        "Dane odcinka nie mogą poprzedzać ani rozdzielać opisu.");
    Assert(result.Contains("Podcast: Próba audycji", StringComparison.Ordinal)
        && result.Contains("Źródło audio: https://cdn.example.test/episode.mp3", StringComparison.Ordinal),
        "Alt+D powinien zachować dane audycji i źródło pod opisem.");
    Assert(!result.Contains("Opis: Pierwsze zdanie", StringComparison.Ordinal),
        "Opis nie powinien być powtórzony w sekcji metadanych.");

    var initialFocusName = PodcastDescriptionText.InitialFocusName(
        "Pierwsze zdanie opisu.\nDrugi akapit.");
    Assert(initialFocusName.StartsWith("Pierwsze zdanie opisu.", StringComparison.Ordinal),
        "Nazwa pierwszego fokusu nie rozpoczyna się od treści opisu.");
    Assert(!initialFocusName.Contains('\n') && !initialFocusName.Contains('\r'),
        "Nazwa pierwszego fokusu powinna być jednym czytelnym komunikatem.");

    var longDescription = string.Join(' ', Enumerable.Repeat("bardzo długi opis", 100));
    Assert(PodcastDescriptionText.InitialFocusName(longDescription).Length <= 501,
        "Nazwa pierwszego fokusu nie ogranicza bardzo długiego opisu.");

    Console.WriteLine("OK: opis podcastu przed metadanymi i przed rolą pola tekstowego");
}

static void TestPodcastDirectorySearchMerge()
{
    var episode = new MediaItem
    {
        Id = "episode-local",
        Title = "Gamma — Polskie Radio, odcinek",
        Kind = MediaItemKind.Episode
    };
    var libraryPodcast = new MediaItem
    {
        Id = "podcast-local",
        Title = "Beta — Polskie Radio w Bibliotece",
        Kind = MediaItemKind.Podcast,
        IsInLibrary = true
    };
    var directoryPodcast = new MediaItem
    {
        Id = "podcast-directory:apple:123",
        Title = "Alfa — Polskie Radio z katalogu",
        Kind = MediaItemKind.Podcast,
        Source = "https://example.test/feed.xml"
    };
    var session = new DemoMediaSession("podcasts", "Podcasty", [episode, libraryPodcast]);
    var localResults = MediaCatalogSearch.Search([session], "Polskie Radio");
    var merged = SearchWindow.MergeSearchResults(
        localResults,
        [new SearchWindow.SearchResult("podcasts", directoryPodcast)],
        [session],
        podcastOnly: true);

    Assert(
        string.Join(',', merged.Select(result => result.Item.Id))
            == "podcast-directory:apple:123,podcast-local,episode-local",
        "Wyniki Podcastów nie pokazują nagłówków z katalogu i Biblioteki przed odcinkami.");
    Assert(session.Items.Count == 2,
        "Tymczasowe wyniki katalogu nie mogą zmieniać wewnętrznej sesji Podcastów.");

    var withoutLocalMatch = SearchWindow.MergeSearchResults(
        [],
        [new SearchWindow.SearchResult("podcasts", directoryPodcast)],
        [session],
        podcastOnly: true);
    Assert(
        string.Join(',', withoutLocalMatch.Select(result => result.Item.Id))
            == "podcast-directory:apple:123",
        "Wynik katalogu zniknął, gdy Biblioteka nie zawiera lokalnego dopasowania.");

    var youtubeChannel = new MediaItem
    {
        Id = "podcast-directory:youtube:TestChannel123",
        Title = "Kanał YouTube",
        Kind = MediaItemKind.Podcast,
        Source = "https://www.youtube.com/channel/TestChannel123/videos"
    };
    var youtubeVideo = new MediaItem
    {
        Id = "internet-media-search:youtube:AbCdEf12345",
        Title = "Materiał YouTube",
        Kind = MediaItemKind.Episode,
        Source = "https://www.youtube.com/watch?v=AbCdEf12345"
    };
    var withYouTube = SearchWindow.MergeSearchResults(
        localResults,
        [
            new SearchWindow.SearchResult("podcasts", youtubeVideo),
            new SearchWindow.SearchResult("podcasts", youtubeChannel),
            new SearchWindow.SearchResult("podcasts", directoryPodcast)
        ],
        [session],
        podcastOnly: true);
    Assert(
        withYouTube[0].Item.Id == youtubeChannel.Id
        && Array.FindIndex(withYouTube.ToArray(), result => result.Item.Id == youtubeVideo.Id)
            < Array.FindIndex(withYouTube.ToArray(), result => result.Item.Id == episode.Id),
        "Kanał YouTube nie trafia na początek, a materiały YouTube przed archiwalne odcinki.");

    Console.WriteLine("OK: katalogi podcastów i kanały YouTube są widoczną częścią wyszukiwania");
}

static string ReadRepositoryFile(string relativePath)
{
    // Testy uruchamiane sa z katalogu wynikowego (bin/...), wiec szukamy pliku
    // wchodzac katalogami do gory, az trafimy na korzen repozytorium.  Ta sama
    // metoda co FindPluginFile w NvdaBridgeSmokeTests - nie zakladamy sztywnej
    // liczby poziomow, bo ta zmienia sie z konfiguracja kompilacji.
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        var candidate = Path.Combine(directory.FullName, relativePath);
        if (File.Exists(candidate)) return File.ReadAllText(candidate);
        directory = directory.Parent;
    }

    throw new FileNotFoundException(
        $"Nie znaleziono pliku repozytorium: {relativePath}");
}

static void TestTrackChangeSilencesPreviousPipeline()
{
    // Zgloszenie Michala 13.09.2026: przy szybkim przechodzeniu po plikach
    // (strzalkami z wtyczki NVDA oraz PageUp/PageDown w oknie) pliki "nachodza
    // troszke na siebie".  Przyczyna: zdjecie poprzedniego strumienia samo nie
    // zatrzymywalo dzwieku - Output.Stop() lecial dopiero w zadaniu w tle, wiec
    // nowy plik startowal, gdy poprzedni jeszcze gral.
    Assert(WindowsMediaOutput.ShouldSilenceImmediately(TimeSpan.Zero),
        "Zmiana pliku nie wycisza poprzedniego strumienia - pliki beda nachodzic na siebie.");
    Assert(WindowsMediaOutput.ShouldSilenceImmediately(TimeSpan.FromMilliseconds(-5)),
        "Ujemne opoznienie zdjecia strumienia musi zachowywac sie jak natychmiastowe.");

    // Lagodne przejscia miedzy utworami (u Michala wylaczone, ale opcja
    // istnieje) gasza poprzedni utwor slyszalnie przez caly czas przejscia.
    // Natychmiastowa cisza zabilaby tam caly efekt, wiec musi byc pominieta.
    Assert(!WindowsMediaOutput.ShouldSilenceImmediately(TimeSpan.FromSeconds(4)),
        "Lagodne przejscie miedzy utworami zostalo uciete natychmiastowa cisza.");

    // Wyciszenie musi stac PRZED wrzuceniem zamkniecia w tlo. Gdyby trafilo do
    // zadania w tle, wrocilby pierwotny blad: nowy plik zaczyna grac, zanim tlo
    // zdazy sie wykonac.
    var source = ReadRepositoryFile(
        Path.Combine("src", "AccessibleMediaController.Windows", "Services", "WindowsMediaOutput.cs"));
    var disposalStart = source.IndexOf("private void QueuePipelineDisposal", StringComparison.Ordinal);
    Assert(disposalStart >= 0, "Nie znaleziono kolejkowania zdjecia strumienia audio.");
    var body = source[disposalStart..];
    var bodyEnd = body.IndexOf("internal static bool ShouldSilenceImmediately", StringComparison.Ordinal);
    Assert(bodyEnd > 0, "Nie znaleziono konca kolejkowania zdjecia strumienia audio.");
    body = body[..bodyEnd];

    var silenceAt = body.IndexOf("Volume = 0f", StringComparison.Ordinal);
    var backgroundAt = body.IndexOf("Task.Run", StringComparison.Ordinal);
    Assert(silenceAt >= 0, "Zdjecie strumienia nie ustawia glosnosci na zero.");
    Assert(backgroundAt >= 0, "Zdjecie strumienia nie zamyka zasobow w tle.");
    Assert(silenceAt < backgroundAt,
        "Wyciszenie poprzedniego pliku wpadlo do tla - nowy plik zdazy zagrac przed cisza.");
    Assert(source.Contains("WaitForPendingPipelineDisposalAsync", StringComparison.Ordinal),
        "Silnik nie udostepnia oczekiwania na faktyczne zwolnienie dekodera przed edycja.");
    Assert(body.Contains("_lastPipelineDisposalTask = disposalTask", StringComparison.Ordinal),
        "Zadanie domykajace dekoder nie jest sledzone, wiec edycja moze ruszyc za wczesnie.");

    Console.WriteLine("OK: zmiana pliku wycisza poprzedni strumien natychmiast");
}

static void TestPodcastNetworkSourcePolicy()
{
    Assert(WindowsMediaOutput.IsSupportedNetworkMediaSource("https://cdn.example.test/episode.mp3"),
        "Bezpieczny adres HTTPS odcinka nie został dopuszczony do odtwarzania.");
    Assert(WindowsMediaOutput.IsSupportedNetworkMediaSource("http://cdn.example.test/episode.m4a"),
        "Adres HTTP odcinka nie został dopuszczony do odtwarzania.");
    Assert(!WindowsMediaOutput.IsSupportedNetworkMediaSource("ftp://example.test/episode.mp3"),
        "Niedozwolony protokół FTP został potraktowany jak odcinek HTTP.");
    Assert(!WindowsMediaOutput.IsSupportedNetworkMediaSource("https://user:secret@example.test/episode.mp3"),
        "Adres z poświadczeniami został dopuszczony do odtwarzania.");
    Assert(!WindowsMediaOutput.IsSupportedNetworkMediaSource(@"D:\Podcasty\odcinek.mp3"),
        "Ścieżka lokalna została błędnie potraktowana jak odcinek HTTP.");

    var decoderSettings = WindowsMediaOutput.CreateNetworkMediaFoundationReaderSettings();
    Assert(decoderSettings.RequestFloatOutput,
        "Sieciowy dekoder podcastu nie zwraca próbek float wymaganych przez regulację prędkości.");
    Assert(decoderSettings.RepositionInRead && decoderSettings.SingleReaderObject,
        "Sieciowy dekoder podcastu nie odkłada przewinięcia do bezpiecznego wątku odczytu.");

    Console.WriteLine("OK: bezpieczna kwalifikacja i format dekodera odcinków HTTP i HTTPS");
}

static void TestLivePodcast(string url)
{
    using var reader = WindowsMediaOutput.OpenReaderForExport(url);
    Assert(reader.WaveFormat.Encoding == WaveFormatEncoding.IeeeFloat
           && reader.WaveFormat.BitsPerSample == 32,
        "Sieciowy odcinek nie został znormalizowany do próbek float.");
    using var tempo = new SoundTouchWaveStream(reader);
    var buffer = new byte[Math.Min(tempo.WaveFormat.AverageBytesPerSecond, 32_768)];
    Assert(tempo.Read(buffer, 0, buffer.Length) > 0,
        "Sieciowy odcinek nie zwrócił dźwięku przez pełny tor regulacji prędkości.");
    Console.WriteLine($"OK: sieciowy odcinek działa przez pełny tor audio ({reader.WaveFormat.SampleRate} Hz)");
}

static void TestAudioOutputDeviceAccessibility()
{
    const string missingDeviceId = "amc-test-device-that-does-not-exist";
    var choices = AudioOutputDeviceCatalog.Enumerate(missingDeviceId);
    Assert(choices.Count >= 2, "Lista urządzeń nie zawiera wyboru domyślnego i niedostępnego urządzenia.");
    Assert(choices[0].Id is null, "Pierwszym wyborem nie jest urządzenie domyślne Windows.");
    Assert(choices[0].Label == "Domyślne urządzenie systemowe", "Domyślne urządzenie nie ma stabilnej nazwy.");
    var unavailable = choices.Single(choice => choice.Id == missingDeviceId);
    Assert(!unavailable.IsAvailable, "Brakujące urządzenie nie zostało oznaczone jako niedostępne.");
    Assert(!AudioOutputDeviceCatalog.IsAvailable(missingDeviceId),
        "Nieistniejące urządzenie zostało uznane za gotowe do wznowienia odtwarzania.");
    Assert(unavailable.ToString() == unavailable.Label, "NVDA może otrzymać techniczny zapis wyboru urządzenia.");
    Assert(!unavailable.Label.Contains(missingDeviceId, StringComparison.Ordinal),
        "Identyfikator urządzenia wyciekł do dostępnej etykiety.");
    Assert(
        AudioOutputDeviceWindow.ShouldCommitSelection(Key.Enter, ModifierKeys.None)
        && AudioOutputDeviceWindow.ShouldCommitSelection(Key.Return, ModifierKeys.None),
        "Enter na urządzeniu nie zatwierdza wyboru za pierwszym razem.");
    Assert(
        !AudioOutputDeviceWindow.ShouldCommitSelection(Key.Space, ModifierKeys.None)
        && !AudioOutputDeviceWindow.ShouldCommitSelection(Key.Enter, ModifierKeys.Control),
        "Inny klawisz albo zmodyfikowany Enter nie może przypadkowo zapisać urządzenia.");
    Console.WriteLine("OK: dostępny i bezpieczny wybór urządzenia audio sesji");
}

static void TestAudioOutputPauseRaceGuard()
{
    var pauseRequested = false;
    using var output = new TestWavePlayer
    {
        OnPlay = () => pauseRequested = true
    };

    AudioOutputPauseGuard.Play(output, () => pauseRequested);
    Assert(output.PlayCount == 1 && output.PauseCount == 1,
        "Pauza wydana podczas uruchamiania zewnętrznego wyjścia audio została pominięta.");

    pauseRequested = false;
    output.OnPlay = null;
    AudioOutputPauseGuard.Play(output, () => pauseRequested);
    Assert(output.PlayCount == 2 && output.PauseCount == 1,
        "Uruchomienie bez żądania pauzy niepotrzebnie zatrzymało wyjście audio.");
    Console.WriteLine("OK: pauza nie ginie podczas uruchamiania wyjścia audio");
}

static void TestPlayerDeparturePlaybackPolicy()
{
    Assert(
        MainWindowNavigationPolicy.FormatFocusedListEntry(
            "Radio 24, wstrzymany",
            suffix: "lista") == "Radio 24, wstrzymany, lista",
        "Powrót Escape nie umieszcza informacji o liście po nazwie i stanie elementu.");
    Assert(
        MainWindowNavigationPolicy.FormatFocusedListEntry(
            "Audycja",
            "Kolejka") == "Kolejka, Audycja",
        "Dotychczasowy prefiks widoku został zmieniony.");
    Assert(
        MainWindowNavigationPolicy.ShouldApplyPlaybackExitPolicy(
            PlayerDepartureReason.ReturnToList),
        "Escape powinien stosować ustawienie wstrzymania po wyjściu z odtwarzacza.");
    Assert(
        !MainWindowNavigationPolicy.ShouldApplyPlaybackExitPolicy(
            PlayerDepartureReason.BrowserNavigation),
        "Przejście do widoku tej samej sesji nie może zatrzymywać jej odtwarzania.");
    Assert(
        !MainWindowNavigationPolicy.ShouldApplyPlaybackExitPolicy(
            PlayerDepartureReason.SessionSwitch),
        "Samo przełączenie sesji nie może zatrzymywać jej niezależnego toru audio.");
    Assert(
        MainWindowNavigationPolicy.IsPodcastLibraryLocation("podcasts", "Podcast:audycja-1")
        && MainWindowNavigationPolicy.IsPodcastLibraryLocation("podcasts", "Biblioteka")
        && !MainWindowNavigationPolicy.IsPodcastLibraryLocation("podcasts", "Kolejka"),
        "Nie rozpoznano poziomów należących do Biblioteki Podcastów.");
    Assert(
        MainWindowNavigationPolicy.ResolvePodcastLibraryReturnView(
            "Podcast:audycja-1",
            ["audycja-1", "audycja-2"]) == "Podcast:audycja-1",
        "Powrót do Biblioteki nie zachował otwartej audycji.");
    Assert(
        MainWindowNavigationPolicy.ResolvePodcastLibraryReturnView(
            "Podcast:usunięta-audycja",
            ["audycja-1"]) == "Biblioteka",
        "Nieistniejąca audycja nie została bezpiecznie zastąpiona nadrzędną Biblioteką.");
    var episode = new MediaItem
    {
        Id = "odcinek-1",
        Title = "Rozmowy po Zachodzie",
        Kind = MediaItemKind.Episode,
        ExternalId = "audycja-1"
    };
    Assert(
        MainWindowNavigationPolicy.ResolveRelatedPodcastId("podcasts", episode) == "audycja-1",
        "Odcinek nie wskazuje podcastu nadrzędnego.");
    Assert(
        MainWindowNavigationPolicy.ResolveRelatedPodcastId("local", episode) is null,
        "Przejście do podcastu wyciekło poza sesję Podcasty.");
    Assert(
        MainWindowNavigationPolicy.ResolveRelatedPodcastId(
            "podcasts",
            new MediaItem { Kind = MediaItemKind.Podcast, ExternalId = "audycja-1" }) is null,
        "Nagłówek podcastu nie powinien udawać odcinka z podcastem nadrzędnym.");
    Console.WriteLine("OK: tylko jawny powrót z odtwarzacza stosuje regułę wstrzymania");
}

static void TestActiveRadioRecordingFocusContext()
{
    Assert(
        MainWindowNavigationPolicy.FormatSessionSwitchFocusContext(
            "2, Radio internetowe",
            "radio",
            2,
            sessionMuted: false,
            "Nagrywane",
            "Multimedia") == "2, Nagrywane",
        "Widok aktywnych nagrań powtarza nazwę sesji Radio internetowe.");
    Assert(
        MainWindowNavigationPolicy.FormatSessionSwitchFocusContext(
            "2, Radio internetowe, wyciszono",
            "radio",
            2,
            sessionMuted: true,
            "Nagrywane",
            "Multimedia") == "2, Nagrywane, wyciszono",
        "Skrócona etykieta aktywnych nagrań zgubiła stan wyciszenia.");
    Assert(
        MainWindowNavigationPolicy.FormatSessionSwitchFocusContext(
            "1, Pliki lokalne",
            "local",
            1,
            sessionMuted: false,
            "Ulubione",
            "Multimedia") == "1, Pliki lokalne, Ulubione",
        "Skrócenie aktywnych nagrań zmieniło inne sesje albo widoki.");
    Console.WriteLine("OK: zwięzły kontekst widoku aktywnych nagrań radia");
}

static void TestSearchNavigation()
{
    Assert(SearchWindow.ReturnsSelectedActionToMainWindow(SearchResultAction.GoToAlbum),
        "Przejście do albumu z wyszukiwania nie może zostać wykonane wewnątrz otwartego dialogu.");
    Assert(SearchWindow.ReturnsSelectedActionToMainWindow(SearchResultAction.GoToArtist),
        "Przejście do wykonawcy z wyszukiwania nie może zostać wykonane wewnątrz otwartego dialogu.");
    Assert(!SearchWindow.ReturnsSelectedActionToMainWindow(SearchResultAction.Library),
        "Zmiana Biblioteki z wyszukiwania powinna pozostać bezpośrednią operacją listy.");
    var podcast = new MediaItem
    {
        Id = "audycja-1",
        Title = "Rozmowa dnia",
        Kind = MediaItemKind.Podcast,
        IsInLibrary = true
    };
    var episode = new MediaItem
    {
        Id = "odcinek-1",
        Title = "Gość poranka",
        Kind = MediaItemKind.Episode,
        ExternalId = podcast.Id,
        IsInLibrary = true
    };

    Assert(
        MainWindowNavigationPolicy.ResolvePodcastSearchLandingView(
            episode,
            [podcast.Id]) == "Podcast:audycja-1",
        "Wynik odcinka nie prowadzi do właściwego podcastu.");
    Assert(
        MainWindowNavigationPolicy.ResolvePodcastSearchLandingView(
            podcast,
            [podcast.Id]) == "Biblioteka",
        "Wynik nagłówka podcastu nie prowadzi do Biblioteki.");
    Assert(
        MainWindowNavigationPolicy.ResolvePodcastSearchLandingView(
            episode,
            []) == "Biblioteka",
        "Odcinek usuniętego podcastu prowadzi do niedostępnego widoku.");
    Assert(
        MainWindowNavigationPolicy.ResolveSafeSessionView(
            "podcasts",
            "Multimedia",
            "Podcast:audycja-1") == "Podcast:audycja-1",
        "Techniczny agregat Podcastów nie został zastąpiony ostatnim miejscem Biblioteki.");

    // Michal ustalil 20.09.2026: otwarcie wyniku wyszukiwania domyslnie NIE dopisuje
    // kanalu do Biblioteki, a mimo to odcinek ma sie otworzyc i miec dokad wrocic.
    // Widok kanalu obecnego w sesji jest wiec poprawnym celem takze bez czlonkostwa.
    var transientEpisode = new MediaItem
    {
        Id = "odcinek-1",
        Title = "Gość poranka",
        Kind = MediaItemKind.Episode,
        ExternalId = podcast.Id,
        // Wynik otwarty z wyszukiwania bez dopisania do Biblioteki.
        IsInLibrary = false
    };
    Assert(
        MainWindowNavigationPolicy.ResolvePodcastSearchLandingView(
            transientEpisode,
            [podcast.Id]) == "Podcast:audycja-1",
        "Otwarty wynik bez zapisu w Bibliotece nie prowadzi do widoku swojego kanału.");
    Assert(
        MainWindowNavigationPolicy.IsPodcastViewStillReachable(
            "audycja-1",
            presentPodcastIds: [podcast.Id]),
        "Widok kanału obecnego w sesji został uznany za nieosiągalny bez Biblioteki.");
    Assert(
        !MainWindowNavigationPolicy.IsPodcastViewStillReachable(
            "audycja-1",
            presentPodcastIds: []),
        "Widok usuniętego z sesji kanału został uznany za osiągalny.");
    Assert(
        MainWindowNavigationPolicy.ResolveSafeSessionView(
            "radio",
            "Multimedia",
            "Biblioteka") == "Biblioteka",
        "Techniczny agregat Radia nie został zastąpiony Biblioteką.");
    Assert(
        MainWindowNavigationPolicy.ResolveRadioSearchLandingView(new MediaItem
        {
            Kind = MediaItemKind.Station,
            IsFavorite = true
        }) == "Ulubione",
        "Ulubiony wynik wyszukiwania Radia nie prowadzi do Ulubionych.");
    Assert(
        MainWindowNavigationPolicy.ResolveRadioSearchLandingView(new MediaItem
        {
            Kind = MediaItemKind.Station,
            IsInLibrary = true
        }) == "Biblioteka",
        "Wynik wyszukiwania Radia z Biblioteki nie prowadzi do Biblioteki.");
    Assert(
        MainWindowNavigationPolicy.ResolveRadioSearchLandingView(new MediaItem
        {
            Kind = MediaItemKind.Station
        }) == "Biblioteka",
        "Niezapisany wynik Radia ujawnił techniczny agregat stacji.");
    Assert(
        MainWindowNavigationPolicy.ResolvePodcastParentView(
            "podcasts",
            "Podcast:audycja-1") == "Biblioteka"
        && MainWindowNavigationPolicy.ResolvePodcastParentView(
            "podcasts",
            "Biblioteka") is null
        && MainWindowNavigationPolicy.ResolvePodcastParentView(
            "radio",
            "Podcast:audycja-1") is null,
        "Escape lub Backspace z odcinków podcastu nie prowadzi jednoznacznie do nadrzędnej Biblioteki.");

    var podcastLabel = MainWindowNavigationPolicy.FormatPodcastSearchResult(
        podcast,
        "Rozmowa dnia, podcast",
        podcast.Title,
        parentPodcastInLibrary: true);
    Assert(
        podcastLabel == "Rozmowa dnia, podcast, w Bibliotece",
        "Wynik obserwowanego podcastu nie podaje stanu Biblioteki.");
    var episodeLabel = MainWindowNavigationPolicy.FormatPodcastSearchResult(
        episode,
        "Gość poranka, odcinek",
        podcast.Title,
        parentPodcastInLibrary: true);
    Assert(
        episodeLabel == "Gość poranka, odcinek, podcast Rozmowa dnia, podcast w Bibliotece",
        "Wynik odcinka nie podaje podcastu nadrzędnego i jego stanu.");
    episode.Artist = "Anna Kobryń";
    Assert(
        MainWindowNavigationPolicy.FormatPodcastAggregateEpisodeLabel(
            episode,
            "Gość poranka, Anna Kobryń, odcinek",
            podcast.Title) == "Gość poranka, Rozmowa dnia, Anna Kobryń, odcinek",
        "Zbiorczy widok odcinków zgubił nazwę podcastu, gdy kanał podał również autora odcinka.");
    episode.Artist = podcast.Title;
    Assert(
        MainWindowNavigationPolicy.FormatPodcastAggregateEpisodeLabel(
            episode,
            "Gość poranka, Rozmowa dnia, odcinek",
            podcast.Title) == "Gość poranka, Rozmowa dnia, odcinek",
        "Zbiorczy widok odcinków powtórzył nazwę podcastu używaną zamiast brakującego autora.");
    episode.Title = "Informacje Radia TOK FM - 11:00 04.09.2026";
    episode.Artist = "TOK FM";
    Assert(
        MainWindowNavigationPolicy.FormatPodcastAggregateEpisodeLabel(
            episode,
            "Informacje Radia TOK FM - 11:00 04.09.2026, TOK FM, 6:23, odcinek",
            "Informacje Radia TOK FM")
        == "Informacje Radia TOK FM - 11:00 04.09.2026, TOK FM, 6:23, odcinek",
        "Zbiorczy widok powtórzył nazwę podcastu już obecną w tytule odcinka.");
    var directoryPodcast = new MediaItem
    {
        Id = "podcast-directory:apple:123",
        Title = "Nowa audycja",
        Kind = MediaItemKind.Podcast
    };
    Assert(
        MainWindowNavigationPolicy.FormatPodcastSearchResult(
            directoryPodcast,
            "Nowa audycja, podcast",
            parentPodcastTitle: null,
            parentPodcastInLibrary: false) == "Nowa audycja, podcast, katalog Apple Podcasts",
        "Wynik katalogu został omyłkowo opisany jako element Biblioteki.");
    var spreakerPodcast = new MediaItem
    {
        Id = "podcast-directory:spreaker:456",
        Title = "Audycja ze Spreaker",
        Kind = MediaItemKind.Podcast
    };
    Assert(
        MainWindowNavigationPolicy.FormatPodcastSearchResult(
            spreakerPodcast,
            "Audycja ze Spreaker, podcast",
            parentPodcastTitle: null,
            parentPodcastInLibrary: false) == "Audycja ze Spreaker, podcast, katalog Spreaker",
        "Wynik Spreaker nie ma jednoznacznej, użytkowej etykiety katalogu.");
    Console.WriteLine("OK: wyniki Podcastów prowadzą do właściwej listy i podają stan Biblioteki");
}

static void TestPlayerListReturnSelection()
{
    var rows = new (string ItemId, string ActionItemId)[]
    {
        ("odcinek-1", "odcinek-1"),
        ("odcinek-2", "odcinek-2"),
        ("odcinek-3", "odcinek-3")
    };
    Assert(
        MainWindowNavigationPolicy.ResolveListSelectionIndex(
            rows,
            "odcinek-2",
            fallbackIndex: 0) == 1,
        "Powrót z odtwarzacza nie odnalazł tego samego odcinka.");

    var inboxAfterPlayedEpisodeDisappeared = new (string ItemId, string ActionItemId)[]
    {
        ("odcinek-1", "odcinek-1"),
        ("odcinek-3", "odcinek-3"),
        ("odcinek-4", "odcinek-4")
    };
    Assert(
        MainWindowNavigationPolicy.ResolveListSelectionIndex(
            inboxAfterPlayedEpisodeDisappeared,
            "odcinek-2",
            fallbackIndex: 1) == 1,
        "Po opuszczeniu skrzynki odtworzony odcinek przenosi fokus na początek listy.");

    var wrappedRows = new (string ItemId, string ActionItemId)[]
    {
        ("zakladka-1", "odcinek-1"),
        ("zakladka-2", "odcinek-2")
    };
    Assert(
        MainWindowNavigationPolicy.ResolveListSelectionIndex(
            wrappedRows,
            "odcinek-2",
            fallbackIndex: 0) == 1,
        "Powrót nie rozpoznaje elementu opakowanego w wierszu widoku tymczasowego.");
    Assert(
        MainWindowNavigationPolicy.ResolveListSelectionIndex(
            [],
            "odcinek-2",
            fallbackIndex: 1) == -1,
        "Pusta lista otrzymała nieprawidłowe zaznaczenie.");
    Console.WriteLine("OK: Escape zachowuje pozycję na liście także po zniknięciu odcinka");
}

static void TestCanonicalMembershipResolution()
{
    var staleListItem = new MediaItem
    {
        Id = "same-id",
        Title = "Nieaktualny wiersz",
        IsInLibrary = false
    };
    var durableItem = new MediaItem
    {
        Id = "same-id",
        Title = "Aktualny rekord",
        IsInLibrary = true
    };
    var resolved = MainWindowMembershipPolicy.ResolveCanonicalItem(
        "same-id",
        [durableItem],
        [staleListItem]);
    Assert(ReferenceEquals(resolved, durableItem),
        "Cofnięcie wybrało nieaktualny wiersz zamiast trwałego rekordu sesji.");

    var sessionOnly = new MediaItem { Id = "service-item", Title = "Element adaptera" };
    Assert(ReferenceEquals(
            MainWindowMembershipPolicy.ResolveCanonicalItem(
                sessionOnly.Id,
                durableItems: null,
                [sessionOnly]),
            sessionOnly),
        "Przyszła usługa bez lokalnego magazynu nie może odnaleźć aktualnego elementu sesji.");
    Console.WriteLine("OK: globalne cofanie wybiera aktualny rekord każdej sesji");
}

static void TestMainWindowFocusRecoveryPolicy()
{
    Assert(
        MainWindowNavigationPolicy.IsMediaListFocusValid(
            listContainsKeyboardFocus: true,
            listHasItems: false,
            aListItemContainsKeyboardFocus: false),
        "pusta lista może prawidłowo zachować fokus na samej kontrolce");
    Assert(
        !MainWindowNavigationPolicy.IsMediaListFocusValid(
            listContainsKeyboardFocus: true,
            listHasItems: true,
            aListItemContainsKeyboardFocus: false),
        "lista z elementami nie może uznać niemego fokusa na samym ListBox za prawidłowy");
    Assert(
        MainWindowNavigationPolicy.IsMediaListFocusValid(
            listContainsKeyboardFocus: true,
            listHasItems: true,
            aListItemContainsKeyboardFocus: true),
        "fokus konkretnego wiersza listy pozostaje prawidłowy");
    Assert(
        MainWindowNavigationPolicy.ShouldRestoreBrowserListFocus(
            playerViewActive: false,
            mediaListFocus: false,
            menuFocus: true),
        "Polecenie listy wybrane z menu powinno wracać do przeglądanej listy.");
    Assert(
        !MainWindowNavigationPolicy.ShouldRestoreBrowserListFocus(
            playerViewActive: true,
            mediaListFocus: false,
            menuFocus: true),
        "Menu odtwarzacza nie może przenosić fokusa do ukrytej listy multimediów.");

    Assert(
        MainWindowNavigationPolicy.CanRefreshPodcastBrowserAfterAsyncOperation(
            "podcasts",
            playerViewActive: false),
        "widoczna lista Podcastów może zostać odświeżona po operacji asynchronicznej");
    Assert(
        !MainWindowNavigationPolicy.CanRefreshPodcastBrowserAfterAsyncOperation(
            "podcasts",
            playerViewActive: true)
        && !MainWindowNavigationPolicy.CanRefreshPodcastBrowserAfterAsyncOperation(
            "local",
            playerViewActive: false),
        "zakończenie odświeżania Podcastów nie może przejąć odtwarzacza ani innej sesji");
    Assert(
        MainWindowNavigationPolicy.CanRefreshLocalBrowserAfterAsyncOperation(
            "local",
            playerViewActive: false)
        && !MainWindowNavigationPolicy.CanRefreshLocalBrowserAfterAsyncOperation(
            "podcasts",
            playerViewActive: false)
        && !MainWindowNavigationPolicy.CanRefreshLocalBrowserAfterAsyncOperation(
            "local",
            playerViewActive: true),
        "zakończenie skanowania folderów może przebudować i kotwiczyć tylko widoczną listę Plików lokalnych");

    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: true,
            ownedWindowActive: false,
            menuFocus: false,
            playerViewActive: true,
            playerFocusValid: false,
            browserFocusValid: false) == MainWindowFocusRecoveryTarget.Player,
        "Odtwarzacz nie odzyskuje fokusa po zniknięciu aktywnego elementu.");
    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: true,
            ownedWindowActive: false,
            menuFocus: false,
            playerViewActive: true,
            playerFocusValid: true,
            browserFocusValid: false,
            nativeFocusValid: false) == MainWindowFocusRecoveryTarget.Player,
        "Natywna kontrolka może ukryć utratę rzeczywistego fokusa odtwarzacza przed WPF.");
    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: true,
            ownedWindowActive: false,
            menuFocus: false,
            playerViewActive: false,
            playerFocusValid: false,
            browserFocusValid: true,
            nativeFocusValid: false) == MainWindowFocusRecoveryTarget.MediaList,
        "Natywna kontrolka może ukryć utratę rzeczywistego fokusa listy przed WPF.");
    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: true,
            ownedWindowActive: false,
            menuFocus: false,
            playerViewActive: false,
            playerFocusValid: false,
            browserFocusValid: false) == MainWindowFocusRecoveryTarget.MediaList,
        "Lista nie odzyskuje fokusa po asynchronicznym odświeżeniu.");
    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: false,
            ownedWindowActive: false,
            menuFocus: false,
            playerViewActive: true,
            playerFocusValid: false,
            browserFocusValid: false) == MainWindowFocusRecoveryTarget.None,
        "Ochrona fokusa przejmuje go podczas Alt+Tab.");
    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: true,
            ownedWindowActive: true,
            menuFocus: false,
            playerViewActive: true,
            playerFocusValid: false,
            browserFocusValid: false) == MainWindowFocusRecoveryTarget.None,
        "Ochrona fokusa przejmuje go z okna dialogowego.");
    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: true,
            ownedWindowActive: false,
            menuFocus: true,
            playerViewActive: true,
            playerFocusValid: false,
            browserFocusValid: false) == MainWindowFocusRecoveryTarget.None,
        "Ochrona fokusa zamyka albo omija otwarte menu.");
    Assert(
        MainWindowNavigationPolicy.ResolveFocusRecoveryTarget(
            windowActive: true,
            ownedWindowActive: false,
            menuFocus: false,
            playerViewActive: true,
            playerFocusValid: true,
            browserFocusValid: false) == MainWindowFocusRecoveryTarget.None,
        "Prawidłowy fokus odtwarzacza jest niepotrzebnie przenoszony.");
    Console.WriteLine("OK: ochrona fokusa odtwarzacza i listy nie przejmuje menu ani innych okien");
}

static void TestPodcastDownloadStartAnnouncement()
{
    Assert(
        MainWindowNavigationPolicy.FormatPodcastDownloadStarted(1) == "Pobieranie odcinka",
        "Pojedyncze pobieranie nie ma natychmiastowego, krótkiego komunikatu.");
    Assert(
        MainWindowNavigationPolicy.FormatPodcastDownloadStarted(4) == "Pobieranie odcinków: 4",
        "Pobieranie wielu odcinków nie podaje ich liczby.");
    Console.WriteLine("OK: natychmiastowy komunikat rozpoczęcia pobierania Podcastów");
}

static void TestAudioClipExporter()
{
    var directory = Path.Combine(Path.GetTempPath(), $"amc-clip-export-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var source = Path.Combine(directory, "source.wav");
    var destination = Path.Combine(directory, "fragment.wav");
    try
    {
        var format = new WaveFormat(8_000, 16, 1);
        using (var writer = new WaveFileWriter(source, format))
        {
            writer.Write(new byte[format.AverageBytesPerSecond * 2]);
        }
        var sourceLength = new FileInfo(source).Length;
        AudioClipExporter.ExportAsync(
                new AudioClipExportRequest(
                    source,
                    destination,
                    TimeSpan.FromMilliseconds(250),
                    TimeSpan.FromMilliseconds(1250),
                    AudioClipExportFormat.Wav),
                progress: null,
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        Assert(File.Exists(destination), "Eksporter nie utworzył nowego pliku WAV.");
        Assert(new FileInfo(source).Length == sourceLength, "Eksporter zmienił plik źródłowy.");
        using var fragment = new WaveFileReader(destination);
        Assert(
            Math.Abs(fragment.TotalTime.TotalSeconds - 1d) < 0.05d,
            $"Nieprawidłowa długość wyeksportowanego fragmentu: {fragment.TotalTime}.");
        Console.WriteLine("OK: niedestrukcyjny eksport dokładnego fragmentu WAV");

        if (AudioClipExporter.IsFfmpegAvailable)
        {
            var copied = Path.Combine(directory, "fragment-bez-konwersji.wav");
            var flac = Path.Combine(directory, "fragment.flac");
            AudioClipExporter.ExportAsync(
                    new AudioClipExportRequest(
                        source,
                        copied,
                        TimeSpan.FromMilliseconds(250),
                        TimeSpan.FromMilliseconds(1250),
                        AudioClipExportFormat.OriginalStream),
                    progress: null,
                    CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            using (var copiedReader = new WaveFileReader(copied))
            {
                Assert(Math.Abs(copiedReader.TotalTime.TotalSeconds - 1d) < 0.05d,
                    "FFmpeg nie zapisał prawidłowego fragmentu bez konwersji.");
            }
            AudioClipExporter.ExportAsync(
                    new AudioClipExportRequest(
                        source,
                        flac,
                        TimeSpan.FromMilliseconds(250),
                        TimeSpan.FromMilliseconds(1250),
                        AudioClipExportFormat.Flac),
                    progress: null,
                    CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            Assert(File.Exists(flac) && new FileInfo(flac).Length > 0,
                "FFmpeg nie zapisał dokładnego fragmentu FLAC.");
            using var flacReader = WindowsMediaOutput.OpenReaderForExport(flac);
            Assert(Math.Abs(flacReader.TotalTime.TotalSeconds - 1d) < 0.08d,
                $"Nieprawidłowa długość fragmentu FLAC: {flacReader.TotalTime}.");
            Console.WriteLine("OK: zweryfikowany FFmpeg zapisuje bez konwersji i do FLAC");
        }
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static void TestAudioClipDoubleCut()
{
    Assert(AudioClipOriginalEditor.IsAvailable, "FFmpeg jest wymagany do próby dwóch cięć.");
    var directory = Path.Combine(Path.GetTempPath(), $"amc-double-cut-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var source = Path.Combine(directory, "recording.wav");
    try
    {
        var format = new WaveFormat(8_000, 16, 1);
        using (var writer = new WaveFileWriter(source, format))
        {
            writer.Write(new byte[format.AverageBytesPerSecond * 3]);
        }
        var mp3WaveSource = Path.Combine(directory, "mp3-reference.wav");
        File.Copy(source, mp3WaveSource);

        foreach (var (start, end, before, after) in new[]
                 {
                     (1d, 2d, 3d, 2d),
                     (0.25d, 0.5d, 2d, 1.75d)
                 })
        {
            var outcome = AudioClipOriginalEditor.RemoveAsync(
                    new AudioClipRemovalRequest(
                        source,
                        TimeSpan.FromSeconds(start),
                        TimeSpan.FromSeconds(end),
                        TimeSpan.FromSeconds(before)),
                    progress: null,
                    CancellationToken.None,
                    keepBackup: false)
                .GetAwaiter().GetResult();
            Assert(File.Exists(source), "Po cięciu nie ma pliku pod pierwotną nazwą.");
            Assert(outcome.BackupPath.Length == 0, "Kopia została zachowana mimo sprawdzonego zapisu.");
            using var reader = new WaveFileReader(source);
            Assert(Math.Abs(reader.TotalTime.TotalSeconds - after) < 0.02d,
                $"Po cięciu oczekiwano {after} s, jest {reader.TotalTime}.");
            Assert(!Directory.EnumerateFiles(directory).Any(path =>
                    Path.GetFileName(path).Contains(".amc-cut-", StringComparison.Ordinal)),
                "Po cięciu pozostała techniczna nazwa wyniku.");
        }
        var ffmpeg = FfmpegRadioWaveProvider.FindExecutable()
            ?? throw new InvalidOperationException("FFmpeg zniknął podczas testu.");
        var mp3 = Path.Combine(directory, "recording.mp3");
        using (var conversion = Process.Start(new ProcessStartInfo
        {
            FileName = ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList =
            {
                "-nostdin", "-hide_banner", "-loglevel", "error", "-y",
                "-i", mp3WaveSource, "-c:a", "libmp3lame", "-b:a", "128k", mp3
            }
        }) ?? throw new InvalidOperationException("Nie uruchomiono kodowania testowego MP3."))
        {
            conversion.WaitForExit();
            Assert(conversion.ExitCode == 0, "Nie przygotowano testowego MP3.");
        }
        TimeSpan previousDuration;
        using (var originalMp3 = WindowsMediaOutput.OpenReaderForExport(mp3))
            previousDuration = originalMp3.TotalTime;
        foreach (var (start, end) in new[] { (1d, 2d), (0.25d, 0.5d) })
        {
            var outcome = AudioClipOriginalEditor.RemoveAsync(
                    new AudioClipRemovalRequest(mp3,
                        TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end), previousDuration),
                    progress: null, CancellationToken.None, keepBackup: false)
                .GetAwaiter().GetResult();
            Assert(File.Exists(mp3), "Po cięciu MP3 nie ma pliku pod pierwotną nazwą.");
            Assert(outcome.BackupPath.Length == 0, "Po cięciu MP3 kopia nie została usunięta.");
            using var reader = WindowsMediaOutput.OpenReaderForExport(mp3);
            Assert(reader.TotalTime < previousDuration,
                "Cięcie MP3 nie skróciło nagrania.");
            previousDuration = reader.TotalTime;
            Assert(!Directory.EnumerateFiles(directory).Any(path =>
                    Path.GetFileName(path).Contains(".amc-cut-", StringComparison.Ordinal)),
                "Po cięciu MP3 pozostała techniczna nazwa wyniku.");
        }
        Console.WriteLine("OK: dwa kolejne cięcia WAV i MP3 zachowały pierwotną nazwę na lokalnym dysku");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static void TestAudioClipOriginalEditor()
{
    var longExpectedDuration = TimeSpan.FromSeconds(6482.476644);
    Assert(
        AudioClipOriginalEditor.DurationMatches(
            longExpectedDuration,
            TimeSpan.FromSeconds(6482.508821)),
        "Rzeczywista oś czasu długiego MP3 powinna przejść kontrolę cięcia.");
    Assert(
        !AudioClipOriginalEditor.DurationMatches(
            longExpectedDuration,
            TimeSpan.FromSeconds(6464.876168)),
        "Wynik obcięty według zaniżonego czasu nagłówka MP3 nie powinien przejść kontroli.");
    var reportedEnd = TimeSpan.FromSeconds(617.232);
    var packetEnd = TimeSpan.FromSeconds(617.257);
    Assert(
        AudioClipOriginalEditor.ResolveEffectiveEnd(reportedEnd, reportedEnd, packetEnd) == packetEnd,
        "Koniec zaznaczony przez End nie obejmuje ostatnich ramek pliku.");
    var manualTailBoundary = TimeSpan.FromSeconds(615.255);
    Assert(
        AudioClipOriginalEditor.ResolveEffectiveEnd(manualTailBoundary, reportedEnd, packetEnd)
            == manualTailBoundary,
        "Ręczna granica w ogonie została błędnie rozciągnięta do końca pliku.");

    if (!AudioClipOriginalEditor.IsAvailable)
    {
        Console.WriteLine("POMINIĘTO: destrukcyjna edycja fragmentu wymaga zainstalowanego FFmpeg");
        return;
    }

    var directory = Path.Combine(Path.GetTempPath(), $"amc-clip-remove-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var source = Path.Combine(directory, "source.wav");
    try
    {
        var format = new WaveFormat(8_000, 16, 1);
        using (var writer = new WaveFileWriter(source, format))
        {
            writer.Write(new byte[format.AverageBytesPerSecond * 3]);
        }
        var originalBytes = File.ReadAllBytes(source);
        var result = AudioClipOriginalEditor.RemoveAsync(
                new AudioClipRemovalRequest(
                    source,
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(2),
                    TimeSpan.FromSeconds(3)),
                progress: null,
                CancellationToken.None,
                keepBackup: true)
            .GetAwaiter()
            .GetResult();

        Assert(File.Exists(source), "Po edycji zabrakło pliku źródłowego.");
        Assert(File.Exists(result.BackupPath), "Edycja nie utworzyła kopii bezpieczeństwa.");
        Assert(
            originalBytes.SequenceEqual(File.ReadAllBytes(result.BackupPath)),
            "Kopia bezpieczeństwa nie jest identyczna z oryginałem.");
        using var edited = new WaveFileReader(source);
        Assert(
            Math.Abs(edited.TotalTime.TotalSeconds - 2d) < 0.08d,
            $"Nieprawidłowa długość pliku po usunięciu fragmentu: {edited.TotalTime}.");
        Assert(
            !Directory.EnumerateFiles(directory).Any(path => Path.GetFileName(path).Contains(".amc-cut-", StringComparison.Ordinal)),
            "Po udanej edycji pozostał plik tymczasowy.");

        // Regresja zgłoszona przez użytkownika: przy usuwaniu dokładnie od
        // 9:00 do końca 12-minutowego nagrania nie wolno dopisać na końcu
        // ostatnich ramek usuwanego fragmentu. Krótsza próbka zachowuje tę
        // samą geometrię 9/12, a różne tony pozwalają sprawdzić treść, nie
        // tylko deklarowaną długość nagłówka.
        var cutToEnd = Path.Combine(directory, "cut-to-end.wav");
        var cutFormat = new WaveFormat(8_000, 16, 1);
        using (var writer = new WaveFileWriter(cutToEnd, cutFormat))
        {
            for (var frame = 0; frame < cutFormat.SampleRate * 12; frame++)
            {
                var seconds = frame / (double)cutFormat.SampleRate;
                var frequency = seconds < 9d ? 440d : 1_800d;
                writer.WriteSample((float)(0.45 * Math.Sin(
                    2d * Math.PI * frequency * frame / cutFormat.SampleRate)));
            }
        }
        var cutToEndResult = AudioClipOriginalEditor.RemoveAsync(
                new AudioClipRemovalRequest(
                    cutToEnd,
                    TimeSpan.FromSeconds(9),
                    TimeSpan.FromSeconds(12),
                    TimeSpan.FromSeconds(12)),
                progress: null,
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        using (var editedToEnd = new WaveFileReader(cutToEnd))
        {
            Assert(
                Math.Abs(editedToEnd.TotalTime.TotalSeconds - 9d) < 0.08d,
                $"Cięcie 9-12 pozostawiło długość {editedToEnd.TotalTime} zamiast 9 sekund.");
            var tailFrames = cutFormat.SampleRate / 2;
            var tailBytes = tailFrames * cutFormat.BlockAlign;
            editedToEnd.Position = Math.Max(0, editedToEnd.Length - tailBytes);
            var tail = new byte[tailBytes];
            var read = editedToEnd.Read(tail, 0, tail.Length);
            var crossings = 0;
            short previous = 0;
            for (var index = 0; index + 1 < read; index += 2)
            {
                var current = BitConverter.ToInt16(tail, index);
                if (index > 0 && ((previous < 0 && current >= 0)
                                  || (previous >= 0 && current < 0)))
                    crossings++;
                previous = current;
            }
            var measuredFrequency = crossings / 2d / (read / 2d / cutFormat.SampleRate);
            Assert(
                Math.Abs(measuredFrequency - 440d) < 30d,
                $"Na końcu po cięciu został ton {measuredFrequency:0} Hz z usuwanego ogona.");
        }
        Assert(cutToEndResult.Duration < TimeSpan.FromSeconds(9.08),
            "Wynik cięcia do końca zgłosił pozostawiony ogon.");

        var ffmpeg = FfmpegRadioWaveProvider.FindExecutable()
            ?? throw new InvalidOperationException("FFmpeg zniknął podczas testu edycji.");
        var mp3 = Path.Combine(directory, "source.mp3");
        var conversion = Process.Start(new ProcessStartInfo
        {
            FileName = ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList =
            {
                "-nostdin", "-hide_banner", "-loglevel", "error", "-y",
                "-i", result.BackupPath, "-c:a", "libmp3lame", "-b:a", "128k", mp3
            }
        }) ?? throw new InvalidOperationException("Nie uruchomiono FFmpeg do testu MP3.");
        conversion.WaitForExit();
        Assert(conversion.ExitCode == 0 && File.Exists(mp3), "Nie przygotowano kontrolnego MP3.");
        var originalMp3 = File.ReadAllBytes(mp3);
        TimeSpan originalMp3Duration;
        using (var originalMp3Reader = WindowsMediaOutput.OpenReaderForExport(mp3))
        {
            originalMp3Duration = originalMp3Reader.TotalTime;
        }
        var mp3CutToEnd = Path.Combine(directory, "source-cut-to-end.mp3");
        File.Copy(mp3, mp3CutToEnd);
        var simulatedShortReportedDuration = originalMp3Duration - TimeSpan.FromMilliseconds(250);
        var mp3CutToEndResult = AudioClipOriginalEditor.RemoveAsync(
                new AudioClipRemovalRequest(
                    mp3CutToEnd,
                    TimeSpan.FromSeconds(1),
                    simulatedShortReportedDuration,
                    simulatedShortReportedDuration),
                progress: null,
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        Assert(
            Math.Abs(mp3CutToEndResult.Duration.TotalSeconds - 1d) < 0.18d,
            $"Cięcie MP3 do końca pozostawiło ogon: {mp3CutToEndResult.Duration}.");
        var mp3Result = AudioClipOriginalEditor.RemoveAsync(
                new AudioClipRemovalRequest(
                    mp3,
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(2),
                    originalMp3Duration),
                progress: null,
                CancellationToken.None,
                keepBackup: true)
            .GetAwaiter()
            .GetResult();
        Assert(originalMp3.SequenceEqual(File.ReadAllBytes(mp3Result.BackupPath)),
            "Kopia bezpieczeństwa MP3 nie jest identyczna z oryginałem.");
        using var editedMp3 = WindowsMediaOutput.OpenReaderForExport(mp3);
        var expectedMp3Duration = originalMp3Duration - TimeSpan.FromSeconds(1);
        // Windows metadata can estimate a short MP3 differently from the
        // decoded packet timeline. The editor verifies and reports the latter.
        Assert(Math.Abs((mp3Result.Duration - expectedMp3Duration).TotalSeconds) < 0.2d,
            $"Nieprawidłowa oś MP3 po usunięciu fragmentu: {mp3Result.Duration}.");
        TestAudioClipCutToEndFormatMatrix(ffmpeg, result.BackupPath, directory);
        Console.WriteLine("OK: usuwanie fragmentu we wszystkich formatach audio podmienia plik dopiero po weryfikacji i nie pozostawia ogona");
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static void TestAudioClipCutToEndFormatMatrix(
    string ffmpeg,
    string waveSource,
    string directory)
{
    // To jest kontrakt całej listy audio LocalAudioFileDiscovery, z wyjątkiem
    // rozszerzeń kontenerów wideo, które interfejs jawnie odrzuca. Każdy plik
    // ma około 3 sekund, odtwarzacz celowo zgłasza koniec o 250 ms za wcześnie,
    // a cięcie usuwa wszystko od 1 sekundy. Powrót błędu z pozostawionym ogonem
    // daje wynik wyraźnie dłuższy niż dopuszczalna granica 1,45 s.
    var formats = new[]
    {
        (Label: "MP2", Extension: ".mp2", Encoder: "mp2", Muxer: "mp2", Extra: Array.Empty<string>()),
        (Label: "WAVE", Extension: ".wave", Encoder: "pcm_s16le", Muxer: "wav", Extra: Array.Empty<string>()),
        (Label: "RF64", Extension: ".rf64", Encoder: "pcm_s16le", Muxer: "wav", Extra: new[] { "-rf64", "always" }),
        (Label: "BWF", Extension: ".bwf", Encoder: "pcm_s16le", Muxer: "wav", Extra: new[] { "-write_bext", "1" }),
        (Label: "M4A", Extension: ".m4a", Encoder: "aac", Muxer: "ipod", Extra: Array.Empty<string>()),
        (Label: "AAC", Extension: ".aac", Encoder: "aac", Muxer: "adts", Extra: Array.Empty<string>()),
        (Label: "ADTS", Extension: ".adts", Encoder: "aac", Muxer: "adts", Extra: Array.Empty<string>()),
        (Label: "FLAC", Extension: ".flac", Encoder: "flac", Muxer: "flac", Extra: Array.Empty<string>()),
        (Label: "WMA", Extension: ".wma", Encoder: "wmav2", Muxer: "asf", Extra: Array.Empty<string>()),
        (Label: "ASF", Extension: ".asf", Encoder: "wmav2", Muxer: "asf", Extra: Array.Empty<string>()),
        (Label: "Ogg Vorbis", Extension: ".ogg", Encoder: "libvorbis", Muxer: "ogg", Extra: Array.Empty<string>()),
        (Label: "OGA Vorbis", Extension: ".oga", Encoder: "libvorbis", Muxer: "ogg", Extra: Array.Empty<string>()),
        (Label: "Opus", Extension: ".opus", Encoder: "libopus", Muxer: "opus", Extra: Array.Empty<string>()),
        (Label: "AIF", Extension: ".aif", Encoder: "pcm_s16be", Muxer: "aiff", Extra: Array.Empty<string>()),
        (Label: "AIFF", Extension: ".aiff", Encoder: "pcm_s16be", Muxer: "aiff", Extra: Array.Empty<string>()),
        (Label: "AIFC", Extension: ".aifc", Encoder: "pcm_s16be", Muxer: "aiff", Extra: Array.Empty<string>()),
        (Label: "Matroska Audio", Extension: ".mka", Encoder: "flac", Muxer: "matroska", Extra: Array.Empty<string>()),
        (Label: "AC-3", Extension: ".ac3", Encoder: "ac3", Muxer: "ac3", Extra: Array.Empty<string>()),
        (Label: "E-AC-3", Extension: ".eac3", Encoder: "eac3", Muxer: "eac3", Extra: Array.Empty<string>()),
        (Label: "EC3", Extension: ".ec3", Encoder: "eac3", Muxer: "eac3", Extra: Array.Empty<string>()),
        (Label: "AMR", Extension: ".amr", Encoder: "libopencore_amrnb", Muxer: "amr", Extra: new[] { "-ar", "8000", "-ac", "1" })
    };

    foreach (var format in formats)
    {
        var path = Path.Combine(directory, "cut-to-end-" + format.Label.Replace(' ', '-') + format.Extension);
        var start = new ProcessStartInfo
        {
            FileName = ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "-nostdin", "-hide_banner", "-loglevel", "error", "-y",
                     "-i", waveSource, "-map", "0:a:0", "-c:a", format.Encoder
                 })
            start.ArgumentList.Add(argument);
        foreach (var argument in format.Extra) start.ArgumentList.Add(argument);
        start.ArgumentList.Add("-f");
        start.ArgumentList.Add(format.Muxer);
        start.ArgumentList.Add(path);
        using (var conversion = Process.Start(start)
            ?? throw new InvalidOperationException($"Nie uruchomiono FFmpeg do testu {format.Label}."))
        {
            var errorTask = conversion.StandardError.ReadToEndAsync();
            conversion.WaitForExit();
            var error = errorTask.GetAwaiter().GetResult();
            Assert(
                conversion.ExitCode == 0 && File.Exists(path),
                $"Nie przygotowano kontrolnego pliku {format.Label}: {error}");
        }

        AudioClipRemovalResult edited;
        try
        {
            edited = AudioClipOriginalEditor.RemoveAsync(
                    new AudioClipRemovalRequest(
                        path,
                        TimeSpan.FromSeconds(1),
                        TimeSpan.FromSeconds(2.75),
                        TimeSpan.FromSeconds(2.75)),
                    progress: null,
                    CancellationToken.None)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"Cięcie kontrolnego pliku {format.Label} nie powiodło się.",
                exception);
        }
        Assert(
            edited.Duration >= TimeSpan.FromSeconds(0.75)
                && edited.Duration <= TimeSpan.FromSeconds(1.45),
            $"Cięcie {format.Label} do końca pozostawiło ogon albo usunęło za dużo: {edited.Duration}.");
        Assert(
            !Directory.EnumerateFiles(directory).Any(candidate =>
                Path.GetFileName(candidate).Contains(".amc-cut-", StringComparison.Ordinal)),
            $"Po cięciu {format.Label} pozostał plik tymczasowy.");
    }
}

static void TestAudioClipExportAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            var window = new AudioClipExportWindow(
                @"C:\Nagrania\audycja.mp3",
                "Audycja",
                TimeSpan.FromSeconds(15),
                TimeSpan.FromSeconds(45));
            var choices = window.FormatCombo.Items.OfType<ComboBoxItem>().ToArray();
            Assert(choices.Length >= 1, "Okno eksportu nie zawiera sposobów zapisu.");
            foreach (var choice in choices)
            {
                var name = AutomationProperties.GetName(choice);
                Assert(!string.IsNullOrWhiteSpace(name), "Sposób zapisu nie ma jawnej nazwy dla NVDA.");
                Assert(!name.Contains('{') && !name.Contains("AudioClipExportFormat", StringComparison.Ordinal),
                    "Techniczna reprezentacja sposobu zapisu wyciekła do nazwy dostępnościowej.");
            }
            Assert(window.FormatCombo.SelectedItem is ComboBoxItem,
                "Okno eksportu nie wybiera bezpiecznego sposobu zapisu przy otwarciu.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (failure is not null)
        throw new InvalidOperationException("Test dostępności okna eksportu fragmentu nie powiódł się.", failure);
    Console.WriteLine("OK: jawne etykiety NVDA sposobów zapisu fragmentu");
}

static void TestChapterWindowAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            var first = new BookmarkEntry
            {
                Id = "chapter-1",
                SessionId = "podcasts",
                SessionName = "Podcasty",
                ItemId = "episode-1",
                ItemTitle = "Odcinek",
                Name = "Wprowadzenie",
                PositionTicks = TimeSpan.FromMinutes(1).Ticks,
                Purpose = BookmarkPurpose.Chapter
            };
            var second = new BookmarkEntry
            {
                Id = "chapter-2",
                SessionId = "podcasts",
                SessionName = "Podcasty",
                ItemId = "episode-1",
                ItemTitle = "Odcinek",
                Name = "Rozmowa",
                PositionTicks = TimeSpan.FromMinutes(5).Ticks,
                Purpose = BookmarkPurpose.Chapter
            };
            var chapters = new[]
            {
                new ChapterSegment(first, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)),
                new ChapterSegment(second, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10))
            };
            var window = new ChapterListWindow("Odcinek", chapters, TimeSpan.FromMinutes(6));
            window.Show();
            window.UpdateLayout();
            Assert(window.ChapterList.SelectedIndex == 1,
                "Lista rozdziałów nie zaznacza rozdziału zawierającego bieżącą pozycję.");
            var firstContainer = (ListBoxItem?)window.ChapterList.ItemContainerGenerator.ContainerFromIndex(0);
            var secondContainer = (ListBoxItem?)window.ChapterList.ItemContainerGenerator.ContainerFromIndex(1);
            Assert(firstContainer is not null
                   && AutomationProperties.GetName(firstContainer)
                       == ((ChapterListRow)window.ChapterList.Items[0]).AccessibleLabel,
                "Niewybrany rozdział otrzymał zbędny prefiks stanu.");
            Assert(secondContainer is not null
                   && !AutomationProperties.GetName(secondContainer).StartsWith("Niewybrany", StringComparison.Ordinal)
                   && window.SelectedChapters.Count == 0,
                "Lista nie może sama wybierać początkowego rozdziału do odtwarzania.");
            window.ChapterList.SelectedIndex = 0;
            Assert(window.SelectedChapters.Count == 0
                   && !AutomationProperties.GetName(firstContainer).StartsWith("Niewybrany", StringComparison.Ordinal),
                "Sama nawigacja listy nie może zmieniać wyboru rozdziałów do odtwarzania.");
            Assert(window.ChooseFocusedChapterWhenNone()
                   && window.SelectedChapters.Count == 1
                   && window.SelectedChapters[0].Entry.Id == first.Id
                   && AutomationProperties.GetName(firstContainer).StartsWith("Wybrany,", StringComparison.Ordinal),
                "Enter bez jawnego wyboru nie wskazuje rozdziału znajdującego się pod fokusem.");
            window.ChapterList.SelectedIndex = 1;
            Assert(window.ToggleSelectionAt(1) && window.SelectedChapters.Count == 2,
                "Ctrl+Spacja nie może dołączyć nieciągłego rozdziału do wyboru.");
            Assert(AutomationProperties.GetName(secondContainer).StartsWith("Wybrany,", StringComparison.Ordinal),
                "Etykieta rozdziału nie odświeżyła stanu po zaznaczeniu.");
            Assert(window.ToggleSelectionAt(0) && window.SelectedChapters.Count == 1
                   && window.SelectedChapters[0].Entry.Id == second.Id,
                "Ctrl+Spacja nie może niezależnie odznaczyć bieżącego rozdziału.");
            Assert(AutomationProperties.GetName(firstContainer) == ((ChapterListRow)window.ChapterList.Items[0]).AccessibleLabel,
                "Etykieta rozdziału nie odświeżyła stanu po odznaczeniu.");
            var status = (AccessibleStatusTextBlock)window.FindName("SelectionStatusText");
            Assert(status.Text.StartsWith("Odznaczono:", StringComparison.Ordinal),
                "Zmiana wyboru nie ma jawnego komunikatu dostępnościowego.");
            Assert(window.AddRangeToSelection(0, 1) && window.SelectedChapters.Count == 2,
                "Shift+strzałki nie mogą dodać spójnego zakresu do wyboru.");
            Assert(status.Text.StartsWith("Wybrano zakres.", StringComparison.Ordinal),
                "Zaznaczenie zakresu nie ma jawnego komunikatu dostępnościowego.");
            Assert(AutomationProperties.GetName(window.ChapterList) == "Rozdziały: Odcinek",
                "Lista rozdziałów nie ma jednoznacznej nazwy dla NVDA.");
            foreach (var row in window.ChapterList.Items.OfType<ChapterListRow>())
            {
                Assert(!string.IsNullOrWhiteSpace(row.AccessibleLabel), "Rozdział nie ma jawnej etykiety.");
                Assert(row.IsChosen
                           ? row.SelectionAccessibleLabel.StartsWith("Wybrany,", StringComparison.Ordinal)
                           : row.SelectionAccessibleLabel == row.AccessibleLabel,
                    "Rozdział nie ma jawnej etykiety funkcjonalnego stanu wyboru.");
                Assert(!row.AccessibleLabel.Contains('{')
                       && !row.AccessibleLabel.Contains(nameof(ChapterSegment), StringComparison.Ordinal),
                    "Techniczna reprezentacja rozdziału wyciekła do etykiety listy.");
            }
            window.Close();

            var reopened = new ChapterListWindow(
                "Odcinek",
                chapters,
                TimeSpan.FromMinutes(6),
                [first.Id]);
            Assert(reopened.SelectedChapters.Count == 1
                   && reopened.SelectedChapters[0].Entry.Id == first.Id,
                "Ponowne otwarcie listy nie odtwarza wyboru aktywnego zestawu rozdziałów.");
            var reopenedFirst = (ChapterListRow)reopened.ChapterList.Items[0];
            var reopenedSecond = (ChapterListRow)reopened.ChapterList.Items[1];
            Assert(reopenedFirst.SelectionAccessibleLabel.StartsWith("Wybrany,", StringComparison.Ordinal)
                   && reopenedSecond.SelectionAccessibleLabel == reopenedSecond.AccessibleLabel,
                "Odtworzony wybór rozdziałów nie ma prawidłowych etykiet dostępnościowych.");
            reopened.Close();

            Assert(!MainWindow.CommandInterruptsChapterPlayback(CommandIds.SeekBackward10)
                   && MainWindow.IsChapterPlanPreservingSeekCommand(CommandIds.SeekBackward10)
                   && !MainWindow.CommandInterruptsChapterPlayback(CommandIds.SeekToTime)
                   && MainWindow.IsChapterPlanPreservingSeekCommand(CommandIds.SeekToTime)
                   && !MainWindow.CommandInterruptsChapterPlayback(CommandIds.SeekPercent(50))
                   && MainWindow.IsChapterPlanPreservingSeekCommand(CommandIds.SeekPercent(50)),
                "Przewijanie nie zachowuje aktywnego zestawu rozdziałów.");
            Assert(!MainWindow.CommandInterruptsChapterPlayback(CommandIds.PreviousChapter)
                   && !MainWindow.CommandInterruptsChapterPlayback(CommandIds.NextChapter)
                   && MainWindow.CommandInterruptsChapterPlayback(CommandIds.Next),
                "Nawigacja po rozdziałach albo zmiana materiału ma nieprawidłową politykę aktywnego zestawu.");

            var nameWindow = new ChapterNameWindow("Odcinek", TimeSpan.FromMinutes(3));
            Assert(AutomationProperties.GetName(nameWindow.NameBox) == "Nazwa rozdziału",
                "Pole nazwy rozdziału nie ma jawnej nazwy dostępnościowej.");
            nameWindow.Close();
        }
        catch (Exception exception)
        {
            failure = exception;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (failure is not null)
        throw new InvalidOperationException("Test dostępności okien rozdziałów nie powiódł się.", failure);
    Console.WriteLine("OK: fokus i wybór rozdziałów są rozdzielone oraz mają czytelne etykiety");
}

static void TestEmbeddedMediaChapters()
{
    const string ffprobeJson = """
        { "chapters": [
          { "id": 1, "start_time": "0.000000", "end_time": "60.000000", "tags": { "title": "Wstęp" } },
          { "id": 2, "start_time": "60.000000", "end_time": "180.000000", "tags": { "title": "Temat" } }
        ] }
        """;
    var chapters = EmbeddedMediaChapterReader.Parse(ffprobeJson);
    Assert(chapters.Count == 2, "FFprobe: nie odczytano rozdziałów ID3/MP4.");
    Assert(chapters[0].Name == "Wstęp" && chapters[1].Start == TimeSpan.FromMinutes(1),
        "FFprobe: nie zachowano nazwy albo czasu osadzonego rozdziału.");
    Console.WriteLine("OK: rozdziały osadzone ID3 i MP4 mają wspólny model AMC");
}

static void TestFfmpegComponentSecurity()
{
    var oldName = "ffmpeg-n9.0-latest-win64-lgpl-shared-9.0.zip";
    var newName = "ffmpeg-n9.1-latest-win64-lgpl-shared-9.1.zip";
    var expected = new string('a', 64);
    var checksums = $"{new string('b', 64)} *{oldName}\n{expected} *{newName}\n"
        + $"{new string('c', 64)} *ffmpeg-n9.2-latest-win64-gpl-shared-9.2.zip\n"
        + $"{new string('d', 64)} *ffmpeg-n9.3-latest-winarm64-lgpl-shared-9.3.zip\n";
    var selected = FfmpegComponentManager.SelectNewestStableAsset(checksums);
    Assert(selected?.Name == newName && selected.Sha256 == expected,
        "Aktualizator FFmpeg nie wybiera najnowszego wariantu win64 LGPL shared i jego sumy.");
    Assert(FfmpegComponentManager.SelectNewestStableAsset($"1234  {newName}") is null,
        "Aktualizator FFmpeg przyjmuje nieprawidłową sumę SHA-256.");
    Assert(FfmpegComponentManager.SelectNewestStableAsset(
        $"{expected} *ffmpeg-n9.1-latest-win64-lgpl-shared-9.2.zip") is null,
        "Aktualizator FFmpeg przyjmuje niespójną nazwę wersji.");
    var archiveUri = FfmpegComponentManager.ArchiveUriFor(selected!.Name);
    Assert(archiveUri.Scheme == Uri.UriSchemeHttps
        && archiveUri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
        && archiveUri.AbsolutePath.EndsWith(newName, StringComparison.Ordinal),
        "Pakiet FFmpeg nie pochodzi z przypiętego źródła HTTPS GitHub BtbN.");

    var root = Path.Combine(Path.GetTempPath(), $"amc-ffmpeg-security-{Guid.NewGuid():N}");
    Assert(
        FfmpegComponentManager.IsSafeArchiveDestination(root, Path.Combine(root, "package", "bin", "ffmpeg.exe")),
        "Aktualizator odrzuca bezpieczną ścieżkę wewnątrz pakietu.");
    Assert(
        !FfmpegComponentManager.IsSafeArchiveDestination(root, Path.Combine(root, "..", "outside.exe")),
        "Aktualizator nie blokuje wyjścia archiwum poza katalog tymczasowy.");
    Console.WriteLine("OK: suma SHA-256, przypięte źródło i ochrona rozpakowywania FFmpeg");
}

static void TestYtDlpComponentSecurity()
{
    var expected = new string('c', 64);
    var checksums = $"{new string('d', 64)}  yt-dlp.tar.gz\n{expected} *{YtDlpComponentManager.AssetName}\n";
    Assert(
        YtDlpComponentManager.ParseChecksum(checksums, YtDlpComponentManager.AssetName) == expected,
        "Aktualizator yt-dlp nie wybiera sumy przypisanej do programu Windows.");
    Assert(
        YtDlpComponentManager.ParseChecksum("1234  yt-dlp.exe", YtDlpComponentManager.AssetName) is null,
        "Aktualizator yt-dlp przyjmuje nieprawidłową sumę SHA-256.");
    Assert(
        YtDlpComponentManager.ExecutableUri.Scheme == Uri.UriSchemeHttps
        && YtDlpComponentManager.ExecutableUri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase),
        "Aktualizator yt-dlp nie korzysta z oficjalnego źródła HTTPS w GitHub.");
    Console.WriteLine("OK: suma SHA-256 i oficjalne źródło aktualizacji yt-dlp");
}

static void TestYouTubeSourceResolver()
{
    Assert(
        YouTubeSourceResolver.IsYouTubeUrl("https://www.youtube.com/watch?v=test")
        && YouTubeSourceResolver.IsYouTubeUrl("https://youtu.be/test")
        && YouTubeSourceResolver.IsYouTubeUrl("https://music.youtube.com/watch?v=test"),
        "Resolver nie rozpoznaje prawidłowego adresu YouTube.");
    Assert(
        !YouTubeSourceResolver.IsYouTubeUrl("https://youtube.com.example.org/watch?v=test")
        && !YouTubeSourceResolver.IsYouTubeUrl("https://example.org/?next=https://youtube.com/watch?v=test"),
        "Resolver uznaje podobną, obcą domenę za YouTube.");
    Assert(
        YouTubeSourceResolver.IsEndedLiveStreamError(
            "ERROR: This live stream recording is not available."),
        "Resolver nie rozpoznaje wygaslej transmisji, wiec harmonogram nie przejdzie do biezacego live kanalu.");
    Assert(
        YouTubeSourceResolver.TryBuildChannelLiveUrl("UCqajcrgA6-2ukdAl-ICqTKw\r\n")
        == "https://www.youtube.com/channel/UCqajcrgA6-2ukdAl-ICqTKw/live",
        "Resolver nie buduje stalego adresu live z bezpiecznego identyfikatora kanalu.");
    Assert(
        YouTubeSourceResolver.TryBuildChannelLiveUrl("UC../niebezpieczny") is null
        && YouTubeSourceResolver.TryBuildChannelLiveUrl("NA") is null,
        "Resolver przyjmuje nieprawidlowy identyfikator kanalu YouTube.");

    const string liveJson = """
        {
          "title": "Publiczna transmisja testowa",
          "is_live": true,
          "live_status": "is_live",
          "requested_downloads": [
            {
              "url": "https://manifest.googlevideo.com/api/manifest/hls_playlist/test",
              "protocol": "m3u8_native",
              "ext": "m4a",
              "acodec": "mp4a.40.2",
              "vcodec": "none",
              "abr": 128.4
            }
          ]
        }
        """;
    var resolved = YouTubeSourceResolver.ParseResult(
        "https://www.youtube.com/watch?v=test",
        liveJson,
        requireLive: true);
    Assert(
        resolved.IsLive
        && resolved.IsHls
        && resolved.Title == "Publiczna transmisja testowa"
        && resolved.BitrateKbps == 128
        && resolved.Codec == "mp4a.40.2",
        "Resolver nie zachowuje metadanych publicznej transmisji YouTube.");

    const string recordedJson = """
        {
          "title": "Zwykły film",
          "channel": "Kanał testowy",
          "duration": 3723.5,
          "is_live": false,
          "live_status": "was_live",
          "url": "https://example.googlevideo.com/audio",
          "acodec": "opus",
          "vcodec": "none"
        }
        """;
    var recorded = YouTubeSourceResolver.ParseResult(
        "https://www.youtube.com/watch?v=recorded",
        recordedJson,
        requireLive: false);
    Assert(
        !recorded.IsLive
        && recorded.Title == "Zwykły film"
        && recorded.Channel == "Kanał testowy"
        && Math.Abs(recorded.Duration.TotalSeconds - 3723.5) < 0.01,
        "Resolver nie zachowuje metadanych zwykłego publicznego materiału YouTube.");
    try
    {
        _ = YouTubeSourceResolver.ParseResult(
            "https://www.youtube.com/watch?v=recorded",
            recordedJson,
            requireLive: true);
        throw new InvalidOperationException("Resolver dopuścił zwykły film w module Radia.");
    }
    catch (InvalidDataException exception)
    {
        Assert(
            exception.Message.Contains("nie jest obecnie transmisją na żywo", StringComparison.Ordinal),
            "Resolver odrzuca zwykły film bez czytelnego wyjaśnienia.");
    }
    Console.WriteLine("OK: bezpieczne rozpoznawanie publicznych transmisji YouTube");
}

static void TestYouTubeSearchResults()
{
    const string json = """
    {
      "_type": "playlist",
      "entries": [
        {
          "id": "AbCdEf12345",
          "title": "  Przykładowy   materiał  ",
          "channel": "Kanał testowy",
          "channel_id": "TestChannel123",
          "channel_url": "https://www.youtube.com/channel/TestChannel123",
          "duration": 125.5,
          "live_status": "not_live"
        },
        {
          "id": "LiveId_9876",
          "title": "Transmisja testowa",
          "uploader": "Nadawca",
          "channel_id": "TestChannel123",
          "channel_url": "https://www.youtube.com/channel/TestChannel123",
          "is_live": true
        },
        {
          "id": "../niebezpieczny",
          "title": "Nieprawidłowy"
        },
        {
          "id": "AbCdEf12345",
          "title": "Duplikat"
        }
      ]
    }
    """;
    var results = YouTubeSearchClient.ParseResults(json);
    Assert(results.Count == 3, "Wyszukiwanie YouTube nie odrzuca duplikatów albo nie zachowuje kanału.");
    var channel = results[0];
    Assert(
        YouTubeSearchClient.IsChannelSearchResult(channel)
        && channel.Title == "Kanał testowy"
        && channel.Kind == MediaItemKind.Podcast
        && channel.Source == "https://www.youtube.com/channel/TestChannel123/videos"
        && channel.PublicUri == "https://www.youtube.com/channel/TestChannel123"
        && channel.ExternalId == "youtube:TestChannel123"
        && !channel.IsInLibrary,
        "Kanał pochodzący z wyszukiwania YouTube nie ma stabilnej tożsamości albo adresu.");
    var first = results[1];
    Assert(
        YouTubeSearchClient.IsSearchResult(first)
        && first.Title == "Przykładowy materiał"
        && first.Artist == "Kanał testowy"
        && first.Kind == MediaItemKind.Episode
        && first.Duration == TimeSpan.FromSeconds(125.5)
        && first.PublicUri == "https://www.youtube.com/watch?v=AbCdEf12345"
        && first.Source == first.PublicUri
        && first.ExternalId == "internet-media:public"
        && !first.IsInLibrary,
        "Wynik YouTube nie ma stabilnego adresu albo czytelnych metadanych.");
    Assert(
        YouTubeSearchClient.IsLiveSearchResult(results[2]),
        "Transmisja YouTube nie została odróżniona od zakończonego materiału.");
    Console.WriteLine("OK: ograniczone wyszukiwanie publicznego YouTube");
}

static void TestLiveYouTubeSearch(string query)
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(60));
    var results = new YouTubeSearchClient()
        .SearchAsync(query, cancellation.Token)
        .GetAwaiter()
        .GetResult();
    Assert(results.Count > 0, "YouTube nie zwrócił żadnego wyniku na żywo.");
    Assert(
        results.All(item => YouTubeSourceResolver.IsYouTubeUrl(item.PublicUri)
            && (YouTubeSearchClient.IsChannelSearchResult(item) && item.Kind == MediaItemKind.Podcast
                || YouTubeSearchClient.IsSearchResult(item) && item.Kind == MediaItemKind.Episode)),
        "Wyniki wyszukiwania YouTube na żywo mają nieprawidłową tożsamość albo adres.");
    Assert(results.Any(YouTubeSearchClient.IsChannelSearchResult),
        "Wyszukiwanie YouTube na żywo nie zwróciło kanału powiązanego z wynikami.");
    Console.WriteLine($"OK: wyszukiwanie YouTube na żywo — wyniki: {results.Count}");
}

static void TestYouTubeCollectionResults()
{
    var publicRows = YouTubePublicBroadcastClient.ParseResult("""
        {"entries":[
          {"id":"live1234567","live_status":"is_live","timestamp":null},
          {"id":"soon1234567","live_status":"is_upcoming","release_timestamp":null},
          {"id":"text1234567","live_status":"is_upcoming","release_timestamp":"unknown"},
          {"id":"done1234567","live_status":"was_live","timestamp":1750000000}
        ]}
        """);
    Assert(publicRows.Count == 3
        && publicRows.All(row => row.ScheduledStartUtc is null && row.ActualStartUtc is null),
        "Brak lub nieprawidłowy termin nie może odrzucić publicznej transmisji; archiwum nie wchodzi do live/upcoming.");
    Assert(
        YouTubeCollectionClient.CollectionDateExtractorArguments
            == "youtubetab:approximate_date"
        && YouTubeCollectionClient.CollectionLanguageExtractorArguments
            == "youtube:lang=pl",
        "Kolekcja YouTube nie przekazuje polskiego języka do właściwego ekstraktora.");
    const string wieniawskiAddress = "https://www.youtube.com/@WieniawskiSociety";
    const string normalizedWieniawskiAddress =
        "https://www.youtube.com/%40WieniawskiSociety/videos";
    Assert(
        YouTubeCollectionClient.TryNormalizeCollectionAddress(
            new Uri(wieniawskiAddress),
            out var firstWieniawskiNormalization,
            out var firstWieniawskiKind)
        && firstWieniawskiKind == PodcastSourceKind.YouTubeChannel
        && firstWieniawskiNormalization.AbsoluteUri == normalizedWieniawskiAddress,
        "Kanał Wieniawski Society z uchwytem @ nie ma stabilnego adresu filmów.");
    Assert(
        YouTubeCollectionClient.TryNormalizeCollectionAddress(
            firstWieniawskiNormalization,
            out var secondWieniawskiNormalization,
            out var secondWieniawskiKind)
        && secondWieniawskiKind == PodcastSourceKind.YouTubeChannel
        && secondWieniawskiNormalization.AbsoluteUri == normalizedWieniawskiAddress,
        "Ponowne sprawdzenie adresu z %40 odrzuca prawidłowy kanał przed uruchomieniem yt-dlp.");
    Assert(
        YouTubeCollectionClient.TryNormalizeCollectionAddress(
            new Uri("https://www.youtube.com/@TyfloPodcast"),
            out var channelAddress,
            out var channelKind)
        && channelKind == PodcastSourceKind.YouTubeChannel
        && channelAddress.AbsoluteUri == "https://www.youtube.com/%40TyfloPodcast/videos",
        "Publiczny kanał YouTube nie jest normalizowany do listy filmów.");
    Assert(
        YouTubeCollectionClient.TryBuildChannelFallbackAddress(
            channelAddress,
            PodcastSourceKind.YouTubeChannel,
            "ERROR: This channel does not have a videos tab",
            out var channelFallback)
        && channelFallback.AbsoluteUri == "https://www.youtube.com/%40TyfloPodcast/",
        "Kanał bez zakładki Filmy nie wraca bezpiecznie do publicznej strony kanału.");
    Assert(
        !YouTubeCollectionClient.TryBuildChannelFallbackAddress(
            channelAddress,
            PodcastSourceKind.YouTubeChannel,
            "ERROR: chwilowy błąd sieci",
            out _),
        "Ogólny błąd YouTube uruchomił nieuzasadnione obejście adresu kanału.");
    Assert(
        YouTubeCollectionClient.TryBuildChannelStreamsAddress(
            channelAddress,
            PodcastSourceKind.YouTubeChannel,
            out var streamsAddress)
        && streamsAddress.AbsoluteUri == "https://www.youtube.com/%40TyfloPodcast/streams",
        "Kanał YouTube nie ma stabilnego adresu zakończonych transmisji.");
    Assert(
        YouTubeCollectionClient.TryNormalizeCollectionAddress(
            new Uri("https://www.youtube.com/watch?v=AbCdEf12345&list=PL_test-123"),
            out var playlistAddress,
            out var playlistKind)
        && playlistKind == PodcastSourceKind.YouTubePlaylist
        && playlistAddress.AbsoluteUri == "https://www.youtube.com/playlist?list=PL_test-123",
        "Publiczna playlista YouTube nie ma stabilnego adresu.");
    Assert(
        !YouTubeCollectionClient.TryBuildChannelFallbackAddress(
            playlistAddress,
            PodcastSourceKind.YouTubePlaylist,
            "ERROR: This channel does not have a videos tab",
            out _),
        "Obejście kanału zostało błędnie zastosowane do playlisty.");
    Assert(
        !YouTubeCollectionClient.TryBuildChannelStreamsAddress(
            playlistAddress,
            PodcastSourceKind.YouTubePlaylist,
            out _),
        "Karta transmisji kanału została błędnie zastosowana do playlisty.");
    Assert(
        !YouTubeCollectionClient.TryNormalizeCollectionAddress(
            new Uri("https://www.youtube.com/watch?v=AbCdEf12345"),
            out _,
            out _),
        "Pojedynczy film został błędnie rozpoznany jako kolekcja YouTube.");

    const string json = """
    {
      "_type": "playlist",
      "id": "UCTDeBXfyjT_O5xjF_H14V3A",
      "title": "TyfloPodcast - Videos",
      "channel": "TyfloPodcast",
      "description": "Opis kanału.\nDrugi akapit.",
      "channel_url": "https://www.youtube.com/channel/UCTDeBXfyjT_O5xjF_H14V3A",
      "entries": [
        {
          "id": "AbCdEf12345",
          "title": " Pierwszy   materiał ",
          "description": "Opis materiału.\nDalsza część.",
          "duration": 125,
          "timestamp": 1788739200,
          "url": "https://www.youtube.com/watch?v=AbCdEf12345"
        },
        {
          "id": "LiveId_9876",
          "title": "Drugi materiał",
          "duration": 60,
          "url": "https://www.youtube.com/watch?v=LiveId_9876"
        },
        { "id": "../bad", "title": "Odrzucony" },
        { "id": "AbCdEf12345", "title": "Duplikat" }
      ]
    }
    """;
    var collection = YouTubeCollectionClient.ParseResult(
        channelAddress,
        PodcastSourceKind.YouTubeChannel,
        json);
    Assert(
        collection.SourceKind == PodcastSourceKind.YouTubeChannel
        && collection.Feed.Title == "TyfloPodcast"
        && collection.Feed.Author == "TyfloPodcast"
        && collection.Feed.Description == "Opis kanału.\nDrugi akapit."
        && collection.Feed.Episodes.Count == 2,
        "Kanał YouTube nie ma czytelnej nazwy albo ograniczonej listy materiałów.");
    Assert(
        collection.Feed.Episodes[0].Title == "Pierwszy materiał"
        && collection.Feed.Episodes[0].Description == "Opis materiału.\nDalsza część."
        && collection.Feed.Episodes[0].MediaUri.AbsoluteUri == "https://www.youtube.com/watch?v=AbCdEf12345"
        && collection.Feed.Episodes[0].MediaType == "video/youtube"
        && collection.Feed.Episodes[0].Published is not null
        && collection.Feed.Episodes.Select(episode => episode.Id).Distinct(StringComparer.Ordinal).Count() == 2,
        "Materiały kanału YouTube nie mają stabilnych adresów, dat albo identyfikatorów.");
    var matchingFeed = new Dictionary<string, YouTubeFeedEntry>(StringComparer.Ordinal)
    {
        ["AbCdEf12345"] = new(
            new DateTimeOffset(2026, 9, 7, 0, 0, 0, TimeSpan.Zero),
            "Pierwszy materiał"),
        ["LiveId_9876"] = new(
            new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero),
            "Drugi materiał")
    };
    Assert(
        !YouTubeCollectionClient.ShouldFetchArchivedStreams(collection, matchingFeed),
        "Kanał bez osobnej zawartości transmisji niepotrzebnie uruchamia drugi skan.");
    var preciselyDatedCollection = YouTubeCollectionClient.CompleteFromChannelFeed(
        collection,
        matchingFeed);
    Assert(
        preciselyDatedCollection.Feed.Episodes[0].SourceIdentifier == "LiveId_9876",
        "Dokładne daty z feedu nie poprawiły kolejności materiałów kanału.");
    var onlyUnknownShort = new Dictionary<string, YouTubeFeedEntry>(matchingFeed, StringComparer.Ordinal)
    {
        ["NewShort123"] = new(null, "Krótki film", IsShort: true)
    };
    Assert(!YouTubeCollectionClient.ShouldFetchArchivedStreams(collection, onlyUnknownShort),
        "Nowy Short z RSS nie może uruchamiać dwóch odczytów karty Transmisje.");
    var splitFeed = new Dictionary<string, YouTubeFeedEntry>(matchingFeed, StringComparer.Ordinal)
    {
        ["Archived_2026"] = new(null, "Transmisja zakończona")
    };
    Assert(
        YouTubeCollectionClient.ShouldFetchArchivedStreams(collection, splitFeed),
        "Kanał z transmisją nieobecną na karcie Filmy nie uruchamia odczytu karty Transmisje.");
    const string streamsJson = """
    {
      "_type": "playlist",
      "id": "UCTDeBXfyjT_O5xjF_H14V3A",
      "title": "TyfloPodcast - Streams",
      "channel": "TyfloPodcast",
      "entries": [
        {
          "id": "Archived_2026",
          "title": "Transmisja zakończona",
          "live_status": "was_live",
          "timestamp": 1792800000
        },
        {
          "id": "Current_Live",
          "title": "Transmisja trwająca",
          "live_status": "is_live",
          "duration": 1800,
          "timestamp": 1792886400
        },
        {
          "id": "Future_Live",
          "title": "Transmisja zaplanowana",
          "live_status": "is_upcoming",
          "timestamp": 1792972800
        },
        {
          "id": "AbCdEf12345",
          "title": "Duplikat z karty transmisji",
          "live_status": "was_live",
          "timestamp": 1788739200
        }
      ]
    }
    """;
    var archivedStreams = YouTubeCollectionClient.ParseResult(
        channelAddress,
        PodcastSourceKind.YouTubeChannel,
        streamsJson,
        archivedLiveStreamsOnly: true);
    Assert(
        archivedStreams.Feed.Episodes.Count == 2
        && archivedStreams.Feed.Episodes.All(episode =>
            episode.SourceIdentifier is "Archived_2026" or "AbCdEf12345"),
        "Lista kanału nie oddziela zakończonych transmisji od trwających i zaplanowanych.");
    var statusArguments = YouTubeCollectionClient.BuildYtDlpArguments(
        streamsAddress,
        includeLocalizedMetadata: false).ToArray();
    var localizedArguments = YouTubeCollectionClient.BuildYtDlpArguments(
        streamsAddress,
        includeLocalizedMetadata: true).ToArray();
    Assert(
        statusArguments.Count(argument => argument == "--extractor-args") == 1
        && Array.IndexOf(statusArguments, "--playlist-end") is var statusEndIndex
            && statusEndIndex > 0
            && statusArguments[statusEndIndex + 1]
                == YouTubeCollectionClient.MaximumItems.ToString(System.Globalization.CultureInfo.InvariantCulture)
        && Array.IndexOf(statusArguments, YouTubeCollectionClient.CollectionDateExtractorArguments)
            is var statusDateIndex
            && statusDateIndex > 0
            && statusArguments[statusDateIndex - 1] == "--extractor-args"
        && !statusArguments.Contains(YouTubeCollectionClient.CollectionLanguageExtractorArguments),
        "Odczyt statusu transmisji nie zachował pojedynczego argumentu approximate_date bez wymuszenia języka.");
    var localizedDateIndex = Array.IndexOf(
        localizedArguments,
        YouTubeCollectionClient.CollectionDateExtractorArguments);
    var localizedLanguageIndex = Array.IndexOf(
        localizedArguments,
        YouTubeCollectionClient.CollectionLanguageExtractorArguments);
    Assert(
        localizedArguments.Count(argument => argument == "--extractor-args") == 2
        && localizedDateIndex > 0
        && localizedArguments[localizedDateIndex - 1] == "--extractor-args"
        && localizedLanguageIndex > 0
        && localizedArguments[localizedLanguageIndex - 1] == "--extractor-args",
        "Odczyt z polskimi metadanymi nie przekazał osobnych, poprawnych argumentów ekstraktorów.");
    const string localizedStreamsJson = """
    {
      "_type": "playlist",
      "id": "UCTDeBXfyjT_O5xjF_H14V3A",
      "title": "TyfloPodcast - Streams",
      "channel": "TyfloPodcast",
      "entries": [
        {
          "id": "Archived_2026",
          "title": "Polski tytuł zakończonej transmisji"
        },
        {
          "id": "AbCdEf12345",
          "title": "Polski tytuł filmu z transmisji"
        },
        {
          "id": "Current_Live",
          "title": "Nie może wejść przez dopasowanie tekstu",
          "timestamp": 1792886400
        }
      ]
    }
    """;
    var localizedStreams = YouTubeCollectionClient.ParseResult(
        channelAddress,
        PodcastSourceKind.YouTubeChannel,
        localizedStreamsJson);
    var localizedArchivedStreams =
        YouTubeCollectionClient.CompleteArchivedStreamsFromLocalizedMetadata(
            archivedStreams,
            localizedStreams);
    Assert(
        localizedArchivedStreams.Feed.Episodes.Count == 2
        && localizedArchivedStreams.Feed.Episodes.Single(episode =>
            episode.SourceIdentifier == "Archived_2026").Title
            == "Polski tytuł zakończonej transmisji"
        && localizedArchivedStreams.Feed.Episodes.Single(episode =>
            episode.SourceIdentifier == "AbCdEf12345").Title
            == "Polski tytuł filmu z transmisji"
        && localizedArchivedStreams.Feed.Episodes.Single(episode =>
            episode.SourceIdentifier == "Archived_2026").Published
            == DateTimeOffset.FromUnixTimeSeconds(1792800000)
        && localizedArchivedStreams.Feed.Episodes.All(episode =>
            episode.SourceIdentifier != "Current_Live"),
        "Polskie metadane transmisji nie zostały dołączone po identyfikatorze albo dołączyły aktywną transmisję.");
    var mergedChannel = YouTubeCollectionClient.MergeChannelDocuments(
        collection,
        archivedStreams);
    Assert(
        mergedChannel.Feed.Episodes.Count == 3
        && mergedChannel.Feed.Episodes[0].SourceIdentifier == "Archived_2026"
        && mergedChannel.Feed.Episodes.Count(episode =>
            episode.SourceIdentifier == "AbCdEf12345") == 1
        && mergedChannel.Feed.Episodes.All(episode =>
            episode.SourceIdentifier is not ("Current_Live" or "Future_Live")),
        "Filmy i zakończone transmisje kanału nie zostały poprawnie scalone lub odfiltrowane.");
    PodcastFeedEpisode LargeChannelEpisode(string id, DateTimeOffset? published) => new(
        $"youtube-channel:large:{id}",
        id,
        id,
        "Kanał testowy",
        string.Empty,
        published,
        TimeSpan.Zero,
        new Uri($"https://www.youtube.com/watch?v={id}"),
        new Uri($"https://www.youtube.com/watch?v={id}"),
        "video/youtube",
        null);
    var undatedVideos = Enumerable.Range(0, YouTubeCollectionClient.MaximumItems)
        .Select(index => LargeChannelEpisode($"Video{index:00000}", null))
        .ToArray();
    var oldArchivedStreams = Enumerable.Range(0, YouTubeCollectionClient.MaximumItems)
        .Select(index => LargeChannelEpisode(
            $"Archive{index:00000}",
            new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero).AddDays(index)))
        .ToArray();
    var largeVideosDocument = new YouTubeCollectionDocument(
        collection.Feed with { Episodes = undatedVideos },
        PodcastSourceKind.YouTubeChannel);
    var largeStreamsDocument = new YouTubeCollectionDocument(
        collection.Feed with { Episodes = oldArchivedStreams },
        PodcastSourceKind.YouTubeChannel);
    var rssDatesForLatestVideos = undatedVideos.Take(20)
        .Select((episode, index) => new
        {
            episode.SourceIdentifier,
            Entry = new YouTubeFeedEntry(
                new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(-index),
                episode.Title)
        })
        .ToDictionary(item => item.SourceIdentifier, item => item.Entry, StringComparer.Ordinal);
    var completedLargeChannel = YouTubeCollectionClient.CompleteFromChannelFeed(
        YouTubeCollectionClient.MergeChannelDocuments(largeVideosDocument, largeStreamsDocument),
        rssDatesForLatestVideos);
    Assert(
        completedLargeChannel.Feed.Episodes.Count == YouTubeCollectionClient.MaximumItems
        && completedLargeChannel.Feed.Episodes.Count(episode =>
            episode.SourceIdentifier.StartsWith("Video", StringComparison.Ordinal)) == 20
        && completedLargeChannel.Feed.Episodes.Take(20).All(episode =>
            episode.SourceIdentifier.StartsWith("Video", StringComparison.Ordinal)),
        "Ponad sto datowanych starych transmisji obcięło niedatowane filmy przed nałożeniem dat RSS.");
    var emptyRssLargeChannel = YouTubeCollectionClient.CompleteFromChannelFeed(
        YouTubeCollectionClient.MergeChannelDocuments(largeVideosDocument, largeStreamsDocument),
        new Dictionary<string, YouTubeFeedEntry>(StringComparer.Ordinal));
    Assert(
        emptyRssLargeChannel.Feed.Episodes.Count == YouTubeCollectionClient.MaximumItems
        && emptyRssLargeChannel.Feed.Episodes.Select(episode => episode.SourceIdentifier)
            .SequenceEqual(oldArchivedStreams
                .OrderByDescending(episode => episode.Published)
                .Select(episode => episode.SourceIdentifier))
        && emptyRssLargeChannel.Feed.Title == largeVideosDocument.Feed.Title
        && emptyRssLargeChannel.Feed.Description == largeVideosDocument.Feed.Description,
        "Pusty RSS po scaleniu kanału nie zachował limitu 100, kolejności yt-dlp albo metadanych kanału.");
    var playlist = YouTubeCollectionClient.ParseResult(
        playlistAddress,
        PodcastSourceKind.YouTubePlaylist,
        json);
    var emptyRssPlaylist = YouTubeCollectionClient.CompleteFromChannelFeed(
        playlist,
        new Dictionary<string, YouTubeFeedEntry>(StringComparer.Ordinal));
    Assert(
        playlist.Feed.Title == "TyfloPodcast - Videos"
        && playlist.Feed.HomepageUri == playlistAddress
        && emptyRssPlaylist.SourceKind == PodcastSourceKind.YouTubePlaylist
        && emptyRssPlaylist.Feed.Title == playlist.Feed.Title
        && emptyRssPlaylist.Feed.HomepageUri == playlist.Feed.HomepageUri
        && emptyRssPlaylist.Feed.Episodes.Select(episode => episode.SourceIdentifier)
            .SequenceEqual(playlist.Feed.Episodes.Select(episode => episode.SourceIdentifier)),
        "Pusty RSS nie może normalizować playlisty jak kanału ani zmieniać jej metadanych.");
    var directDescription = YouTubeDescriptionClient.ParseResult(
        "{\"description\":\"  Pełny opis.\\r\\nDrugi   akapit.  \"}");
    Assert(
        directDescription.Description == "Pełny opis.\nDrugi akapit.",
        "Odczyt Alt+D nie zachowuje akapitów albo nie usuwa przypadkowych odstępów.");
    Console.WriteLine("OK: ograniczone kanały i playlisty publicznego YouTube");
}

static void TestLiveYouTubeCollection(string address)
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(75));
    var result = new YouTubeCollectionClient()
        .FetchAsync(new Uri(address, UriKind.Absolute), cancellation.Token)
        .GetAwaiter()
        .GetResult();
    Assert(result.Feed.Episodes.Count is > 0 and <= YouTubeCollectionClient.MaximumItems,
        "Publiczna kolekcja YouTube ma nieprawidłową liczbę materiałów.");
    Assert(result.Feed.Episodes.All(episode =>
            YouTubeSourceResolver.IsYouTubeUrl(episode.MediaUri.AbsoluteUri)),
        "Publiczna kolekcja YouTube zawiera niestabilny adres materiału.");
    var sampleTitles = string.Join(
        " | ",
        result.Feed.Episodes.Take(3).Select(episode => episode.Title));
    Console.WriteLine(
        $"OK: kolekcja YouTube na żywo — {result.Feed.Title}, materiały: {result.Feed.Episodes.Count}; "
        + $"pierwsze: {sampleTitles}");
}

static void TestLiveYouTubeSeek(string address)
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(90));
    var resolved = YouTubeSourceResolver
        .ResolveAudioAsync(address, cancellation.Token)
        .GetAwaiter()
        .GetResult();
    Assert(!resolved.IsLive && resolved.Duration > TimeSpan.FromSeconds(10),
        "Próba szybkiego przewijania wymaga zakończonego materiału YouTube.");
    Assert(
        FfmpegLocalAudioWaveStream.TryOpenNetwork(
            resolved.StreamUrl,
            resolved.Duration,
            out var reader),
        "Nie otwarto seekowalnego toru FFmpeg dla YouTube.");
    using (reader)
    {
        var target = TimeSpan.FromTicks(resolved.Duration.Ticks / 2);
        var stopwatch = Stopwatch.StartNew();
        reader.CurrentTime = target;
        var buffer = new byte[32_768];
        var read = reader.Read(buffer, 0, buffer.Length);
        stopwatch.Stop();
        Assert(read > 0, "Przewinięty materiał YouTube nie zwrócił dźwięku.");
        Assert(stopwatch.Elapsed < TimeSpan.FromSeconds(15),
            $"Przewijanie YouTube trwało zbyt długo: {stopwatch.Elapsed}.");
        Assert(Math.Abs((reader.CurrentTime - target).TotalSeconds) < 2,
            "Tor YouTube nie zachował żądanego miejsca przewinięcia.");
        Console.WriteLine($"OK: szybkie przewijanie YouTube — {stopwatch.Elapsed.TotalSeconds:0.00} s");
    }
}

static void TestRadioYouTubeAddressAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            var radioWindow = new RadioStationWindow();
            Assert(
                radioWindow.Title == "Nowa stacja radiowa",
                "Formularz Ctrl+N w Radiu nie ma czytelnego tytułu Nowa stacja radiowa.");
            var radioName = (TextBox)radioWindow.FindName("NameBox");
            Assert(
                AutomationProperties.GetName(radioName) == "Nazwa stacji",
                "Formularz Ctrl+N w Radiu nie opisuje pola nazwy stacji.");
            var radioAddress = (TextBox)radioWindow.FindName("StreamBox");
            Assert(
                AutomationProperties.GetName(radioAddress) == "Adres strumienia lub transmisji YouTube",
                "Formularz Radia nie opisuje publicznego adresu transmisji YouTube.");
            Assert(
                AutomationProperties.GetHelpText(radioAddress).Contains("publiczny adres", StringComparison.Ordinal),
                "Pole adresu Radia nie ma czytelnej wskazówki o transmisji YouTube.");

            var wiiMWindow = new RadioStationWindow(wiiMNetworkStream: true);
            var wiiMAddress = (TextBox)wiiMWindow.FindName("StreamBox");
            Assert(
                AutomationProperties.GetName(wiiMAddress) == "Adres strumienia",
                "Formularz WiiM nie zachował etykiety bezpośredniego strumienia.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null)
        throw new InvalidOperationException("Test dostępności adresu transmisji nie powiódł się.", failure);
    Console.WriteLine("OK: dostępne etykiety strumienia i transmisji YouTube");
}

static void TestGlobalPrefixCapture()
{
    if (IntPtr.Size == 8)
    {
        Assert(
            !ShortcutCaptureWindow.TryReadExactNumpadMessage(
                0x0007,
                new IntPtr((long)int.MaxValue + 1),
                IntPtr.Zero,
                out _,
                out _,
                out _),
            "Okno przechwytywania próbuje interpretować 64-bitowy komunikat fokusu jako klawisz.");
    }
    Assert(
        !ShortcutCaptureWindow.TryReadExactNumpadMessage(
            0x0100,
            new IntPtr(0x6B),
            IntPtr.Zero,
            out _,
            out _,
            out _)
        && WindowsKeyMap.FromVirtualKey(0x6B) == "NumpadAdd",
        "Plus numeryczny powinien używać zwykłej bezpiecznej ścieżki WPF, nie natywnego haka okna.");
    Assert(
        ShortcutCaptureWindow.TryReadExactNumpadMessage(
            0x0100,
            new IntPtr(0x0D),
            new IntPtr(1L << 24),
            out var capturedVirtualKey,
            out var capturedKeyName,
            out var capturedKeyDown)
        && capturedVirtualKey == 0x0D
        && capturedKeyName == "NumpadEnter"
        && capturedKeyDown,
        "Enter numeryczny utracił dokładną, zabezpieczoną ścieżkę przechwytywania.");
    Assert(
        WindowsKeyMap.ToDisplayText(KeyChord.Parse("Ctrl+NumpadEnter")) == "Ctrl+Enter numeryczny",
        "Enter numeryczny nie ma użytkowej etykiety dla NVDA.");
    Assert(
        WindowsKeyMap.ToDisplayText(KeyChord.Parse("NumpadAdd")) == "Plus numeryczny"
        && WindowsKeyMap.ToDisplayText(KeyChord.Parse("NumpadSubtract")) == "Minus numeryczny"
        && WindowsKeyMap.ToDisplayText(KeyChord.Parse("NumpadDecimal")) == "Kropka numeryczna"
        && WindowsKeyMap.ToDisplayText(KeyChord.Parse("NumpadNumLock")) == "Num Lock"
        && WindowsKeyMap.ToDisplayText(KeyChord.Parse("NumpadInsert")) == "Insert numeryczny",
        "Klawisze bloku numerycznego nie mają użytkowych nazw dla NVDA.");
    Assert(
        WindowsKeyMap.TryGetVirtualKey("NumpadAdd", out var numpadAdd) && numpadAdd == 0x6B
        && WindowsKeyMap.TryGetVirtualKey("NumpadSubtract", out var numpadSubtract) && numpadSubtract == 0x6D
        && WindowsKeyMap.TryGetVirtualKey("NumpadDecimal", out var numpadDecimal) && numpadDecimal == 0x6E
        && WindowsKeyMap.TryGetVirtualKey("NumpadNumLock", out var numpadNumLock) && numpadNumLock == 0x90
        && WindowsKeyMap.TryGetVirtualKey("Pause", out var pause) && pause == 0x13
        && WindowsKeyMap.FromVirtualKey(0x13) == "Pause",
        "Operatory bloku numerycznego lub klawisz Pause nie zachowują własnych klawiszy wirtualnych.");
    Assert(
        GlobalPrefixService.RequiresLowLevelHook(KeyChord.Parse("Ctrl+NumpadEnter")),
        "Prefiks z Enterem numerycznym nie jest kierowany do dokładnego przechwytywania.");
    Assert(
        !GlobalPrefixService.RequiresLowLevelHook(KeyChord.Parse("Ctrl+Enter")),
        "Zwykły Enter został błędnie utożsamiony z Enterem numerycznym.");
    Assert(
        GlobalPrefixService.RequiresLowLevelHook(KeyChord.Parse("NumpadInsert"))
        && GlobalPrefixService.RequiresLowLevelHook(KeyChord.Parse("NumpadAdd"))
        && GlobalPrefixService.RequiresLowLevelHook(KeyChord.Parse("NumpadNumLock"))
        && GlobalPrefixService.RequiresLowLevelHook(KeyChord.Parse("NumpadDecimal"))
        && !GlobalPrefixService.RequiresLowLevelHook(KeyChord.Parse("Pause")),
        "Globalny prefiks nie kieruje wszystkich fizycznych klawiszy numerycznych do haka albo błędnie kieruje tam Pause.");
    Assert(
        GlobalPrefixService.IsNumpadEnterInput(0x0D, 0x01)
        && !GlobalPrefixService.IsNumpadEnterInput(0x0D, 0x00),
        "Flaga rozszerzonego Entera nie odróżnia obu klawiszy Enter.");
    Assert(
        WindowsKeyMap.FromKeyboardInput(0x2D, extended: false) == "NumpadInsert"
        && WindowsKeyMap.FromKeyboardInput(0x2D, extended: true) == "Insert"
        && WindowsKeyMap.FromKeyboardInput(0x2E, extended: false) == "NumpadDelete"
        && WindowsKeyMap.FromKeyboardInput(0x2E, extended: true) == "Delete",
        "Numeryczne Insert i Delete są mylone z osobnym blokiem nawigacyjnym.");

    Exception? failure = null;
    var directory = Path.Combine(Path.GetTempPath(), $"amc-prefix-setting-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var thread = new Thread(() =>
    {
        SettingsWindow? settings = null;
        ShortcutCaptureWindow? capture = null;
        ShortcutCaptureWindow? numericCapture = null;
        try
        {
            var state = new PersistedState();
            state.Settings.PrefixChord = "NumpadAdd";
            var store = new ConfigurationStore(
                Path.Combine(directory, "state.json"),
                Path.Combine(directory, "library.db"));
            settings = new SettingsWindow(state, store, SettingsTarget.Prefix);
            var prefixBox = (TextBox)settings.FindName("PrefixBox");
            var changeButton = (Button)settings.FindName("ChangePrefixButton");
            Assert(prefixBox.IsReadOnly && prefixBox.Text == "Plus numeryczny",
                "Pole prefiksu nie pokazuje stabilnej wartości tylko do odczytu.");
            Assert((AutomationProperties.GetHelpText(changeButton) ?? string.Empty)
                    .Contains("zastępuje cały poprzedni prefiks", StringComparison.Ordinal),
                "Przycisk zmiany prefiksu nie wyjaśnia reguły zastępowania.");

            capture = new ShortcutCaptureWindow(
                "Globalny prefiks",
                KeyChord.Parse("Ctrl+NumpadEnter"));
            var command = (TextBlock)capture.FindName("CommandText");
            var captured = (TextBox)capture.FindName("CapturedText");
            Assert(command.Text == "Funkcja: Globalny prefiks"
                   && captured.Text == "Ctrl+Enter numeryczny",
                "Okno przechwytywania ujawnia identyfikator techniczny lub złą nazwę klawisza.");
            numericCapture = new ShortcutCaptureWindow(
                "Globalny prefiks",
                KeyChord.Parse("NumpadInsert"));
            Assert(((TextBox)numericCapture.FindName("CapturedText")).Text == "Insert numeryczny",
                "Okno przechwytywania nie pokazuje numerycznego Inserta bez modyfikatorów.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            numericCapture?.Close();
            capture?.Close();
            settings?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    try
    {
        Directory.Delete(directory, recursive: true);
    }
    catch (IOException)
    {
    }
    if (failure is not null)
        throw new InvalidOperationException("Test przechwytywania globalnego prefiksu nie powiódł się.", failure);

    Console.WriteLine("OK: dostępne przechwytywanie globalnego prefiksu");
}

static void TestRadioScheduleAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        RadioScheduleEditorWindow? editor = null;
        RadioSchedulesWindow? manager = null;
        try
        {
            var station = new MediaItem
            {
                Id = "radio-schedule-accessibility",
                Title = "Stacja testowa",
                Kind = MediaItemKind.Station,
                Source = "https://example.invalid/radio.mp3"
            };
            var schedule = new RadioRecordingScheduleSettings
            {
                Id = "schedule-accessibility",
                StationId = station.Id,
                StationName = station.Title,
                StreamUrl = station.Source,
                NextStartUtcTicks = DateTime.UtcNow.AddHours(1).Ticks,
                TimeZoneId = TimeZoneInfo.Local.Id,
                DurationMinutes = 30,
                FileNameTemplate = "Audycja - {data}",
                RecordingFormat = RadioRecordingFormat.Mp3,
                RecordingBitrateKbps = 192,
                Enabled = true
            };

            editor = new RadioScheduleEditorWindow(
                [station],
                schedule,
                station.Id,
                defaultRecordingFormat: RadioRecordingFormat.Mp3,
                defaultRecordingBitrateKbps: 192);
            var formatCombo = (ComboBox)editor.FindName("RecordingFormatCombo");
            var bitrateCombo = (ComboBox)editor.FindName("RecordingBitrateCombo");
            var fileNameTemplate = (TextBox)editor.FindName("FileNameTemplateTextBox");
            var fileNameMenuButton = (Button)editor.FindName("FileNameMenuButton");
            var fileNamePreview = (AccessibleStatusTextBlock)editor.FindName("FileNamePreview");
            Assert(AutomationProperties.GetName(formatCombo) == "Format tego nagrania",
                "Lista formatów nie ma jednoznacznej nazwy dostępnościowej.");
            Assert(AutomationProperties.GetName(bitrateCombo) == "Bitrate tego nagrania MP3 lub AAC",
                "Lista bitrate nie ma jednoznacznej nazwy dostępnościowej.");
            Assert(formatCombo.SelectedItem is not null && bitrateCombo.SelectedItem is not null,
                "Początkowe wartości formatu albo bitrate nie zostały wybrane.");
            Assert(formatCombo.Items.Cast<object>().All(IsUserFacingChoice),
                "Lista formatów ujawnia techniczną reprezentację obiektu.");
            Assert(bitrateCombo.Items.Cast<object>().All(IsUserFacingChoice),
                "Lista bitrate ujawnia techniczną reprezentację obiektu.");
            Assert(AutomationProperties.GetName(fileNameTemplate) == "Szablon nazwy pliku nagrania"
                   && fileNameTemplate.Text == "Audycja - {data}",
                "Edytowalny szablon nazwy pliku nie ma stabilnej nazwy albo wartości.");
            Assert(AutomationProperties.GetName(fileNameMenuButton)
                   == "Wstaw token lub wybierz gotowy szablon nazwy pliku",
                "Przycisk tokenów nazwy pliku nie ma użytkowej nazwy.");
            var fileNameMenu = fileNameMenuButton.ContextMenu;
            var fileNameMenuItems = fileNameMenu is null
                ? []
                : DescendantMenuItems(fileNameMenu.Items).ToArray();
            Assert(fileNameMenu is not null
                   && fileNameMenu.Items.OfType<MenuItem>().Count() == 2
                   && fileNameMenuItems.Length == 19
                   && fileNameMenuItems.All(item =>
                       !string.IsNullOrWhiteSpace(AutomationProperties.GetName(item))),
                "Menu nazwy pliku nie udostępnia dwóch nazwanych podmenu i wszystkich użytkowych pozycji.");
            Assert(fileNamePreview.Text.Contains("Audycja - ", StringComparison.Ordinal)
                   && fileNamePreview.Text.EndsWith(".mp3", StringComparison.Ordinal),
                "Podgląd nie pokazuje wynikowej nazwy i rozszerzenia MP3.");
            var datePickerHost = (System.Windows.Forms.Integration.WindowsFormsHost)
                editor.FindName("DatePickerHost");
            var datePicker = (System.Windows.Forms.DateTimePicker)datePickerHost.Child;
            Assert(datePicker.ShowUpDown
                   && datePicker.CustomFormat == "dd.MM.yyyy"
                   && datePicker.AccessibleRole == System.Windows.Forms.AccessibleRole.SpinButton,
                "Kalendarz nie zachowuje nawigacji po częściach daty za pomocą strzałek.");
            Assert(datePicker.AccessibleName == "Data pierwszego nagrania"
                   && (datePicker.AccessibleDescription ?? string.Empty)
                       .Contains("Wpisz kolejno dwie cyfry dnia", StringComparison.Ordinal)
                   && (datePicker.AccessibleDescription ?? string.Empty)
                       .Contains("Góra i dół zmienia", StringComparison.Ordinal),
                "Kalendarz nie objaśnia NVDA ciągłego wpisywania cyfr i obsługi strzałkami.");
            var timePickerHost = (System.Windows.Forms.Integration.WindowsFormsHost)
                editor.FindName("TimePickerHost");
            var timePicker = (System.Windows.Forms.DateTimePicker)timePickerHost.Child;
            Assert(timePicker.AccessibleName == "Godzina rozpoczęcia"
                   && (timePicker.AccessibleDescription ?? string.Empty)
                       .Contains("na przykład 2310", StringComparison.Ordinal),
                "Pole czasu nie objaśnia NVDA wpisywania czterech cyfr bez dwukropka.");
            var durationHoursHost = (System.Windows.Forms.Integration.WindowsFormsHost)
                editor.FindName("DurationHoursPickerHost");
            var durationMinutesHost = (System.Windows.Forms.Integration.WindowsFormsHost)
                editor.FindName("DurationMinutesPickerHost");
            var durationHours = (System.Windows.Forms.NumericUpDown)durationHoursHost.Child;
            var durationMinutes = (System.Windows.Forms.NumericUpDown)durationMinutesHost.Child;
            Assert(durationHours.AccessibleName == "Długość nagrania, godziny"
                   && durationMinutes.AccessibleName == "Długość nagrania, minuty"
                   && durationHours.Value == 0
                   && durationMinutes.Value == 30,
                "Długość harmonogramu nie jest dostępnie rozdzielona na godziny i minuty.");
            durationHours.Value = 1;
            durationHours.Text = string.Empty;
            Assert(durationHours.Value == 0
                   && RadioScheduleEditorWindow.ReadDurationPickerValue(durationHours) == 0,
                "Puste pole godzin zachowuje poprzednią wartość zamiast oznaczać zero.");
            Assert(RadioScheduleEditorWindow.SplitDurationMinutes(260) == (4, 20)
                   && RadioScheduleEditorWindow.CombineDurationMinutes(4, 20) == 260
                   && RadioScheduleEditorWindow.ScheduleTimeWithoutHiddenSeconds(
                       new DateTime(2026, 9, 13, 22, 0, 42, 122)) == new TimeSpan(22, 0, 0)
                   && RadioSchedulesWindow.FormatDurationMinutes(260) == "4 godziny 20 minut"
                   && RadioSchedulesWindow.FormatDurationMinutes(180) == "3 godziny"
                   && RadioSchedulesWindow.FormatDurationMinutes(61) == "1 godzina 1 minuta"
                   && RadioSchedulesWindow.FormatDurationMinutes(20) == "20 minut",
                "Przeliczanie albo odczyt czasu harmonogramu jest nieprawidłowy.");

            var newScheduleEditor = new RadioScheduleEditorWindow(
                [station],
                existing: null,
                station.Id,
                initialStartUtc: new DateTime(2026, 9, 7, 18, 0, 0, DateTimeKind.Utc),
                offerImmediateStart: false,
                defaultRecordingFormat: RadioRecordingFormat.Mp3,
                defaultRecordingBitrateKbps: 192);
            try
            {
                newScheduleEditor.Show();
                DrainDispatcher(newScheduleEditor.Dispatcher);
                var newDatePickerHost = (System.Windows.Forms.Integration.WindowsFormsHost)
                    newScheduleEditor.FindName("DatePickerHost");
                var newDatePicker = (System.Windows.Forms.DateTimePicker)newDatePickerHost.Child;
                var daysList = (ListBox)newScheduleEditor.FindName("DaysList");
                newDatePicker.Value = new DateTime(2026, 9, 7);
                Assert(CheckedDayLabels(daysList).SequenceEqual(["Poniedziałek"]),
                    "Nowy plan nie zaznacza dnia tygodnia wynikającego z daty pierwszego nagrania.");

                newDatePicker.Value = new DateTime(2026, 9, 8);
                Assert(CheckedDayLabels(daysList).SequenceEqual(["Wtorek"]),
                    "Zmiana daty nowego planu nie aktualizuje domyślnego dnia tygodnia.");

                daysList.SelectedIndex = 0;
                var source = System.Windows.PresentationSource.FromVisual(newScheduleEditor);
                Assert(source is not null, "Okno testowe nie ma źródła zdarzeń klawiatury.");
                var keyArgs = new KeyEventArgs(
                    Keyboard.PrimaryDevice,
                    source!,
                    Environment.TickCount,
                    Key.Space)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent
                };
                daysList.RaiseEvent(keyArgs);
                newDatePicker.Value = new DateTime(2026, 9, 9);
                Assert(CheckedDayLabels(daysList).Order().SequenceEqual(
                        new[] { "Poniedziałek", "Wtorek" }.Order()),
                    "Ręcznie wybrane dni zostały nadpisane po późniejszej zmianie daty.");
            }
            finally
            {
                newScheduleEditor.Close();
            }

            schedule.LastFailureUtcTicks = DateTime.UtcNow.AddMinutes(-5).Ticks;
            schedule.LastFailureMessage = "Przekroczono czas łączenia ze stacją";
            schedule.LastFailureAcknowledged = false;

            manager = new RadioSchedulesWindow(
                [station],
                [schedule],
                [],
                station.Id,
                wakeScheduledRecordings: false,
                defaultRecordingFormat: RadioRecordingFormat.Mp3,
                defaultRecordingBitrateKbps: 192);
            manager.Show();
            DrainDispatcher(manager.Dispatcher);
            var schedulesList = (ListBox)manager.FindName("SchedulesList");
            var committedChanges = 0;
            manager.CommittedChanges += (_, _) => committedChanges++;
            Assert(schedulesList.SelectedItem is not null,
                "Lista harmonogramów nie wybiera pierwszego planu.");
            var selected = schedulesList.SelectedItem;
            var accessibleLabel = selected?.GetType().GetProperty("AccessibleLabel")?.GetValue(selected)?.ToString();
            Assert(!string.IsNullOrWhiteSpace(accessibleLabel)
                   && accessibleLabel.StartsWith("Stacja testowa, włączone,", StringComparison.Ordinal)
                   && accessibleLabel.Contains("ostatnie nagranie nieudane", StringComparison.Ordinal)
                   && accessibleLabel.Contains("Przekroczono czas łączenia ze stacją", StringComparison.Ordinal)
                   && !accessibleLabel.Contains("pole wyboru", StringComparison.OrdinalIgnoreCase)
                   && IsUserFacingChoice(selected!),
                "Pierwszy harmonogram nie ma stabilnej, użytkowej etykiety dostępnościowej.");
            Assert(TextSearch.GetTextPath(schedulesList) == "NavigationText"
                   && selected?.GetType().GetProperty("NavigationText")?.GetValue(selected)?.ToString()
                       == "Stacja testowa",
                "Nawigacja literowa harmonogramów nie korzysta z nazwy stacji.");
            var scheduleStatus = (AccessibleStatusTextBlock)manager.FindName("ScheduleStatus");
            var selectedBeforeToggle = schedulesList.SelectedItem;
            var selectedIndexBeforeToggle = schedulesList.SelectedIndex;
            var containerBeforeToggle = schedulesList.ItemContainerGenerator
                .ContainerFromItem(selectedBeforeToggle) as ListBoxItem;
            Assert(containerBeforeToggle is not null && containerBeforeToggle.IsKeyboardFocusWithin,
                "Pierwszy harmonogram nie otrzymuje rzeczywistego fokusu klawiatury.");
            Assert(manager.ToggleSelectedEnabled(),
                "Spacja nie ma operacji przełączającej wybrany harmonogram.");
            DrainDispatcher(manager.Dispatcher);
            selected = schedulesList.SelectedItem;
            accessibleLabel = selected?.GetType().GetProperty("AccessibleLabel")?.GetValue(selected)?.ToString();
            Assert(ReferenceEquals(selectedBeforeToggle, selected)
                   && schedulesList.SelectedIndex == selectedIndexBeforeToggle
                   && containerBeforeToggle!.IsKeyboardFocusWithin
                   && !string.IsNullOrWhiteSpace(accessibleLabel)
                   && accessibleLabel.StartsWith("Stacja testowa, wyłączone,", StringComparison.Ordinal)
                   && !accessibleLabel.Contains("harmonogram", StringComparison.OrdinalIgnoreCase)
                   && !accessibleLabel.Contains("pole wyboru", StringComparison.OrdinalIgnoreCase),
                "Wyłączenie przebudowuje wiersz albo nie odświeża stanu jego pola wyboru.");
            Assert(scheduleStatus.Text == accessibleLabel
                   && scheduleStatus.Text.StartsWith("Stacja testowa, wyłączone,", StringComparison.Ordinal)
                   && !scheduleStatus.Text.Contains("Wybierz Zapisz", StringComparison.OrdinalIgnoreCase),
                "Wyłączenie nie tworzy krótkiego komunikatu zaczynającego się od stanu i nazwy stacji.");
            Assert(committedChanges == 1
                   && manager.HasCommittedChanges
                   && manager.ResultSchedules.Single().Enabled == false,
                "Zmiana planu nie jest utrwalana natychmiast po przełączeniu stanu.");
            Assert(manager.ToggleSelectedEnabled(),
                "Ponowna Spacja nie włącza wybranego harmonogramu.");
            DrainDispatcher(manager.Dispatcher);
            Assert(scheduleStatus.Text.StartsWith("Stacja testowa, włączone,", StringComparison.Ordinal)
                   && !scheduleStatus.Text.Contains("harmonogram", StringComparison.OrdinalIgnoreCase)
                   && !scheduleStatus.Text.Contains("pole wyboru", StringComparison.OrdinalIgnoreCase),
                "Włączenie nie tworzy krótkiego komunikatu zaczynającego się od stanu i nazwy stacji.");
            Assert(committedChanges == 2
                   && manager.ResultSchedules.Single().Enabled,
                "Ponowne włączenie planu nie jest utrwalane od razu.");

            var selectedDaysSchedule = new RadioRecordingScheduleSettings
            {
                Recurrence = RadioScheduleRecurrence.SelectedDays,
                ActiveDays = [DayOfWeek.Sunday]
            };
            Assert(RadioSchedulesWindow.BuildRecurrenceLabel(selectedDaysSchedule)
                   == "wybrane dni: niedziela",
                "Lista harmonogramów nie podaje konkretnych wybranych dni.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            manager?.Close();
            editor?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (failure is not null)
    {
        throw new InvalidOperationException("Test dostępności harmonogramów nie powiódł się.", failure);
    }

    Console.WriteLine("OK: użytkowe etykiety formatu i harmonogramów nagrywania");

    static bool IsUserFacingChoice(object value)
    {
        var text = value.ToString() ?? string.Empty;
        return !string.IsNullOrWhiteSpace(text)
               && !text.Contains('{', StringComparison.Ordinal)
               && !text.Contains("Choice", StringComparison.Ordinal)
               && !text.Contains("Settings", StringComparison.Ordinal);
    }

    static string[] CheckedDayLabels(ListBox list) => list.Items
        .Cast<object>()
        .Select(item => item.ToString() ?? string.Empty)
        .Where(label => label.EndsWith(", zaznaczony", StringComparison.Ordinal))
        .Select(label => label[..^", zaznaczony".Length])
        .ToArray();

    static void DrainDispatcher(System.Windows.Threading.Dispatcher dispatcher)
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ApplicationIdle,
            () => frame.Continue = false);
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }

    static IEnumerable<MenuItem> DescendantMenuItems(ItemCollection items)
    {
        foreach (var item in items.OfType<MenuItem>())
        {
            yield return item;
            foreach (var child in DescendantMenuItems(item.Items)) yield return child;
        }
    }
}

static void TestSegmentedDateTimeDigitEntry()
{
    var now = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
    var minimum = new DateTime(1753, 1, 1);
    var maximum = new DateTime(9998, 12, 31, 23, 59, 59);
    var dateEditor = new SegmentedDateTimeDigitEditor(SegmentedDateTimeField.Date);
    var date = new DateTime(2026, 9, 4);

    var result = dateEditor.EnterDigit(date, 0, 1, now, minimum, maximum);
    Assert(!result.IsComplete, "Dzień został zatwierdzony przed wpisaniem dwóch cyfr.");
    result = dateEditor.EnterDigit(date, 0, 5, now.AddMilliseconds(100), minimum, maximum);
    Assert(result.IsComplete && result.IsValid && result.MoveNext && result.Value.Day == 15,
        "Dwucyfrowy dzień nie został ustawiony albo nie przeszedł do miesiąca.");
    date = result.Value;

    result = dateEditor.EnterDigit(date, 1, 0, now.AddMilliseconds(200), minimum, maximum);
    Assert(!result.IsComplete, "Miesiąc został zatwierdzony przed wpisaniem dwóch cyfr.");
    result = dateEditor.EnterDigit(date, 1, 4, now.AddMilliseconds(300), minimum, maximum);
    Assert(result.IsComplete && result.IsValid && result.MoveNext && result.Value.Month == 4,
        "Miesiąc 04 nie został ustawiony jako kwiecień albo nie przeszedł do roku.");
    date = result.Value;

    foreach (var (digit, offset) in new[] { (2, 400), (0, 500), (2, 600), (7, 700) })
        result = dateEditor.EnterDigit(date, 2, digit, now.AddMilliseconds(offset), minimum, maximum);
    Assert(result.IsComplete && result.IsValid && !result.MoveNext && result.Value.Year == 2027,
        "Czterocyfrowy rok nie został ustawiony w ostatnim segmencie.");

    dateEditor.Reset();
    var monthEnd = new DateTime(2026, 1, 31);
    _ = dateEditor.EnterDigit(monthEnd, 1, 0, now, minimum, maximum);
    result = dateEditor.EnterDigit(monthEnd, 1, 4, now.AddMilliseconds(100), minimum, maximum);
    Assert(result.IsValid && result.Value == new DateTime(2026, 4, 30),
        "Zmiana miesiąca nie dopasowała dnia do końca krótszego miesiąca.");

    var timeEditor = new SegmentedDateTimeDigitEditor(SegmentedDateTimeField.Time);
    var time = new DateTime(2026, 8, 31, 8, 5, 0);
    _ = timeEditor.EnterDigit(time, 0, 2, now, minimum, maximum);
    result = timeEditor.EnterDigit(time, 0, 3, now.AddMilliseconds(100), minimum, maximum);
    Assert(result.IsValid && result.MoveNext && result.Value.Hour == 23,
        "Pierwsze dwie cyfry 2310 nie ustawiły godziny 23.");
    time = result.Value;
    _ = timeEditor.EnterDigit(time, 1, 1, now.AddMilliseconds(200), minimum, maximum);
    result = timeEditor.EnterDigit(time, 1, 0, now.AddMilliseconds(300), minimum, maximum);
    Assert(result.IsValid && !result.MoveNext && result.Value.Hour == 23 && result.Value.Minute == 10,
        "Ciąg 2310 nie ustawił czasu 23:10.");

    timeEditor.Reset();
    _ = timeEditor.EnterDigit(time, 0, 2, now, minimum, maximum);
    result = timeEditor.EnterDigit(time, 0, 9, now.AddMilliseconds(100), minimum, maximum);
    Assert(result.IsComplete && !result.IsValid && result.Value == time,
        "Nieprawidłowa godzina 29 zmieniła czas.");
    _ = timeEditor.EnterDigit(time, 0, 0, now.AddMilliseconds(200), minimum, maximum);
    result = timeEditor.EnterDigit(time, 0, 5, now.AddMilliseconds(300), minimum, maximum);
    Assert(result.IsValid && result.Value.Hour == 5,
        "Po błędzie nie rozpoczęto czystego wpisywania następnej godziny.");

    timeEditor.Reset();
    result = timeEditor.EnterDigit(time, 0, 1, now, minimum, maximum);
    result = timeEditor.EnterDigit(time, 0, 0, now.AddSeconds(4), minimum, maximum);
    Assert(!result.IsComplete,
        "Cyfra wpisana po przerwie została połączona ze starym, nieukończonym segmentem.");

    Assert(SegmentedDateTimeDigitEditor.TryGetDigit(System.Windows.Forms.Keys.D4, out var topDigit)
           && topDigit == 4
           && SegmentedDateTimeDigitEditor.TryGetDigit(System.Windows.Forms.Keys.NumPad7, out var padDigit)
           && padDigit == 7,
        "Cyfry z górnego rzędu albo klawiatury numerycznej nie są rozpoznawane jednakowo.");

    Assert(RadioScheduleEditorWindow.FormatAdjustedDate(new DateTime(2026, 9, 23), 0)
           == "23.09, środa"
           && RadioScheduleEditorWindow.FormatAdjustedDate(new DateTime(2026, 9, 4), 1)
           == "4 września, piątek"
           && RadioScheduleEditorWindow.FormatAdjustedDate(new DateTime(2027, 9, 4), 2)
           == "4 września 2027, sobota",
        "Zmiana dnia, miesiąca albo roku nie podaje zwięzłej daty i dnia tygodnia.");

    Console.WriteLine("OK: ciągłe wpisywanie segmentów daty i czasu oraz dzień tygodnia przy zmianie daty");
}

static void TestStatePersistenceQueue()
{
    using var firstSaveStarted = new ManualResetEventSlim();
    using var releaseFirstSave = new ManualResetEventSlim();
    using var secondSaveCompleted = new ManualResetEventSlim();
    var savedValues = new System.Collections.Concurrent.ConcurrentQueue<int>();
    var saveCount = 0;
    var queue = new StatePersistenceQueue(
        state =>
        {
            var snapshot = ConfigurationStore.CreateDefaultState();
            snapshot.Settings.PrefixTimeoutMilliseconds =
                state.Settings.PrefixTimeoutMilliseconds;
            return snapshot;
        },
        state =>
        {
            var currentSave = Interlocked.Increment(ref saveCount);
            if (currentSave == 1)
            {
                firstSaveStarted.Set();
                if (!releaseFirstSave.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("Test nie zwolnił pierwszego zapisu.");
            }
            savedValues.Enqueue(state.Settings.PrefixTimeoutMilliseconds);
            if (currentSave == 2) secondSaveCompleted.Set();
        });

    var state = ConfigurationStore.CreateDefaultState();
    state.Settings.PrefixTimeoutMilliseconds = 1001;
    queue.Queue(state);
    Assert(firstSaveStarted.Wait(TimeSpan.FromSeconds(5)),
        "Kolejka nie rozpoczęła zapisu w tle.");

    var stopwatch = Stopwatch.StartNew();
    state.Settings.PrefixTimeoutMilliseconds = 1002;
    queue.Queue(state);
    state.Settings.PrefixTimeoutMilliseconds = 1003;
    queue.Queue(state);
    stopwatch.Stop();
    Assert(stopwatch.Elapsed < TimeSpan.FromSeconds(1),
        "Zajęty magazyn blokuje wątek wywołujący podczas dodawania nowszego stanu.");

    releaseFirstSave.Set();
    Assert(secondSaveCompleted.Wait(TimeSpan.FromSeconds(5)),
        "Kolejka nie zapisała najnowszego połączonego stanu.");
    state.Settings.PrefixTimeoutMilliseconds = 1004;
    Assert(queue.Flush(state, TimeSpan.FromSeconds(5), out var failure),
        $"Końcowy zapis kolejki nie powiódł się: {failure?.Message}");
    Assert(savedValues.SequenceEqual([1001, 1003, 1004]),
        "Kolejka nie zachowała pierwszego i najnowszego stanu albo nie połączyła zapisu pośredniego.");

    Console.WriteLine("OK: nieblokujący, wspólny zapis stanu sesji w tle");
}

static void TestRadioRecognitionAnnouncementPolicy()
{
    Assert(MainWindow.ShouldAnnounceRadioRecognitionResult(
            automatic: true,
            messagesEnabled: true,
            automaticRecognitionMessagesEnabled: true,
            isWindowActive: true),
        "Aktywne okno nie oznajmia włączonych automatycznych rozpoznań.");
    Assert(!MainWindow.ShouldAnnounceRadioRecognitionResult(
            automatic: true,
            messagesEnabled: true,
            automaticRecognitionMessagesEnabled: false,
            isWindowActive: true),
        "Wyłączona opcja nie wycisza automatycznych rozpoznań.");
    Assert(!MainWindow.ShouldAnnounceRadioRecognitionResult(
            automatic: true,
            messagesEnabled: true,
            automaticRecognitionMessagesEnabled: true,
            isWindowActive: false),
        "Automatyczne rozpoznanie przerywa pracę poza oknem AMC.");
    Assert(MainWindow.ShouldAnnounceRadioRecognitionResult(
            automatic: false,
            messagesEnabled: false,
            automaticRecognitionMessagesEnabled: false,
            isWindowActive: true),
        "Ręczne rozpoznanie nie odpowiada w aktywnym oknie AMC.");
    Assert(!MainWindow.ShouldAnnounceRadioRecognitionResult(
            automatic: false,
            messagesEnabled: true,
            automaticRecognitionMessagesEnabled: true,
            isWindowActive: false),
        "Ręczne rozpoznanie przerywa pracę poza oknem AMC.");
    Console.WriteLine("OK: oznajmianie rozpoznań tylko w aktywnym oknie AMC");
}

static void TestRadioRecognitionSchedulingPolicy()
{
    Assert(MainWindow.RadioRecognitionInitialDelay == TimeSpan.FromSeconds(6),
        "Pierwsze automatyczne rozpoznanie nie rozpoczyna się po sześciu sekundach.");
    Assert(MainWindow.RadioRecognitionRetryDelay == TimeSpan.FromSeconds(15),
        "Nieudane rozpoznanie nie ma szybkiej ponownej próby.");
    Assert(MainWindow.RadioRecognitionRetryDelay < MainWindow.RadioRecognitionRegularInterval,
        "Ponowna próba po niepowodzeniu nie jest szybsza od zwykłego interwału obserwowania.");
    Console.WriteLine("OK: szybkie pierwsze rozpoznanie i ponowna próba");
}

static void TestRadioRecognitionSettingAccessibility()
{
    Exception? failure = null;
    var directory = Path.Combine(Path.GetTempPath(), $"amc-recognition-setting-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var thread = new Thread(() =>
    {
        SettingsWindow? window = null;
        try
        {
            var state = new PersistedState();
            state.Settings.Messages.AutomaticRecognitionMessages = false;
            state.Radio.AutomaticTrackRecognitionEnabled = true;
            state.Radio.AutomaticTrackRecognitionScope =
                RadioRecognitionScope.CurrentAndRecordingStations;
            var store = new ConfigurationStore(
                Path.Combine(directory, "state.json"),
                Path.Combine(directory, "library.db"));
            window = new SettingsWindow(
                state,
                store,
                SettingsTarget.RadioAutomaticTrackRecognition);
            var checkbox = (CheckBox)window.FindName("AutomaticRecognitionMessagesCheck");
            Assert(checkbox.IsChecked == false,
                "Pole automatycznych rozpoznań nie wczytuje zapisanego stanu.");
            Assert((AutomationProperties.GetHelpText(checkbox) ?? string.Empty)
                    .Contains("tylko wtedy, gdy okno AMC jest aktywne", StringComparison.Ordinal),
                "Pole nie wyjaśnia ograniczenia oznajmiania do aktywnego okna AMC.");
            var monitoringCheckbox = (CheckBox)window.FindName("AutomaticTrackRecognitionCheck");
            Assert(monitoringCheckbox.IsChecked == true,
                "Pole automatycznego obserwowania nie wczytuje zapisanego stanu.");
            Assert((AutomationProperties.GetName(monitoringCheckbox) ?? string.Empty)
                    .Contains("Automatycznie obserwuj", StringComparison.Ordinal),
                "Pole automatycznego obserwowania nie ma jednoznacznej nazwy dla NVDA.");
            Assert((AutomationProperties.GetHelpText(monitoringCheckbox) ?? string.Empty)
                    .Contains("ponownym uruchomieniu programu", StringComparison.Ordinal),
                "Pole nie wyjaśnia, że ustawienie jest trwałe.");
            var scopeCombo = (ComboBox)window.FindName("RadioRecognitionScopeCombo");
            Assert((scopeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString()
                    == nameof(RadioRecognitionScope.CurrentAndRecordingStations),
                "Pole zakresu nie wczytuje zapisanego wyboru.");
            Assert((AutomationProperties.GetName(scopeCombo) ?? string.Empty)
                    == "Zakres automatycznego rozpoznawania utworów",
                "Pole zakresu nie ma jednoznacznej nazwy dla NVDA.");
            Assert(scopeCombo.Items.OfType<ComboBoxItem>().All(item =>
                    !(AutomationProperties.GetName(item) ?? item.Content?.ToString() ?? string.Empty)
                        .Contains('{', StringComparison.Ordinal)),
                "Wariant zakresu ujawnia techniczny zapis obiektu.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            window?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    try
    {
        Directory.Delete(directory, recursive: true);
    }
    catch (IOException)
    {
        // A delayed SQLite handle may be released after process exit; the test
        // uses a unique temporary directory, so cleanup failure is harmless.
    }

    if (failure is not null)
    {
        throw new InvalidOperationException("Test ustawień obserwowania i oznajmiania rozpoznań nie powiódł się.", failure);
    }

    Console.WriteLine("OK: dostępne ustawienia obserwowania i oznajmiania rozpoznanych utworów");
}

static void TestRadioRecognitionHistoryFilterAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        RadioRecognitionHistoryWindow? window = null;
        try
        {
            var entries = new List<RadioRecognizedTrackSettings>
            {
                new()
                {
                    Id = "one",
                    StationId = "station-one",
                    StationName = "Radio Jeden",
                    Title = "Pierwszy utwór",
                    RecognizedUtcTicks = DateTime.UtcNow.Ticks
                },
                new()
                {
                    Id = "two",
                    StationId = "station-two",
                    StationName = "Radio Dwa",
                    Title = "Drugi utwór",
                    RecognizedUtcTicks = DateTime.UtcNow.AddMinutes(-1).Ticks
                }
            };
            window = new RadioRecognitionHistoryWindow(entries);
            var combo = (ComboBox)window.FindName("StationFilterCombo");
            var filters = combo.Items.OfType<RecognitionStationFilter>().ToArray();
            Assert(filters.Length == 3 && filters[0].Label == "Wszystkie stacje",
                "Filtr historii nie zawiera wszystkich stacji i dwóch nazw stacji.");
            Assert(filters.All(filter => filter.ToString() == filter.Label
                                         && !filter.ToString().Contains('{', StringComparison.Ordinal)),
                "Filtr historii ujawnia techniczny zapis obiektu.");
            Assert((AutomationProperties.GetName(combo) ?? string.Empty)
                    == "Filtr historii według stacji",
                "Filtr historii nie ma użytkowej nazwy dla NVDA.");
            combo.SelectedItem = filters.Single(filter => filter.Label == "Radio Dwa");
            var list = (ListBox)window.FindName("HistoryList");
            Assert(list.Items.Count == 1
                   && list.Items.OfType<RecognitionHistoryRow>().Single().Entry.StationName == "Radio Dwa",
                "Wybranie stacji nie ograniczyło listy historii.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            window?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null)
        throw new InvalidOperationException("Test filtra historii rozpoznawania nie powiódł się.", failure);

    Console.WriteLine("OK: dostępny filtr historii rozpoznawania według stacji");
}

static void TestPlaybackAudioSettingAccessibility()
{
    Exception? failure = null;
    var directory = Path.Combine(Path.GetTempPath(), $"amc-audio-setting-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var thread = new Thread(() =>
    {
        SettingsWindow? window = null;
        ItemPlaybackOptionsWindow? itemOptions = null;
        ItemPlaybackOptionsWindow? podcastOptions = null;
        try
        {
            var state = new PersistedState();
            state.Settings.Audio.LoudnessNormalizationEnabled = true;
            state.Settings.Audio.SmoothTrackTransitionsEnabled = true;
            state.Settings.Audio.InterTrackSilenceMilliseconds = 2000;
            var store = new ConfigurationStore(
                Path.Combine(directory, "state.json"),
                Path.Combine(directory, "library.db"));
            window = new SettingsWindow(state, store, SettingsTarget.LoudnessNormalization);

            var normalization = (CheckBox)window.FindName("LoudnessNormalizationCheck");
            var transitions = (CheckBox)window.FindName("SmoothTrackTransitionsCheck");
            var silence = (ComboBox)window.FindName("InterTrackSilenceCombo");
            Assert(normalization.IsChecked == true && transitions.IsChecked == true,
                "Opcje przetwarzania dźwięku nie wczytują zapisanego stanu.");
            Assert(silence.SelectedItem is ComboBoxItem selected
                   && selected.Tag?.ToString() == "2000"
                   && AutomationProperties.GetName(selected) == "2 sekundy ciszy",
                "Wybrana cisza nie ma stabilnej, użytkowej etykiety dla NVDA.");
            Assert((AutomationProperties.GetHelpText(silence) ?? string.Empty)
                    .Contains("w obsługiwanej sesji", StringComparison.Ordinal),
                "Lista ciszy nie wyjaśnia zakresu działania opcji.");

            itemOptions = new ItemPlaybackOptionsWindow(
                "Testowy utwór",
                ResumePositionMode.Inherit,
                1d,
                loudnessNormalizationOverride: null,
                smoothTrackTransitionsOverride: true,
                interTrackSilenceMillisecondsOverride: 500);
            var rate = (ComboBox)itemOptions.FindName("PlaybackRateBox");
            var itemNormalization = (ComboBox)itemOptions.FindName("LoudnessNormalizationBox");
            var itemTransitions = (ComboBox)itemOptions.FindName("SmoothTransitionsBox");
            var itemSilence = (ComboBox)itemOptions.FindName("InterTrackSilenceBox");
            Assert(rate.Items.Cast<object>().Any(choice =>
                    string.Equals(choice.ToString(), "1,00 razy — normalna prędkość", StringComparison.Ordinal)),
                "Neutralna prędkość nie wyjaśnia NVDA, że 1,00 razy jest wartością normalną.");
            Assert(itemNormalization.SelectedItem?.ToString()
                    == "Według folderu, sesji lub ustawienia globalnego",
                "Dziedziczenie normalizacji nie ma użytkowej etykiety.");
            Assert(itemTransitions.SelectedItem?.ToString() == "Włączone"
                   && itemSilence.SelectedItem?.ToString() == "Cisza: pół sekundy",
                "Wyjątki pliku nie są pokazane jako stabilne etykiety użytkowe.");
            Assert(itemNormalization.DisplayMemberPath == "Label"
                   && TextSearch.GetTextPath(itemNormalization) == "Label"
                   && AutomationProperties.GetName(itemNormalization) == "Normalizacja głośności",
                "Lista normalizacji nie ma pełnej semantyki UI Automation i wyszukiwania tekstowego.");

            podcastOptions = new ItemPlaybackOptionsWindow(
                "Testowy podcast",
                ResumePositionMode.Inherit,
                playbackRateOverride: null,
                loudnessNormalizationOverride: null,
                smoothTrackTransitionsOverride: null,
                interTrackSilenceMillisecondsOverride: null,
                target: ItemPlaybackOptionsTarget.Podcast,
                podcastRefreshIntervalMinutes: 60,
                podcastDownloadFolder: Path.Combine(directory, "Podcast"));
            var refresh = (ComboBox)podcastOptions.FindName("PodcastRefreshIntervalBox");
            var folderMode = (ComboBox)podcastOptions.FindName("PodcastDownloadFolderModeBox");
            Assert(refresh.SelectedItem?.ToString() == "Co godzinę"
                   && refresh.DisplayMemberPath == "Label"
                   && TextSearch.GetTextPath(refresh) == "Label",
                "Częstotliwość odświeżania podcastu nie ma stabilnej etykiety dla NVDA.");
            Assert(folderMode.SelectedItem?.ToString() == "Własny folder dla tego podcastu"
                   && AutomationProperties.GetName(folderMode)
                        == "Folder pobierania odcinków tego podcastu",
                "Wybór folderu podcastu nie ma czytelnej semantyki dostępności.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            itemOptions?.Close();
            podcastOptions?.Close();
            window?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    try
    {
        Directory.Delete(directory, recursive: true);
    }
    catch (IOException)
    {
    }
    if (failure is not null)
    {
        throw new InvalidOperationException("Test ustawień przetwarzania dźwięku nie powiódł się.", failure);
    }
    Console.WriteLine("OK: dostępne opcje normalizacji, przejścia i ciszy między utworami");
}

static void TestShazamFingerprint()
{
    const int sampleRate = 16_000;
    var samples = new short[sampleRate * 12];
    for (var index = 0; index < samples.Length; index++)
    {
        var sweep = 300d + 1_200d * index / samples.Length;
        samples[index] = (short)(9_000 * Math.Sin(2 * Math.PI * sweep * index / sampleRate)
            + 6_000 * Math.Sin(2 * Math.PI * 880 * index / sampleRate));
    }
    var first = ShazamTrackRecognitionService.CreateFingerprintForTests(samples);
    var second = ShazamTrackRecognitionService.CreateFingerprintForTests(samples);
    Assert(first.SequenceEqual(second), "Podpis akustyczny nie jest deterministyczny.");
    Assert(first.Length > 56, "Podpis akustyczny nie zawiera pików częstotliwości.");
    Assert(BinaryPrimitives.ReadUInt32LittleEndian(first) == 0xCAFE2580,
        "Podpis akustyczny ma nieprawidłowy nagłówek.");
    Assert(BinaryPrimitives.ReadUInt32LittleEndian(first.AsSpan(4)) != 0,
        "Podpis akustyczny nie zawiera sumy kontrolnej.");
    var hash = Convert.ToHexString(SHA256.HashData(first)).ToLowerInvariant();
    Assert(hash == "72f982937a4f5c167b3e2a04e496df69adb3d67fbf4518921d13c9a73e74d51d",
        $"Port podpisu akustycznego odbiega od wyniku ShazamIO: {hash}.");
    Console.WriteLine("OK: lokalny podpis akustyczny do rozpoznawania utworów");
}

static void TestRecognitionSearchLinks()
{
    var entry = new RadioRecognizedTrackSettings
    {
        Title = "Zażółć gęślą",
        Artist = "Wykonawca Testowy"
    };
    var links = new[]
    {
        RecognitionLinks.AppleMusic(entry),
        RecognitionLinks.Spotify(entry),
        RecognitionLinks.Tidal(entry),
        RecognitionLinks.YouTubeMusic(entry),
        RecognitionLinks.Discogs(entry),
        RecognitionLinks.MusicBrainz(entry)
    };
    Assert(links.All(link => Uri.TryCreate(link, UriKind.Absolute, out _)),
        "Eksport rozpoznania zawiera nieprawidłowe łącze wyszukiwania.");
    Assert(links.Distinct(StringComparer.Ordinal).Count() == links.Length,
        "Różne usługi otrzymały to samo łącze wyszukiwania.");
    Assert(links.All(link => !link.Contains(' ')),
        "Zapytanie do katalogu nie zostało prawidłowo zakodowane.");
    Console.WriteLine("OK: łącza rozpoznania do usług i katalogów muzycznych");
}

static void TestRadioPlayerControlName()
{
    // ZGLOSZENIE Michala 17.09.2026: Enter otwiera odtwarzacz radia, a NVDA
    // czytal "Odtwarzacz, 3, Radio internetowe, Odtwarzanie. Wstrzymaj" plus
    // caly spis skrotow. Ma czytac to samo, co sesja WiiM: stacja i utwor.
    Assert(MainWindow.FormatRadioPlayerControlName(
               "Poznań",
               "Nastolatek - Krzysztof Zalewski",
               preparingState: null,
               muted: false,
               recordingState: null)
           == "Poznań, Nastolatek - Krzysztof Zalewski",
        "Odtwarzacz radia nie czyta wzoru „stacja, utwór - wykonawca”.");
    Assert(!MainWindow.FormatRadioPlayerControlName(
                "Poznań",
                "Nastolatek - Krzysztof Zalewski",
                preparingState: null,
                muted: false,
                recordingState: null)
            .Contains("Odtwarzacz", StringComparison.CurrentCultureIgnoreCase),
        "Nazwa przycisku znowu zaczyna się słowem „Odtwarzacz”.");
    Assert(!MainWindow.FormatRadioPlayerControlName(
                "Poznań",
                "Nastolatek - Krzysztof Zalewski",
                preparingState: null,
                muted: false,
                recordingState: null)
            .Contains("Odtwarzanie", StringComparison.CurrentCultureIgnoreCase),
        "Stan odtwarzania nie jest nową informacją i nie może być doklejany.");
    // Stacja podajaca wlasna nazwe jako tytul utworu nie moze byc czytana dwa razy.
    Assert(MainWindow.FormatRadioPlayerControlName(
               "Radio Nowy Świat",
               "  radio nowy świat ",
               preparingState: null,
               muted: false,
               recordingState: null)
           == "Radio Nowy Świat",
        "Powtórzona nazwa stacji jest czytana dwa razy.");
    // Stan dokladamy tylko wtedy, gdy jest nowa informacja.
    Assert(MainWindow.FormatRadioPlayerControlName(
               "Poznań",
               "Nastolatek",
               preparingState: null,
               muted: true,
               recordingState: "nagrywanie")
           == "Poznań, Nastolatek, nagrywanie, wyciszone",
        "Nagrywanie albo wyciszenie zginęło z nazwy przycisku odtwarzania radia.");
    Assert(MainWindow.FormatRadioPlayerControlName(
               "Poznań",
               null,
               preparingState: "Otwieranie",
               muted: false,
               recordingState: null)
           == "Poznań, Otwieranie",
        "Otwieranie stacji nie jest oznajmiane, więc cisza wygląda jak awaria.");
    Console.WriteLine("OK: nazwa odtwarzacza radia dla czytnika ekranu");
}

static void TestWiiMDeviceManagerAccessibility()
{
    Assert(MainWindow.FormatWiiMPlayerControlName(
               "357",
               muted: false)
           == "357",
        "Zmiana strumienia ujawnia w nazwie przycisku pełną nazwę urządzenia albo zbędny kontekst WiiM.");
    Assert(MainWindow.FormatWiiMPlayerControlName(
               "357",
               muted: true)
           == "357, wyciszone",
        "Zwięzła nazwa odtwarzacza WiiM zgubiła istotny stan wyciszenia.");
    Assert(MainWindow.FormatWiiMPlayerControlName(
               "Lublin",
               muted: false)
           == "Lublin",
        "Wywołanie presetu dokleja jego numer albo działanie odtwarzacza zamiast samej nazwy.");

    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            var settings = new WiiMSettings
            {
                SelectedDeviceId = "wiim-salon",
                Devices =
                [
                    new WiiMDeviceSettings
                    {
                        Id = "wiim-salon",
                        Address = "192.168.1.25",
                        DisplayName = "Salon",
                        Model = "WiiM Pro",
                        Firmware = "4.8.7000"
                    }
                ]
            };
            var snapshot = new WiiMDeviceSnapshot(
                new WiiMDeviceInformation("192.168.1.25", "wiim-salon", "Salon", "WiiM Pro", "4.8.7000", 12),
                new WiiMPlaybackInformation("odtwarzanie", "TIDAL Connect", 39, false, TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(4)),
                new WiiMTrackInformation("Utwór", "Wykonawca", "Album", 48000, 24),
                [
                    new WiiMPresetInformation(1, "Radio", "TuneIn", "https://example.test/radio"),
                    new WiiMPresetInformation(6, "Podcast", "WiiM", "https://example.test/podcast")
                ])
            {
                Group = new WiiMGroupInformation(
                    WiiMGroupRole.Leader,
                    "Całe mieszkanie",
                    string.Empty,
                    [new WiiMGroupMemberInformation("Kuchnia", "192.168.1.26", 25, false)],
                    true)
            };
            using var client = new WiiMDeviceClient();
            var window = new WiiMDevicesWindow(
                settings,
                client,
                new WiiMDiscoveryService(),
                new Dictionary<string, WiiMDeviceSnapshot> { ["wiim-salon"] = snapshot });
            try
            {
                var list = (ListBox)window.FindName("DevicesList");
                Assert(list.DisplayMemberPath == "Label" && TextSearch.GetTextPath(list) == "NavigationText",
                    "Lista WiiM nie ma jawnego tekstu dla UI Automation i nawigacji literowej.");
                var row = list.Items.Cast<object>().Single();
                var label = row.GetType().GetProperty("Label")?.GetValue(row)?.ToString() ?? string.Empty;
                Assert(label.Contains("Salon", StringComparison.Ordinal)
                       && label.Contains("aktywne", StringComparison.Ordinal)
                       && label.Contains("TIDAL Connect", StringComparison.Ordinal)
                       && !label.Contains('{')
                       && !label.Contains("WiiMDevice", StringComparison.Ordinal),
                    "Lista WiiM ujawnia techniczną reprezentację obiektu zamiast etykiety użytkowej.");
                Assert(list.SelectedIndex == 0,
                    "Menedżer WiiM nie wybiera zapamiętanego urządzenia przy otwarciu.");
                var details = row.GetType().GetProperty("Details")?.GetValue(row)?.ToString() ?? string.Empty;
                Assert(details.Contains("Multiroom: urządzenie główne grupy", StringComparison.Ordinal)
                       && details.Contains("grupa Całe mieszkanie", StringComparison.Ordinal)
                       && !details.Contains("WiiMGroup", StringComparison.Ordinal),
                    "Szczegóły WiiM nie mają użytkowej informacji o grupie multiroom.");

                var presetWindow = new WiiMDevicePresetsWindow(
                    "Salon",
                    snapshot.Presets,
                    shortcutSlotsByNativePreset: new Dictionary<int, int> { [6] = 2 });
                try
                {
                    var presetList = (ListBox)presetWindow.FindName("PresetList");
                    Assert(presetList.DisplayMemberPath == "Label"
                           && TextSearch.GetTextPath(presetList) == "NavigationText",
                        "Lista presetów WiiM nie ma jawnego tekstu dostępnościowego.");
                    var labels = presetList.Items
                        .Cast<object>()
                        .Select(item => item.GetType().GetProperty("Label")?.GetValue(item)?.ToString() ?? string.Empty)
                        .ToArray();
                    Assert(labels.Length == 12
                           && labels[0].Contains("Radio", StringComparison.Ordinal)
                           && labels[1].Contains("pusty", StringComparison.Ordinal)
                           && labels[5].Contains("skrót Ctrl+Shift+2", StringComparison.Ordinal)
                           && labels.All(value => !value.Contains('{') && !value.Contains("WiiMPreset", StringComparison.Ordinal)),
                        "Lista presetów WiiM ujawnia obiekty techniczne albo ma niepełne etykiety.");
                    presetList.SelectedIndex = 0;
                    Assert(presetWindow.MoveToOccupiedPreset(1)
                           && presetList.SelectedIndex == 5,
                        "Page Down nie przechodzi do następnego zajętego presetu WiiM.");
                    Assert(presetWindow.MoveToOccupiedPreset(-1)
                           && presetList.SelectedIndex == 0,
                        "Page Up nie przechodzi do poprzedniego zajętego presetu WiiM.");
                }
                finally
                {
                    presetWindow.Close();
                }

                var shortcutSelectionWindow = new WiiMDevicePresetsWindow(
                    "Salon",
                    snapshot.Presets,
                    selectForShortcut: true,
                    initialPresetNumber: 6);
                try
                {
                    var presetList = (ListBox)shortcutSelectionWindow.FindName("PresetList");
                    Assert(shortcutSelectionWindow.Title.StartsWith("Wybierz gotowy preset", StringComparison.Ordinal)
                           && presetList.SelectedIndex == 5
                           && AutomationProperties.GetHelpText(presetList).Contains("wyboru skrótu AMC", StringComparison.Ordinal),
                        "Wybór gotowego presetu do lokalnego skrótu nie ma jednoznacznych etykiet dostępnościowych.");
                }
                finally
                {
                    shortcutSelectionWindow.Close();
                }

                var optionWindow = new WiiMOptionWindow(
                    "Wejście urządzenia WiiM",
                    "Wybierz wejście.",
                    [
                        new WiiMOptionChoice("wifi", "Odtwarzanie sieciowe"),
                        new WiiMOptionChoice("optical", "Wejście optyczne")
                    ],
                    "optical");
                try
                {
                    var optionList = (ListBox)optionWindow.FindName("OptionList");
                    Assert(optionList.DisplayMemberPath == "Label"
                           && TextSearch.GetTextPath(optionList) == "NavigationText"
                           && optionList.SelectedIndex == 1,
                        "Lista opcji WiiM nie ma stabilnego tekstu albo bieżącego wyboru.");
                    Assert(optionList.Items.Cast<object>().All(item =>
                            item.ToString() is { } value
                            && !value.Contains('{')
                            && !value.Contains("WiiMOptionChoice", StringComparison.Ordinal)),
                        "Lista opcji WiiM ujawnia techniczną reprezentację obiektu.");
                }
                finally
                {
                    optionWindow.Close();
                }
            }
            finally
            {
                window.Close();
            }
        }
        catch (Exception exception)
        {
            failure = exception;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null)
        throw new InvalidOperationException("Test dostępności menedżera WiiM nie powiódł się.", failure);
    Console.WriteLine("OK: dostępny menedżer urządzeń WiiM");
}

static void TestAccessiblePlaybackStatusStrip()
{
    using var status = new AccessiblePlaybackStatusStrip
    {
        AccessibleRole = System.Windows.Forms.AccessibleRole.StatusBar
    };
    var label = new System.Windows.Forms.ToolStripStatusLabel
    {
        AccessibleRole = System.Windows.Forms.AccessibleRole.StaticText
    };
    status.Items.Add(label);
    status.SpokenText = "AAC, 192 kb/s, odtwarzanie, Radio 357";
    status.CreateControl();

    Assert(status.AccessibilityObject.Role == System.Windows.Forms.AccessibleRole.StatusBar,
        "Kontrolka nie udostępnia roli paska stanu.");
    Assert(label.AccessibilityObject.Role == System.Windows.Forms.AccessibleRole.StaticText,
        "Element paska nie udostępnia roli tekstu statycznego.");
    Assert(label.AccessibilityObject.Name == status.SpokenText,
        "Element paska nie udostępnia aktualnej treści jako swojej nazwy.");
    Assert(status.AccessibilityObject.GetChildCount() == 1,
        "Pasek stanu nie udostępnia dokładnie jednego tekstowego dziecka.");
    Assert(status.AccessibilityObject.GetChild(0)?.Name == status.SpokenText,
        "Tekst paska nie jest osiągalny przez standardowe drzewo dostępności.");
    // NVDA api.getStatusBarText combines the bar name with every child's
    // name/value. Read those real accessibility objects, not a source string.
    foreach (var text in new[]
    {
        "pauza, 0:17 z 2:46, Mirafiori, Spotify — Librespot",
        "odtwarzanie, 0:18 z 2:46, Mirafiori, Spotify",
        "AAC, 192 kb/s, odtwarzanie, Radio 357"
    })
    {
        status.SpokenText = text;
        var parts = new List<string>();
        var accessible = status.AccessibilityObject;
        if (!string.IsNullOrWhiteSpace(accessible.Name)) parts.Add(accessible.Name);
        for (var index = 0; index < accessible.GetChildCount(); index++)
        {
            var child = accessible.GetChild(index);
            if (!string.IsNullOrWhiteSpace(child?.Name)) parts.Add(child.Name);
            if (!string.IsNullOrWhiteSpace(child?.Value)) parts.Add(child.Value);
        }
        var spoken = string.Join(" ", parts);
        Assert(spoken == text, "NVDA otrzymuje treść paska więcej niż raz: " + spoken);
        Assert(label.Text == text, "Zmiana dostępności usunęła widoczny tekst paska.");
        Assert(!status.TabStop, "Aktualizacja paska nie może przejmować tabulacji.");
    }
    Console.WriteLine("OK: standardowy pasek stanu udostępnia aktualną treść dokładnie raz");
}

static void TestRadioPresetAccessibleLabels()
{
    var preset10 = new AccessibleMediaController.Windows.RadioPresetChoice(
        10, "10", "0", "station-10", "Radio Dziesięć", "https://example.invalid/10");
    var preset11 = new AccessibleMediaController.Windows.RadioPresetChoice(
        11, "11", "minus", null, null, null);
    var preset12 = new AccessibleMediaController.Windows.RadioPresetChoice(
        12, "12", "znak równości", "station-12", "Radio Dwanaście", "https://example.invalid/12");

    Assert(preset10.Label == "Preset numer 10, klawisz 0, skrót Ctrl+Shift+0 — Radio Dziesięć",
        "Preset 10 nie rozróżnia numeru miejsca od klawisza 0.");
    Assert(preset11.Label.StartsWith("Preset numer 11, klawisz minus, skrót Ctrl+Shift+minus", StringComparison.Ordinal),
        "Preset 11 nie ma jednoznacznej etykiety dostępnościowej.");
    Assert(preset12.Label.StartsWith("Preset numer 12, klawisz znak równości, skrót Ctrl+Shift+znak równości", StringComparison.Ordinal),
        "Preset 12 nie ma jednoznacznej etykiety dostępnościowej.");
    Assert(preset10.ToString() == preset10.Label,
        "Preset nie udostępnia użytkowej etykiety jako tekstu awaryjnego.");
    Console.WriteLine("OK: jednoznaczne etykiety presetów 10–12");
}

static void TestRadioPresetKeyboardMap()
{
    Assert(RadioPresetKeyMap.TryGetSlot(Key.D5, out var slot5) && slot5 == 5,
        "Klawisz 5 nie wskazuje presetu 5.");
    Assert(RadioPresetKeyMap.TryGetSlot(Key.D0, out var slot0) && slot0 == 10,
        "Klawisz 0 nie wskazuje wewnętrznego miejsca 10.");
    Assert(RadioPresetKeyMap.TryGetSlotFromVirtualKey(0x30, out var rawSlot0) && rawSlot0 == 10,
        "Surowy komunikat klawisza 0 nie wskazuje wewnętrznego miejsca 10.");
    Assert(RadioPresetKeyMap.TryGetSlot(Key.OemMinus, out var slotMinus) && slotMinus == 11,
        "Klawisz minus nie wskazuje presetu 11.");
    Assert(RadioPresetKeyMap.TryGetSlot(Key.OemPlus, out var slotEquals) && slotEquals == 12,
        "Klawisz znaku równości nie wskazuje presetu 12.");
    Assert(RadioPresetKeyMap.DirectShortcutLabel(10) == "0",
        "Bezpośredni skrót Ctrl+Shift+0 nie ma użytkowej etykiety Preset 0.");
    Console.WriteLine("OK: mapowanie klawiszy listy i bezpośrednich presetów");
}

static void TestMainWindowDigitShortcutRouting()
{
    var presetZero = MainWindowShortcutRouter.ResolveDigit(
        Key.D0,
        ModifierKeys.Control | ModifierKeys.Shift,
        presetsAvailable: true);
    Assert(
        presetZero.Kind == MainWindowDigitShortcutKind.Preset && presetZero.Slot == 10,
        "Ctrl+Shift+0 został błędnie skierowany do listy sesji zamiast presetu 0.");

    var sessions = MainWindowShortcutRouter.ResolveDigit(
        Key.D0,
        ModifierKeys.Control,
        presetsAvailable: true);
    Assert(
        sessions.Kind == MainWindowDigitShortcutKind.SessionList,
        "Ctrl+0 przestał otwierać listę sesji.");

    var noShiftLeak = MainWindowShortcutRouter.ResolveDigit(
        Key.D0,
        ModifierKeys.Control | ModifierKeys.Shift,
        presetsAvailable: false);
    Assert(
        noShiftLeak.Kind == MainWindowDigitShortcutKind.None,
        "Ctrl+Shift+0 nie może zostać zdegradowany do Ctrl+0.");
    Assert(
        GlobalPrefixService.IsFocusedDirectShortcutCandidate(
            KeyChord.Parse("Ctrl+Shift+0")),
        "Niskopoziomowa ochrona nie rozpoznaje Ctrl+Shift+0.");
    Assert(
        !GlobalPrefixService.IsFocusedDirectShortcutCandidate(
            KeyChord.Parse("Ctrl+0")),
        "Niskopoziomowa ochrona nie może przejąć Ctrl+0 przeznaczonego dla listy sesji.");
    Assert(
        MainWindowShortcutRouter.IsSessionListShortcut(
            Key.S,
            ModifierKeys.Control | ModifierKeys.Shift),
        "Ctrl+Shift+S nie otwiera listy sesji.");
    Assert(
        MainWindowShortcutRouter.ResolveAudioOutputSelection(Key.A, ModifierKeys.Shift)
            == CommandIds.SelectAudioOutput
        && MainWindowShortcutRouter.ResolveAudioOutputSelection(Key.F11, ModifierKeys.None) is null
        && MainWindowShortcutRouter.ResolveAudioOutputSelection(
            Key.A,
            ModifierKeys.Control | ModifierKeys.Shift) is null,
        "Shift+A nie wybiera urządzenia audio bieżącej sesji albo przejmuje błędny skrót.");
    Assert(
        MainWindowShortcutRouter.ResolveOpenData(Key.O, ModifierKeys.Control, "wiim")
            == CommandIds.ViewWiiMNetworkStreams
        && MainWindowShortcutRouter.ResolveOpenData(
            Key.O,
            ModifierKeys.Control | ModifierKeys.Shift,
            "wiim") == CommandIds.ImportWiiMNetworkStreams,
        "Ctrl+O i Ctrl+Shift+O nie otwierają odpowiednio zapisanych strumieni WiiM i importu playlisty.");
    Assert(
        MainWindowShortcutRouter.ResolveOpenData(Key.O, ModifierKeys.Control, "local")
            == CommandIds.OpenLocalFiles
        && MainWindowShortcutRouter.ResolveOpenData(
            Key.O,
            ModifierKeys.Control | ModifierKeys.Shift,
            "local") == CommandIds.OpenLocalFolder
        && MainWindowShortcutRouter.ResolveOpenData(Key.O, ModifierKeys.Control, "radio")
            == CommandIds.ImportRadioPlaylist
        && MainWindowShortcutRouter.ResolveOpenData(Key.O, ModifierKeys.Control, "podcasts")
            == CommandIds.ImportPodcastOpml,
        "Skróty Ctrl+O pozostałych sesji zmieniły znaczenie po korekcie WiiM.");
    Assert(
        MainWindowShortcutRouter.ResolveChapterList(
            Key.B,
            ModifierKeys.Control | ModifierKeys.Alt,
            itemContext: true,
            textEditing: false,
            menuActive: false) == CommandIds.ViewChapters,
        "Ctrl+Alt+B nie otwiera rozdziałów zaznaczonego elementu.");
    Assert(
        MainWindowShortcutRouter.ResolveChapterList(
            Key.B,
            ModifierKeys.Control | ModifierKeys.Alt,
            itemContext: false,
            textEditing: false,
            menuActive: false) is null
        && MainWindowShortcutRouter.ResolveChapterList(
            Key.B,
            ModifierKeys.Control | ModifierKeys.Alt,
            itemContext: true,
            textEditing: true,
            menuActive: false) == CommandIds.ViewChapters
        && MainWindowShortcutRouter.ResolveChapterList(
            Key.B,
            ModifierKeys.Control | ModifierKeys.Alt,
            itemContext: true,
            textEditing: false,
            menuActive: true) is null,
        "Ctrl+Alt+B ma odzyskiwać listę rozdziałów również po wycieku fokusu do filtra, ale nie w menu ani bez elementu multimedialnego.");
    Assert(
        MainWindowShortcutRouter.ResolveChapterNavigation(
            Key.Left,
            ModifierKeys.Control | ModifierKeys.Shift,
            playerActive: true,
            menuActive: false) == CommandIds.PreviousChapter
        && MainWindowShortcutRouter.ResolveChapterNavigation(
            Key.Right,
            ModifierKeys.Control | ModifierKeys.Shift,
            playerActive: true,
            menuActive: false) == CommandIds.NextChapter
        && MainWindowShortcutRouter.ResolveChapterNavigation(
            Key.PageDown,
            ModifierKeys.Control | ModifierKeys.Alt,
            playerActive: true,
            menuActive: false) == CommandIds.NextChapter
        && MainWindowShortcutRouter.ResolveChapterNavigation(
            Key.Right,
            ModifierKeys.Control | ModifierKeys.Shift,
            playerActive: false,
            menuActive: false) is null,
        "Nawigacja po rozdziałach nie działa globalnie w otwartym odtwarzaczu albo wycieka poza niego.");
    Assert(
        GlobalPrefixService.IsFocusedDirectShortcutCandidate(
            KeyChord.Parse("Ctrl+Shift+S")),
        "Niskopoziomowa obsługa nie rozpoznaje Ctrl+Shift+S.");
    Assert(
        !MainWindowShortcutRouter.IsSessionListShortcut(Key.S, ModifierKeys.Control),
        "Ctrl+S nie może zostać przejęte jako lista sesji.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D1, ModifierKeys.Alt, "radio", "Biblioteka")
            == CommandIds.SortCollectionByAdded,
        "Alt+1 nie wybiera kolejności dodania w Bibliotece radia.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D2, ModifierKeys.Alt, "radio", "Biblioteka")
            == CommandIds.SortCollectionAlphabetically,
        "Alt+2 nie wybiera alfabetu w Bibliotece radia.");
    // ZGLOSZENIE Michala 16.09.2026: Alt+R, Alt+Shift+R i Ctrl+I sa WSPOLNE i
    // dostepne ze WSZYSTKICH sesji AMC, wiec routing nie zalezy juz od sesji, a
    // od przelacznika Ustawien. Polityka mieszka w Core i ma wlasny pomiar
    // (TransientPreviewNavigationTests), a faktyczne handlery okna mierzy
    // TransientPreviewShortcutTests. Tutaj pilnujemy tylko odwzorowania skrotu
    // na polecenie, zeby trzy skroty nie rozjechaly sie miedzy warstwami.
    Assert(
        TransientPreviewPolicy.ToCommandId(TransientPreviewKind.ActiveRadioRecordings)
            == CommandIds.ViewActiveRadioRecordings
        && TransientPreviewPolicy.ToCommandId(TransientPreviewKind.RecordedRadioFiles)
            == CommandIds.ViewRecordedRadioFiles
        && TransientPreviewPolicy.ToCommandId(TransientPreviewKind.PodcastInbox)
            == CommandIds.ViewPodcastInbox,
        "Odwzorowanie wspólnych podglądów na polecenia rozjechało się między warstwami.");
    Assert(
        TransientPreviewPolicy.IsAvailable(
            TransientPreviewKind.ActiveRadioRecordings, "tidal", globalPreviews: true)
        && TransientPreviewPolicy.IsAvailable(
            TransientPreviewKind.PodcastInbox, "local", globalPreviews: true)
        && TransientPreviewPolicy.IsAvailable(
            TransientPreviewKind.RecordedRadioFiles, "spotify", globalPreviews: true),
        "Wspólne podglądy nie są dostępne ze wszystkich sesji przy włączonym przełączniku.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D3, ModifierKeys.Alt, "radio", "Biblioteka")
            == CommandIds.SortCollectionCustom,
        "Alt+3 nie wybiera kolejności własnej w Bibliotece radia.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D1, ModifierKeys.Alt, "local", "Multimedia")
            == CommandIds.ViewFolders
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D2, ModifierKeys.Alt, "local", "Multimedia")
            == CommandIds.ViewAllLocalFiles
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D3, ModifierKeys.Alt, "local", "Multimedia")
            == CommandIds.ViewCustomLocalOrder,
        "Alt+1–3 utraciły dotychczasowe znaczenia w Plikach lokalnych.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D1, ModifierKeys.Alt, "local", "Ulubione")
            == CommandIds.SortCollectionByAdded
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D2, ModifierKeys.Alt, "podcasts", "Ulubione")
            == CommandIds.SortCollectionAlphabetically
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D3, ModifierKeys.Alt, "tidal", "Ulubione")
            == CommandIds.SortCollectionCustom,
        "Alt+1–3 nie mają wspólnej semantyki w Ulubionych różnych sesji.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D1, ModifierKeys.Alt, "tidal", "TIDAL:albums:album-1")
            == CommandIds.SortCollectionByAdded
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D2, ModifierKeys.Alt, "tidal", "TIDAL:playlists:playlist-1")
            == CommandIds.SortCollectionAlphabetically
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D3, ModifierKeys.Alt, "tidal", "Playlisty")
            == CommandIds.SortCollectionCustom,
        "Alt+1–3 nie są dostępne w albumach i playlistach TIDAL.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D2, ModifierKeys.Alt, "radio", "Nagrywane") is null
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D2, ModifierKeys.None, "radio", "Biblioteka") is null,
        "Sortowanie przeniknęło do list tymczasowych albo zwykłych cyfr.");
    Assert(
        MainWindowShortcutRouter.ResolveNumberedView(Key.D1, ModifierKeys.Alt, "podcasts", "Nowe odcinki")
            == CommandIds.SortCollectionByAdded
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D2, ModifierKeys.Alt, "podcasts", "Nowe odcinki")
            == CommandIds.SortCollectionAlphabetically
        && MainWindowShortcutRouter.ResolveNumberedView(Key.D3, ModifierKeys.Alt, "podcasts", "Nowe odcinki")
            == CommandIds.SortCollectionCustom,
        "Alt+1–3 nie sortują automatycznej skrzynki Podcastów.");
    Assert(
        MainWindowNavigationPolicy.IsTransientRadioView("radio", "Nagrywane")
        && !MainWindowNavigationPolicy.IsTransientRadioView("radio", "Biblioteka")
        && !MainWindowNavigationPolicy.IsTransientRadioView("local", "Nagrywane"),
        "Polityka Escape nie rozpoznaje tymczasowego widoku Nagrywane w Radiu.");
    Assert(
        MainWindowNavigationPolicy.ShouldPreservePlaybackContext(true, "Historia odtwarzania")
        && MainWindowNavigationPolicy.ShouldPreservePlaybackContext(false, "Zakładki")
        && !MainWindowNavigationPolicy.ShouldPreservePlaybackContext(false, "Historia odtwarzania")
        && !MainWindowNavigationPolicy.ShouldPreservePlaybackContext(false, "Ulubione"),
        "Jawne odtworzenie z Ctrl+H nie zastępuje starego kontekstu Page Up i Page Down.");
    Assert(
        MainWindowShortcutRouter.ResolveRadioRecordingBookmark(
            Key.B,
            ModifierKeys.None,
            recordingContext: true) == CommandIds.AddBookmark
        && MainWindowShortcutRouter.ResolveRadioRecordingBookmark(
            Key.B,
            ModifierKeys.Shift,
            recordingContext: true) == CommandIds.AddNamedBookmark,
        "B i Shift+B nie wybierają szybkiej oraz nazwanej zakładki nagrania.");
    Assert(
        MainWindowShortcutRouter.ResolveRadioRecordingBookmark(
            Key.B,
            ModifierKeys.Control,
            recordingContext: true) is null
        && MainWindowShortcutRouter.ResolveRadioRecordingBookmark(
            Key.B,
            ModifierKeys.None,
            recordingContext: false) is null,
        "Skróty zakładek nagrania przejmują nieprawidłowy modyfikator albo kontekst.");
    Console.WriteLine("OK: skróty sesji, trwałe i tymczasowe widoki Radia oraz B i Shift+B nagrywanego pliku");
}

static void TestPlayerAudioProcessingKeyboardMap()
{
    Assert(
        MainWindowShortcutRouter.ResolveNewItem(Key.N, ModifierKeys.Control, "radio")
            == CommandIds.AddRadioStation
        && MainWindowShortcutRouter.ResolveNewItem(Key.N, ModifierKeys.Control, "podcasts")
            == CommandIds.AddPodcast
        && MainWindowShortcutRouter.ResolveNewItem(Key.N, ModifierKeys.Control, "wiim")
            == CommandIds.AddWiiMNetworkStream,
        "Ctrl+N nie wybiera nowego elementu właściwego dla aktywnej sesji.");
    Assert(
        MainWindowShortcutRouter.ResolveNewItem(Key.N, ModifierKeys.Control, "local") is null
        && MainWindowShortcutRouter.ResolveNewItem(Key.N, ModifierKeys.None, "radio") is null,
        "Nowy element przejmuje Ctrl+N w nieobsługiwanej sesji albo samą literę N.");

    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessing(
            Key.N,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) == CommandIds.ToggleLoudnessNormalization,
        "Shift+N nie przełącza normalizacji w obsługiwanym odtwarzaczu.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessing(
            Key.T,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) == CommandIds.ToggleSmoothTrackTransitions,
        "Shift+T nie przełącza łagodnych przejść w obsługiwanym odtwarzaczu.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessing(
            Key.C,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) == CommandIds.CycleInterTrackSilence,
        "Shift+C nie przechodzi przez czasy ciszy w obsługiwanym odtwarzaczu.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessing(
            Key.N,
            ModifierKeys.None,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) is null,
        "N bez Shifta nie może zmieniać normalizacji.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessing(
            Key.N,
            ModifierKeys.Shift,
            playerActive: false,
            PlaybackAudioProcessingCapabilities.All) is null,
        "Shift+N nie może zmieniać normalizacji poza odtwarzaczem.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessing(
            Key.N,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.None) is null,
        "Niewspierany adapter nie może udawać normalizacji.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessing(
            Key.T,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.LoudnessNormalization) is null,
        "Adapter obsługujący tylko normalizację nie może udawać przejść.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessingFromVirtualKey(
            0x4E,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) == CommandIds.ToggleLoudnessNormalization,
        "Surowy komunikat Shift+N nie przełącza normalizacji przed obsługą klawisza dostępu WPF.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessingFromVirtualKey(
            0x54,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) == CommandIds.ToggleSmoothTrackTransitions,
        "Surowy komunikat Shift+T nie przełącza przejść przed obsługą klawisza dostępu WPF.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessingFromVirtualKey(
            0x43,
            ModifierKeys.Shift,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) == CommandIds.CycleInterTrackSilence,
        "Surowy komunikat Shift+C nie zmienia ciszy przed obsługą klawisza dostępu WPF.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerAudioProcessingFromVirtualKey(
            0x43,
            ModifierKeys.None,
            playerActive: true,
            PlaybackAudioProcessingCapabilities.All) is null,
        "Surowe C bez Shifta nie może zostać przejęte jako opcja dźwięku.");
    Console.WriteLine("OK: Shift+N, Shift+T i Shift+C są chronione przed klawiszami dostępu WPF i zależą od możliwości toru");
}

static void TestPlayerVolumeKeyboardMap()
{
    Assert(
        MainWindowShortcutRouter.ResolvePlayerVolume(
            Key.Up,
            ModifierKeys.None,
            playerActive: true) == CommandIds.VolumeUp5
        && MainWindowShortcutRouter.ResolvePlayerVolume(
            Key.Down,
            ModifierKeys.None,
            playerActive: true) == CommandIds.VolumeDown5,
        "Zwykłe strzałki góra i dół nie regulują głośności odtwarzacza o 5%.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerVolume(
            Key.Up,
            ModifierKeys.Shift,
            playerActive: true) == CommandIds.VolumeUp1
        && MainWindowShortcutRouter.ResolvePlayerVolume(
            Key.Down,
            ModifierKeys.Shift,
            playerActive: true) == CommandIds.VolumeDown1,
        "Shift ze strzałkami góra i dół nie reguluje głośności odtwarzacza o 1%.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerVolumeFromVirtualKey(
            0x26,
            ModifierKeys.None,
            playerActive: true) == CommandIds.VolumeUp5
        && MainWindowShortcutRouter.ResolvePlayerVolumeFromVirtualKey(
            0x28,
            ModifierKeys.Shift,
            playerActive: true) == CommandIds.VolumeDown1,
        "Surowe komunikaty strzałek nie są chronione przed utratą fokusa WPF lub przejęciem przez czytnik ekranu.");
    Assert(
        MainWindowShortcutRouter.ResolvePlayerVolume(
            Key.Up,
            ModifierKeys.None,
            playerActive: false) is null
        && MainWindowShortcutRouter.ResolvePlayerVolume(
            Key.Left,
            ModifierKeys.None,
            playerActive: true) is null,
        "Regulacja głośności przejmuje klawisze poza odtwarzaczem albo niewłaściwą strzałkę.");
    Console.WriteLine("OK: strzałki głośności odtwarzacza działają także na granicy komunikatów okna");
}

static void TestPlaylistPresentation()
{
    var finite = new[]
    {
        new MediaItem { Id = "1", Title = "Pierwszy", Kind = MediaItemKind.Track, Duration = TimeSpan.FromMinutes(20) },
        new MediaItem { Id = "2", Title = "Drugi", Kind = MediaItemKind.Track, Duration = TimeSpan.FromMinutes(25) }
    };
    Assert(
        PlaylistPresentation.BuildLabel("Biskup", 2, 2, finite)
            == "Biskup, 2 elementy, łączny czas 45 min 0 s",
        "Playlista plików nie podaje łącznego czasu.");
    Assert(
        PlaylistPresentation.BuildQueueLabel(finite)
            == "Kolejka, 2 elementy, łączny czas 45 min 0 s",
        "Zwykła Kolejka nie powinna mówić, że zawiera zero elementów jako następne.");
    finite[1].IsPlayNext = true;
    Assert(
        PlaylistPresentation.BuildQueueLabel(finite)
            == "Kolejka, 2 elementy, łączny czas 45 min 0 s, jako następne 1 element",
        "Kolejka nie odróżnia rzeczywiście ustawionych elementów jako następne.");

    var live = new[]
    {
        new MediaItem { Id = "radio-1", Title = "Pierwsza", Kind = MediaItemKind.Station },
        new MediaItem { Id = "radio-2", Title = "Druga", Kind = MediaItemKind.Station }
    };
    Assert(
        PlaylistPresentation.BuildLabel("Radia", 2, 2, live)
            == "Radia, 2 elementy, transmisje na żywo",
        "Playlista radia błędnie sugeruje skończony czas trwania.");
    Console.WriteLine("OK: czas playlisty i jawna playlista transmisji na żywo");
}

static void TestGuardDoesNotBlockPositionReads()
{
    using var inner = new BlockingWaveStream();
    using var guarded = new GuardedWaveStream(inner, "blokujacy-test.wav");
    var readTask = Task.Run(() => guarded.Read(new byte[4_096], 0, 4_096));
    Assert(inner.ReadStarted.Wait(TimeSpan.FromSeconds(1)), "Testowy dekoder nie rozpoczął odczytu.");

    var stopwatch = Stopwatch.StartNew();
    _ = guarded.Position;
    stopwatch.Stop();
    Assert(stopwatch.Elapsed < TimeSpan.FromMilliseconds(100),
        "Odczyt pozycji czekał na zablokowany dekoder.");
    Assert(guarded.IsReadStalled(TimeSpan.Zero), "Nie wykryto zatrzymanego odczytu dekodera.");

    inner.AllowReadToFinish.Set();
    Assert(readTask.Wait(TimeSpan.FromSeconds(1)), "Nie zakończono testowego odczytu.");
    Console.WriteLine("OK: nadzór dekodera nie blokuje odczytu pozycji");
}

static void TestGuardRejectsAbsurdDuration()
{
    using var inner = new FixedDurationWaveStream(TimeSpan.FromDays(366));
    try
    {
        using var _ = new GuardedWaveStream(inner, "nieprawidlowa-dlugosc.wav");
        throw new InvalidOperationException("Zaakceptowano absurdalny czas trwania pliku.");
    }
    catch (InvalidDataException)
    {
        Console.WriteLine("OK: odrzucono absurdalny czas trwania dla wspólnej ścieżki formatów");
    }
}

static void TestManagedMp3Fallback()
{
    const int frameLength = 417;
    const int frameCount = 12;
    var path = Path.Combine(
        Path.GetTempPath(),
        $"amc-managed-fallback-{Guid.NewGuid():N}.mp3");
    try
    {
        byte[] frameHeader = [0xFF, 0xFB, 0x90, 0x00];
        var data = new byte[frameLength * frameCount];
        for (var frame = 0; frame < frameCount; frame++)
        {
            frameHeader.CopyTo(data, frame * frameLength);
        }
        File.WriteAllBytes(path, data);

        var builder = new Mp3FileReader.FrameDecompressorBuilder(
            waveFormat => new Mp3FrameDecompressor(waveFormat));
        using var decoder = new Mp3FileReaderBase(path, builder);
        using var reader = new WaveChannel32(decoder) { PadWithZeroes = false };
        using var guarded = new GuardedWaveStream(reader, path);
        Assert(
            guarded.WaveFormat.Encoding == WaveFormatEncoding.IeeeFloat
                && guarded.WaveFormat.BitsPerSample == 32,
            "Awaryjny dekoder nie został znormalizowany do bezpiecznych próbek float.");
        Assert(guarded.WaveFormat.SampleRate == 44_100, "Awaryjny dekoder podał złą częstotliwość.");
        Assert(guarded.TotalTime > TimeSpan.Zero, "Awaryjny dekoder nie podał czasu MP3.");
        var buffer = new byte[Math.Min(guarded.WaveFormat.AverageBytesPerSecond, 16_384)];
        Assert(guarded.Read(buffer, 0, buffer.Length) > 0, "Awaryjny dekoder nie zwrócił próbek.");
        guarded.CurrentTime = TimeSpan.FromTicks(guarded.TotalTime.Ticks / 2);
        Assert(guarded.Read(buffer, 0, buffer.Length) > 0,
            "Awaryjny dekoder nie odczytał danych po przewinięciu do środka MP3.");
        var nearEnd = guarded.TotalTime - TimeSpan.FromMilliseconds(100);
        guarded.CurrentTime = nearEnd > TimeSpan.Zero ? nearEnd : TimeSpan.Zero;
        Assert(guarded.Read(buffer, 0, buffer.Length) > 0,
            "Awaryjny dekoder nie obsłużył przewinięcia w pobliże końca MP3.");

        var sanitizedPath = Path.Combine(
            Path.GetTempPath(),
            $"amc-sanitized-mp3-{Guid.NewGuid():N}.mp3");
        try
        {
            var unusual = new byte[37 + data.Length];
            Array.Fill<byte>(unusual, 0x55, 0, 37);
            data.CopyTo(unusual, 37);
            File.WriteAllBytes(sanitizedPath, unusual);
            var unusualProbe = AccessibleMediaController.Core.LocalMedia.Mp3StructureProbe.Probe(
                sanitizedPath);
            Assert(
                WindowsMediaOutput.ShouldPreferManagedMp3ForPlayback(
                    allowManagedMp3Fallback: true,
                    mayRequireRemoteAccess: false,
                    unusualProbe),
                "Nietypowy, dostępny lokalnie MP3 nie wybiera od razu odpornego dekodera z indeksem ramek.");
            Assert(
                !WindowsMediaOutput.ShouldPreferManagedMp3ForPlayback(
                    allowManagedMp3Fallback: true,
                    mayRequireRemoteAccess: true,
                    unusualProbe),
                "Plik wymagający pobierania z chmury został skierowany do pełnego indeksowania przed pobraniem.");
            var result = WindowsMediaOutput.TryReadMetadataAsync(
                    sanitizedPath,
                    TimeSpan.FromSeconds(3))
                .GetAwaiter()
                .GetResult();
            Assert(result.Success && !result.TimedOut, "Oczyszczony strumień MP3 nie został zdekodowany.");
        }
        finally
        {
            if (File.Exists(sanitizedPath)) File.Delete(sanitizedPath);
        }
        Console.WriteLine("OK: zarządzany dekoder awaryjny MP3");
    }
    finally
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

static void TestWaveMetadataAndDamagedContainers()
{
    var directory = Path.Combine(
        Path.GetTempPath(),
        $"amc-format-resilience-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    try
    {
        var wavePath = Path.Combine(directory, "valid.wav");
        using (var writer = new WaveFileWriter(wavePath, new WaveFormat(44_100, 16, 2)))
        {
            writer.Write(new byte[44_100 * 2 * 2 / 10]);
        }
        Assert(
            WindowsMediaOutput.TryReadMetadata(wavePath, out var duration, out var sampleRate),
            "Nie odczytano prawidłowego WAV.");
        Assert(duration > TimeSpan.Zero && sampleRate == 44_100, "WAV podał błędne parametry.");

        var damagedFiles = new Dictionary<string, byte[]>
        {
            ["cut.wav"] = "RIFF\0\0\0\0WAVE"u8.ToArray(),
            ["cut.flac"] = "fLaC\0\0\0\0"u8.ToArray(),
            ["cut.ogg"] = "OggS\0\0\0\0"u8.ToArray()
        };
        foreach (var (name, bytes) in damagedFiles)
        {
            var path = Path.Combine(directory, name);
            File.WriteAllBytes(path, bytes);
            var stopwatch = Stopwatch.StartNew();
            var result = WindowsMediaOutput.TryReadMetadataAsync(path, TimeSpan.FromSeconds(2))
                .GetAwaiter()
                .GetResult();
            stopwatch.Stop();
            Assert(!result.Success, $"Zaakceptowano ucięty kontener: {name}.");
            Assert(stopwatch.Elapsed < TimeSpan.FromSeconds(3), $"Ucięty kontener zablokował test: {name}.");
        }
        Console.WriteLine("OK: prawidłowy WAV i bezpieczne odrzucanie uciętych kontenerów");
    }
    finally
    {
        Directory.Delete(directory, true);
    }
}

static void TestLocalVideoAudioExtraction()
{
    var ffmpeg = FfmpegRadioWaveProvider.FindExecutable();
    if (ffmpeg is null)
    {
        Console.WriteLine("POMINIĘTO: próba lokalnego MP4 wymaga FFmpeg do utworzenia pliku testowego");
        return;
    }

    var path = Path.Combine(Path.GetTempPath(), $"amc-video-audio-{Guid.NewGuid():N}.mp4");
    try
    {
        var start = new ProcessStartInfo
        {
            FileName = ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
        {
            "-nostdin", "-hide_banner", "-loglevel", "error", "-y",
            "-f", "lavfi", "-i", "color=c=black:s=160x90:d=1",
            "-f", "lavfi", "-i", "sine=frequency=440:duration=1:sample_rate=48000",
            "-shortest", "-c:v", "mpeg4", "-c:a", "aac", "-b:a", "128k", path
        })
        {
            start.ArgumentList.Add(argument);
        }
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Nie uruchomiono generatora MP4.");
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit(15_000);
        Assert(process.HasExited && process.ExitCode == 0, $"Nie utworzono MP4: {error}");
        Assert(LocalAudioFileDiscovery.IsAudioFile(path), "MP4 nie trafił do lokalnych multimediów.");
        Assert(LocalAudioFileDiscovery.IsVideoFile(path), "MP4 nie został rozpoznany jako kontener wideo.");
        Assert(
            WindowsMediaOutput.TryReadMetadata(path, out var duration, out var sampleRate),
            "Nie odczytano ścieżki audio z MP4.");
        Assert(duration > TimeSpan.Zero && sampleRate == 48_000, "MP4 podał nieprawidłowe parametry audio.");
        Console.WriteLine("OK: lokalny MP4 jest odtwarzany jako ścieżka audio");
    }
    finally
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

static void TestLocalTransportStreamRecovery()
{
    var ffmpeg = FfmpegRadioWaveProvider.FindExecutable();
    if (ffmpeg is null)
    {
        Console.WriteLine("POMINIĘTO: próba odzyskiwania TS wymaga FFmpeg");
        return;
    }

    var directory = Path.Combine(
        Path.GetTempPath(),
        $"amc-ts-recovery-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var tsPath = Path.Combine(directory, "transmisja.ts");
    var partialPath = Path.Combine(directory, "transmisja.part");
    try
    {
        var start = new ProcessStartInfo
        {
            FileName = ffmpeg,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        foreach (var argument in new[]
        {
            "-nostdin", "-hide_banner", "-loglevel", "error", "-y",
            "-f", "lavfi", "-i", "color=c=black:s=160x90:d=2",
            "-f", "lavfi", "-i", "sine=frequency=440:duration=2:sample_rate=48000",
            "-shortest", "-c:v", "mpeg4", "-c:a", "aac", "-b:a", "128k",
            "-f", "mpegts", tsPath
        })
        {
            start.ArgumentList.Add(argument);
        }
        using (var process = Process.Start(start)
            ?? throw new InvalidOperationException("Nie uruchomiono generatora TS."))
        {
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit(15_000);
            Assert(process.HasExited && process.ExitCode == 0, $"Nie utworzono TS: {error}");
        }

        Assert(
            FfmpegLocalAudioWaveStream.TryOpen(tsPath, out var transportReader),
            "Odporny dekoder nie otworzył gotowego TS.");
        using (transportReader)
        {
            Assert(transportReader.TotalTime > TimeSpan.FromSeconds(1),
                "TS ma nieprawidłowy czas.");
            var buffer = new byte[32_768];
            Assert(transportReader.Read(buffer, 0, buffer.Length) > 0,
                "TS nie zwrócił dźwięku.");
            transportReader.CurrentTime = TimeSpan.FromMilliseconds(750);
            Assert(transportReader.Read(buffer, 0, buffer.Length) > 0,
                "Nie udało się przewinąć ścieżki audio TS.");
        }

        File.Copy(tsPath, partialPath);
        using (var partial = new FileStream(partialPath, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            partial.SetLength(Math.Max(188, partial.Length - 188 * 7));
        }
        Assert(
            FfmpegLocalAudioWaveStream.TryOpen(partialPath, out var partialReader),
            "Odporny dekoder nie otworzył ręcznie wskazanego pliku PART.");
        using (partialReader)
        {
            var buffer = new byte[32_768];
            Assert(partialReader.Read(buffer, 0, buffer.Length) > 0,
                "Niedokończony plik PART nie zwrócił dostępnego dźwięku.");
        }
        Console.WriteLine("OK: odporny odczyt audio z TS i niedokończonego PART");
    }
    finally
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}

static void TestFfmpegLocalFile(string path)
{
    Assert(File.Exists(path), $"Nie znaleziono pliku do testu: {path}");
    Assert(
        FfmpegLocalAudioWaveStream.TryOpen(path, out var reader),
        $"Odporny dekoder nie otworzył pliku: {path}");
    using (reader)
    {
        Assert(reader.TotalTime > TimeSpan.Zero, "Odporny dekoder nie podał czasu.");
        var buffer = new byte[32_768];
        Assert(reader.Read(buffer, 0, buffer.Length) > 0, "Początek nie zwrócił dźwięku.");
        reader.CurrentTime = TimeSpan.FromTicks(reader.TotalTime.Ticks / 2);
        Assert(reader.Read(buffer, 0, buffer.Length) > 0, "Środek pliku nie zwrócił dźwięku.");
        Console.WriteLine($"OK: rzeczywisty plik TS, czas {reader.TotalTime}");
    }
}

static void TestRadioBrowserSearchMapping()
{
    const string response = """
        [{
          "stationuuid":"abc-123",
          "name":"Radio Testowe",
          "url":"http://example.test/original",
          "url_resolved":"https://example.test/live.aac",
          "homepage":"https://example.test",
          "country":"Polska",
          "language":"polski",
          "tags":"informacje,kultura",
          "codec":"AAC",
          "bitrate":192,
          "votes":42,
          "lastcheckok":1
        }]
        """;
    using var client = new HttpClient(new FixedJsonHandler(response));
    using var catalog = new RadioBrowserClient(client);
    var stations = catalog.SearchAsync("test").GetAwaiter().GetResult();
    Assert(stations.Count == 1, "Nie scalono powtarzającego się wyniku katalogu radia.");
    var station = stations[0];
    Assert(station.Title == "Radio Testowe" && station.Kind == AccessibleMediaController.Core.Sessions.MediaItemKind.Station,
        "Nie odwzorowano nazwy lub rodzaju stacji.");
    Assert(station.Source == "https://example.test/live.aac" && station.BitrateKbps == 192,
        "Nie wybrano rozwiązanego strumienia lub bitrate stacji.");
    Assert(station.Country == "Polska" && station.Language == "polski" && station.Codec == "AAC",
        "Nie zachowano informacji katalogowych stacji.");
    Assert(!station.IsInLibrary && !station.IsFavorite,
        "Wynik wyszukiwania nie może samoczynnie trafić do Biblioteki lub Ulubionych.");
    Console.WriteLine("OK: wyszukiwanie i mapowanie katalogu Radio Browser");
}

static void TestRadioBrowserBrowseMapping()
{
    const string countryResponse = """[{"name":"PL","stationcount":"42"},{"name":"XK","stationcount":1}]""";
    using var countryHttp = new HttpClient(new FixedJsonHandler(countryResponse));
    using var countryCatalog = new RadioBrowserClient(countryHttp);
    var countries = countryCatalog.BrowseCountriesAsync().GetAwaiter().GetResult();
    Assert(countries.Any(country => country.Code == "PL"
        && country.StationCount == 42
        && country.Name.Length > 2),
        "Kraj katalogu nie zachował nazwy użytkowej i liczby stacji.");
    Assert(countries.Any(country => country.Code == "XK" && country.Name == "Kosowo"),
        "Nieznany systemowi kod kraju nie dostał użytkowej nazwy.");

    var mirrorHandler = new FailingMirrorHandler(countryResponse);
    using var mirrorHttp = new HttpClient(mirrorHandler);
    using var mirrorCatalog = new RadioBrowserClient(mirrorHttp, _ =>
        Task.FromResult<IReadOnlyList<string>>([
            "untrusted.example", "de1.api.radio-browser.info", "de2.api.radio-browser.info"
        ]));
    var mirrorCountries = mirrorCatalog.BrowseCountriesAsync().GetAwaiter().GetResult();
    Assert(mirrorCountries.Count == 2
        && mirrorHandler.Hosts.SequenceEqual([
            "de1.api.radio-browser.info", "de2.api.radio-browser.info"
        ]), "Przeglądanie nie ominęło obcej nazwy lub nie przeszło do następnego serwera.");

    const string stationResponse = """
        [{"stationuuid":"station-1","name":"Radio Testowe",
          "url":"http://example.test/live","url_resolved":"https://example.test/live",
          "homepage":"https://example.test/","country":"Polska",
          "codec":"AAC","bitrate":192,"lastcheckok":1}]
        """;
    using var stationHttp = new HttpClient(new FixedJsonHandler(stationResponse));
    using var stationCatalog = new RadioBrowserClient(stationHttp);
    var page = stationCatalog.BrowseStationsAsync("PL", "name", 0, 1)
        .GetAwaiter().GetResult();
    Assert(page.HasMore && page.Items.Count == 1,
        "Stronicowany katalog nie zachował następnej strony.");
    Assert(page.Items[0].Title == "Radio Testowe"
        && page.Items[0].Source == "https://example.test/live"
        && page.Items[0].BitrateKbps == 192
        && !page.Items[0].IsInLibrary,
        "Przeglądanie zmieniło metadane albo zapisało stację bez polecenia.");
    Console.WriteLine("OK: kraje i stronicowane stacje Radio Browser");
}

static void TestRadioScheduleStationScope()
{
    var selected = Station("radio:selected", "Ulubiona stacja", "https://example.invalid/selected", favorite: true);
    var secondVisible = Station("radio:visible", "Druga widoczna", "https://example.invalid/visible");
    var hiddenCatalog = Station("radio:catalog", "Obcy wynik katalogu", "https://example.invalid/catalog");
    var library = Station("radio:library", "Stacja Biblioteki", "https://example.invalid/library", library: true);
    var scheduledOnly = new RadioRecordingScheduleSettings
    {
        StationId = "radio:scheduled",
        StationName = "Stacja istniejącego planu",
        StreamUrl = "https://example.invalid/scheduled"
    };

    var direct = RadioScheduleStationSelection.ForCurrentView(
        [selected, secondVisible],
        selected);
    Assert(direct.Select(item => item.Id).SequenceEqual([selected.Id, secondVisible.Id]),
        "Shift+R nie zachował dokładnego zakresu i kolejności bieżącego widoku.");
    Assert(direct.All(item => item.Id != hiddenCatalog.Id),
        "Shift+R wpuścił niewidoczny wynik katalogu Radio Browser.");

    var activeRecordings = RadioScheduleStationSelection.ForActiveRecordingsView(
        [selected, secondVisible, hiddenCatalog, library],
        selected);
    Assert(activeRecordings.Select(item => item.Id).SequenceEqual([selected.Id, library.Id]),
        "Shift+R w widoku Nagrywane nie zachował bieżącej stacji i całej Biblioteki Radia.");
    Assert(activeRecordings.All(item => item.Id != secondVisible.Id && item.Id != hiddenCatalog.Id),
        "Shift+R w widoku Nagrywane pokazał stację spoza Biblioteki Radia.");

    var manager = RadioScheduleStationSelection.ForScheduleManager(
        [selected, secondVisible, hiddenCatalog, library],
        [selected],
        selected,
        [scheduledOnly]);
    Assert(manager.Any(item => item.Id == selected.Id), "Menedżer zgubił widoczną stację.");
    Assert(manager.Any(item => item.Id == library.Id), "Menedżer zgubił stację Biblioteki.");
    Assert(manager.Any(item => item.Id == scheduledOnly.StationId), "Menedżer zgubił stację istniejącego planu.");
    Assert(manager.All(item => item.Id != hiddenCatalog.Id),
        "Menedżer pokazał nieużywany, ukryty wynik katalogu Radio Browser.");
    Console.WriteLine("OK: Shift+R używa właściwego zakresu bieżącego widoku i całej Biblioteki w widoku Nagrywane");

    static MediaItem Station(
        string id,
        string title,
        string source,
        bool favorite = false,
        bool library = false) => new()
    {
        Id = id,
        Title = title,
        Kind = MediaItemKind.Station,
        Source = source,
        IsFavorite = favorite,
        IsInLibrary = library,
        IsAvailable = true
    };
}

static void TestRadioPlaylistImport()
{
    var directory = Path.Combine(Path.GetTempPath(), $"amc-radio-import-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    try
    {
        var m3u = Path.Combine(directory, "stacje.m3u");
        File.WriteAllText(m3u, "#EXTM3U\n#EXTINF:-1,Radio Pierwsze\nhttps://radio.example/one.mp3\n#EXTINF:-1,Radio Drugie\nhttp://radio.example/two.aac\n");
        var m3uResult = RadioPlaylistImporter.Import(m3u);
        Assert(m3uResult.Stations.Count == 2, "Nie zaimportowano obu wpisów M3U.");
        Assert(m3uResult.Stations[0].Name == "Radio Pierwsze", "Nie zachowano nazwy stacji M3U.");

        // M3U z samymi adresami: nazwa z nagłówka icy-name (UTF-8, także ze
        // SHOUTcast v1 „ICY 200 OK”), a zaślepka „-” albo milczący serwer
        // zostawiają nazwę hosta.
        var icyServer = new TcpListener(IPAddress.Loopback, 0);
        icyServer.Start();
        var icyPort = ((IPEndPoint)icyServer.LocalEndpoint).Port;
        var icyServing = Task.Run(async () =>
        {
            var sockets = new List<Socket>();
            try
            {
                while (true)
                {
                    var socket = await icyServer.AcceptSocketAsync();
                    sockets.Add(socket);
                    var buffer = new byte[4096];
                    var request = Encoding.ASCII.GetString(
                        buffer, 0, await socket.ReceiveAsync(buffer, SocketFlags.None));
                    var response = request.StartsWith("GET /a ", StringComparison.Ordinal)
                        ? "HTTP/1.0 200 OK\r\nicy-name: Radio Żółć\r\n\r\n"
                        : request.StartsWith("GET /b ", StringComparison.Ordinal)
                            ? "HTTP/1.0 200 OK\r\nicy-name: -\r\n\r\n"
                            : "ICY 200 OK\r\nicy-name: Radio SHOUTcast\r\n\r\n";
                    await socket.SendAsync(Encoding.UTF8.GetBytes(response), SocketFlags.None);
                }
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
            {
                // Stop() kończy pętlę serwera testowego.
            }
            return sockets;
        });
        var bare = Path.Combine(directory, "same-adresy.m3u");
        File.WriteAllText(bare,
            $"http://127.0.0.1:{icyPort}/a\nhttp://127.0.0.1:{icyPort}/b\nhttp://127.0.0.1:{icyPort}/v1\nhttp://127.0.0.1:1/cisza\n");
        var bareResult = RadioPlaylistImporter.Import(bare);
        icyServer.Stop();
        foreach (var socket in icyServing.Wait(TimeSpan.FromSeconds(5)) ? icyServing.Result : []) socket.Dispose();
        var bareNames = bareResult.Stations.Select(station => station.Name).ToArray();
        Assert(bareNames.Contains("Radio Żółć"), "Nie odczytano nazwy stacji z nagłówka icy-name.");
        Assert(bareNames.Contains("Radio SHOUTcast"), "Nie odczytano nazwy stacji SHOUTcast v1.");
        Assert(bareNames.Count(name => name == "127.0.0.1") == 2,
            "Stacja z zaślepką icy-name albo bez odpowiedzi nie dostała nazwy hosta.");

        // Poprawny serwer może potrzebować więcej niż dawny limit dwóch
        // sekund, zwłaszcza gdy playlista zawiera kilka kanałów tego samego
        // dostawcy. Nadal musi zmieścić się w ograniczonym czasie importu.
        var delayedServer = new TcpListener(IPAddress.Loopback, 0);
        delayedServer.Start();
        var delayedPort = ((IPEndPoint)delayedServer.LocalEndpoint).Port;
        var delayedServing = Task.Run(async () =>
        {
            using var socket = await delayedServer.AcceptSocketAsync();
            var request = new byte[4096];
            _ = await socket.ReceiveAsync(request, SocketFlags.None);
            await Task.Delay(TimeSpan.FromMilliseconds(2500));
            await socket.SendAsync(
                Encoding.UTF8.GetBytes(
                    "HTTP/1.0 200 OK\r\nicy-name: Radio Wolniejszy Nagłówek\r\n\r\n"),
                SocketFlags.None);
        });
        var delayed = Path.Combine(directory, "wolniejszy-naglowek.m3u");
        File.WriteAllText(delayed, $"http://127.0.0.1:{delayedPort}/live\n");
        var delayedResult = RadioPlaylistImporter.Import(delayed);
        delayedServer.Stop();
        Assert(delayedServing.Wait(TimeSpan.FromSeconds(2)),
            "Testowy serwer wolniejszego nagłówka nie zakończył odpowiedzi.");
        Assert(delayedResult.Stations.Single().Name == "Radio Wolniejszy Nagłówek",
            "Importer porzucił prawidłową nazwę stacji po dawnym limicie dwóch sekund.");

        // Rzeczywista lista zgłoszeniowa zawierała kilka kanałów tego samego
        // dostawcy. Pilnujemy osobno, aby następna optymalizacja nie wróciła do
        // kilkunastu równoległych połączeń i nie przeciążyła jednego serwera.
        // Dane są syntetyczne; prywatna playlista nie trafia do repozytorium.
        const int sharedChannelCount = 8;
        var sharedServer = new TcpListener(IPAddress.Loopback, 0);
        sharedServer.Start();
        var sharedPort = ((IPEndPoint)sharedServer.LocalEndpoint).Port;
        var activeSharedConnections = 0;
        var peakSharedConnections = 0;
        var sharedServing = Task.Run(async () =>
        {
            var handlers = new List<Task>();
            try
            {
                while (handlers.Count < sharedChannelCount)
                {
                    var socket = await sharedServer.AcceptSocketAsync();
                    var current = Interlocked.Increment(ref activeSharedConnections);
                    int observed;
                    while ((observed = Volatile.Read(ref peakSharedConnections)) < current
                           && Interlocked.CompareExchange(
                               ref peakSharedConnections, current, observed) != observed)
                    {
                    }
                    var stationNumber = handlers.Count + 1;
                    handlers.Add(Task.Run(async () =>
                    {
                        try
                        {
                            using (socket)
                            {
                                var request = new byte[4096];
                                _ = await socket.ReceiveAsync(request, SocketFlags.None);
                                await Task.Delay(TimeSpan.FromMilliseconds(350));
                                var response =
                                    "HTTP/1.0 200 OK\r\n"
                                    + $"icy-name: Radio Wspólny Kanał {stationNumber}\r\n"
                                    + "Content-Length: 0\r\nConnection: close\r\n\r\n";
                                await socket.SendAsync(
                                    Encoding.UTF8.GetBytes(response), SocketFlags.None);
                            }
                        }
                        finally
                        {
                            Interlocked.Decrement(ref activeSharedConnections);
                        }
                    }));
                }
            }
            catch (Exception exception) when (exception is SocketException or ObjectDisposedException)
            {
                // Stop() kończy serwer także wtedy, gdy importer zakończy się
                // przed przyjęciem wszystkich oczekiwanych połączeń.
            }
            await Task.WhenAll(handlers);
        });
        var sharedPlaylist = Path.Combine(directory, "wiele-kanalow-jednego-dostawcy.m3u");
        var sharedUrls = Enumerable.Range(1, sharedChannelCount)
            .Select(index => $"http://127.0.0.1:{sharedPort}/kanal-{index}")
            .ToArray();
        File.WriteAllLines(sharedPlaylist, sharedUrls.Append(sharedUrls[0]));
        var sharedResult = RadioPlaylistImporter.Import(sharedPlaylist);
        sharedServer.Stop();
        Assert(sharedServing.Wait(TimeSpan.FromSeconds(5)),
            "Testowy serwer wielu kanałów nie zakończył odpowiedzi.");
        Assert(sharedResult.Stations.Count == sharedChannelCount
               && sharedResult.SkippedEntries == 1,
            "Importer nie zachował unikalnych kanałów albo nie odrzucił duplikatu.");
        Assert(sharedResult.Stations.All(station =>
                station.Name.StartsWith("Radio Wspólny Kanał ", StringComparison.Ordinal)),
            "Importer zgubił nazwę co najmniej jednego kanału wspólnego dostawcy.");
        Assert(peakSharedConnections <= 4,
            $"Importer otworzył jednocześnie {peakSharedConnections} połączeń do jednego dostawcy.");

        var catalogStation = new AccessibleMediaController.Core.Sessions.MediaItem
        {
            Id = "radio:katalog",
            Title = "Pełna nazwa katalogowa",
            Kind = AccessibleMediaController.Core.Sessions.MediaItemKind.Station,
            Source = "https://radio.example/one.mp3",
            BitrateKbps = 192,
            IsInLibrary = false
        };
        var merge = RadioLibraryMerge.Apply([catalogStation], m3uResult);
        Assert(merge.Promoted.Count == 1 && merge.Added.Count == 1,
            "Import nie włączył istniejącej stacji katalogowej do Biblioteki.");
        Assert(catalogStation.IsInLibrary && catalogStation.Title == "Pełna nazwa katalogowa"
               && catalogStation.BitrateKbps == 192,
            "Scalenie importu utraciło nazwę albo parametry istniejącej stacji.");

        var pls = Path.Combine(directory, "stacje.pls");
        File.WriteAllText(pls, "[playlist]\nFile1=https://radio.example/live\nTitle1=Radio PLS\nNumberOfEntries=1\n");
        var plsResult = RadioPlaylistImporter.Import(pls);
        Assert(plsResult.Stations.Single().Name == "Radio PLS", "Nie zaimportowano nazwy PLS.");

        var xspf = Path.Combine(directory, "stacje.xspf");
        File.WriteAllText(xspf, "<playlist xmlns=\"http://xspf.org/ns/0/\"><trackList><track><title>Radio XSPF</title><location>https://radio.example/xspf</location></track></trackList></playlist>");
        var xspfResult = RadioPlaylistImporter.Import(xspf);
        Assert(xspfResult.Stations.Single().Name == "Radio XSPF", "Nie zaimportowano wpisu XSPF.");

        var hls = Path.Combine(directory, "transmisja.m3u8");
        File.WriteAllText(hls, "#EXTM3U\n#EXT-X-VERSION:3\n#EXT-X-MEDIA-SEQUENCE:1\nsegment1.aac\n");
        try
        {
            _ = RadioPlaylistImporter.Import(hls);
            throw new InvalidOperationException("Manifest HLS został błędnie zaimportowany jako lista stacji.");
        }
        catch (InvalidDataException)
        {
        }

        var json = Path.Combine(directory, "vradio.json");
        File.WriteAllText(json, """
            {"stations":[
              {"name":"Radio VRadio","streams":[{"url":"https://radio.example/vradio"}]},
              {"name":"Nieprawidłowy wpis","streams":[{"url":"tekst z prywatnymi danymi zamiast adresu"}]},
              {"name":"Duplikat","streams":[{"url":"https://radio.example/vradio"}]}
            ]}
            """);
        var jsonResult = RadioPlaylistImporter.Import(json);
        Assert(jsonResult.Stations.Count == 1, "Importer VRadio nie usunął nieprawidłowego wpisu lub duplikatu.");
        Assert(jsonResult.SkippedEntries == 2, "Importer VRadio podał złą liczbę pominiętych wpisów.");
        Console.WriteLine("OK: bezpieczny import M3U, PLS, XSPF i VRadio JSON");
    }
    finally
    {
        Directory.Delete(directory, true);
    }
}

static void TestRadioPlaylistResolution()
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var endpoint = (IPEndPoint)listener.LocalEndpoint;
    var baseAddress = $"http://127.0.0.1:{endpoint.Port}";
    var server = Task.Run(async () =>
    {
        for (var requestIndex = 0; requestIndex < 4; requestIndex++)
        {
            using var connection = await listener.AcceptTcpClientAsync();
            await using var stream = connection.GetStream();
            using var reader = new StreamReader(
                stream,
                Encoding.ASCII,
                detectEncodingFromByteOrderMarks: false,
                leaveOpen: true);
            var requestLine = await reader.ReadLineAsync() ?? string.Empty;
            string? header;
            do
            {
                header = await reader.ReadLineAsync();
            }
            while (!string.IsNullOrEmpty(header));

            var path = requestLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .ElementAtOrDefault(1) ?? string.Empty;
            var (status, contentType, location, body) = path switch
            {
                "/outer.pls" => ("200 OK", "audio/x-scpls", string.Empty,
                    "[playlist]\r\nFile1=/nested/list.m3u\r\nNumberOfEntries=1\r\n"),
                "/nested/list.m3u" => ("200 OK", "audio/x-mpegurl", string.Empty,
                    "#EXTM3U\r\n../live.mp3\r\n"),
                "/redirect.pls" => ("302 Found", "text/plain", "/direct-live", string.Empty),
                "/direct-live" => ("200 OK", "audio/mpeg", string.Empty, string.Empty),
                _ => ("404 Not Found", "text/plain", string.Empty, string.Empty)
            };
            var bodyBytes = Encoding.UTF8.GetBytes(body);
            var response = new StringBuilder()
                .Append("HTTP/1.1 ").Append(status).Append("\r\n")
                .Append("Content-Type: ").Append(contentType).Append("\r\n")
                .Append("Content-Length: ").Append(bodyBytes.Length).Append("\r\n")
                .Append("Connection: close\r\n");
            if (location.Length > 0) response.Append("Location: ").Append(location).Append("\r\n");
            response.Append("\r\n");
            var headerBytes = Encoding.ASCII.GetBytes(response.ToString());
            await stream.WriteAsync(headerBytes);
            if (bodyBytes.Length > 0) await stream.WriteAsync(bodyBytes);
        }
    });

    try
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var nested = RadioStreamResolver.ResolveAsync(
                $"{baseAddress}/outer.pls",
                cancellation.Token)
            .GetAwaiter()
            .GetResult();
        Assert(nested == $"{baseAddress}/live.mp3",
            $"Nie rozwiązano zagnieżdżonej playlisty: {nested}.");

        var redirected = RadioStreamResolver.ResolveAsync(
                $"{baseAddress}/redirect.pls",
                cancellation.Token)
            .GetAwaiter()
            .GetResult();
        Assert(redirected == $"{baseAddress}/direct-live",
            $"Nie zachowano przekierowania playlisty do strumienia audio: {redirected}.");
        Assert(server.Wait(TimeSpan.FromSeconds(2)), "Testowy serwer playlist nie zakończył pracy.");
        Console.WriteLine("OK: zagnieżdżone playlisty i przekierowanie do strumienia audio");
    }
    finally
    {
        listener.Stop();
        _ = server.ContinueWith(_ => { }, TaskScheduler.Default);
    }
}

static void TestRadioAudioMetadataValidation()
{
    Assert(BassRadioWaveProvider.BitrateAttribute == 12,
        "Adapter BASS używa nieprawidłowego identyfikatora bitrate.");
    Assert(RadioAudioMetadataRules.NormalizeBitrateKbps(192) == 192,
        "Prawidłowy bitrate radia został odrzucony.");
    Assert(RadioAudioMetadataRules.NormalizeBitrateKbps(44_100) is null,
        "Częstotliwość próbkowania została błędnie zaakceptowana jako bitrate.");
    Assert(RadioAudioMetadataRules.NormalizeBitrateKbps(null) is null,
        "Brak bitrate nie powinien tworzyć wartości.");

    var audioMaster = RadioStreamMetadataProbe.ParseHlsManifest("""
        #EXTM3U
        #EXT-X-STREAM-INF:BANDWIDTH=192000,CODECS="mp4a.40.2"
        audio.m3u8
        """);
    Assert(audioMaster.BitrateKbps == 192 && audioMaster.Codec == "AAC",
        "Manifest audio HLS nie podał przepływności i kodeka.");

    var videoMaster = RadioStreamMetadataProbe.ParseHlsManifest("""
        #EXTM3U
        #EXT-X-STREAM-INF:BANDWIDTH=2500000,CODECS="avc1.4d401f,mp4a.40.2"
        video.m3u8
        """);
    Assert(videoMaster.BitrateKbps is null,
        "Przepływność obrazu HLS została błędnie podana jako przepływność radia.");

    var mediaManifest = RadioStreamMetadataProbe.ParseHlsManifest("""
        #EXTM3U
        #EXT-X-TARGETDURATION:7
        #EXTINF:6.4, no desc
        radio-audio=128000-123.ts
        """);
    Assert(mediaManifest.SegmentDurationSeconds == 6.4
        && mediaManifest.SegmentUri == "radio-audio=128000-123.ts",
        "Manifest HLS nie wskazał bezpiecznie pierwszego segmentu.");

    Assert(RadioStreamMetadataProbe.BitrateFromUri(new Uri(
            "https://audio.example/live/radio-audio%3d128000.norewind.m3u8")) == 128,
        "Nie rozpoznano bitrate zadeklarowanego w adresie wariantu HLS.");

    var adts = CreateAdtsFrames(frameLength: 100, frameCount: 4, sampleRateIndex: 4);
    var detectedAac = RadioStreamMetadataProbe.DetectAudioSample(adts);
    Assert(detectedAac?.Codec == "AAC"
        && detectedAac.SampleRateHz == 44_100
        && detectedAac.BitrateKbps is > 20 and < 50,
        "Ograniczona próbka AAC nie podała wiarygodnych parametrów.");
    TestRadioHlsSegmentBitrate();
    Console.WriteLine("OK: walidacja bitrate radia i stała BASS");
}

static void TestRadioHlsSegmentBitrate()
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    var server = Task.Run(async () =>
    {
        for (var index = 0; index < 2; index++)
        {
            using var connection = await listener.AcceptTcpClientAsync();
            await using var stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII,
                detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            _ = await reader.ReadLineAsync();
            string? header;
            do { header = await reader.ReadLineAsync(); }
            while (!string.IsNullOrEmpty(header));
            var body = index == 0
                ? Encoding.ASCII.GetBytes("#EXTM3U\n#EXT-X-STREAM-INF:CODECS=\"mp4a.40.2\"\n" +
                    "audio.aac\n#EXTINF:4,\nsegment.aac\n")
                : new byte[64_000];
            var response = Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 OK\r\nContent-Type: " +
                (index == 0 ? "application/vnd.apple.mpegurl" : "audio/aac") +
                "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(response);
            await stream.WriteAsync(body);
        }
    });
    try
    {
        var metadata = RadioStreamMetadataProbe.TryReadAsync(
            $"http://127.0.0.1:{port}/live.m3u8", TimeSpan.FromSeconds(5))
            .GetAwaiter().GetResult();
        Assert(metadata?.BitrateKbps == 128 && metadata.Codec == "AAC"
            && metadata.IsBitrateEstimated,
            "Radio HLS z kodekiem, lecz bez BANDWIDTH musi oszacować 128 kb/s z segmentu.");
        Assert(server.Wait(TimeSpan.FromSeconds(2)),
            "Lokalny serwer testowy radia nie zakończył odpowiedzi.");
    }
    finally
    {
        listener.Stop();
        _ = server.ContinueWith(_ => { }, TaskScheduler.Default);
    }
}

static void TestRadioStreamTitleMetadata()
{
    Assert(
        RadioStreamTitleMetadata.ParseIcyText(
            "StreamTitle='Wykonawca - Tytuł';StreamUrl='';") == "Wykonawca - Tytuł",
        "Nie odczytano tytułu z metadanych ICY.");
    Assert(
        RadioStreamTitleMetadata.ParseIcyText(
            "StreamTitle='Apophis - On Prendra De L'avance Plus Ta';StreamUrl='';")
            == "Apophis - On Prendra De L'avance Plus Ta",
        "Apostrof wewnątrz tytułu ICY uciął nazwę utworu.");
    Assert(
        RadioStreamTitleMetadata.ParseIcyText("StreamTitle='';") is null,
        "Pusty tytuł ICY nie został wyczyszczony.");
    Assert(
        RadioStreamTitleMetadata.ParseOggTags(["ARTIST=Artysta", "TITLE=Audycja"])
            == "Artysta — Audycja",
        "Nie połączono wykonawcy i tytułu z komentarzy OGG.");
    Assert(
        RadioStreamTitleMetadata.Normalize("  Bezpieczny\r\n  tytuł\0 ") == "Bezpieczny tytuł",
        "Nie usunięto znaków sterujących z tytułu okna.");
    Console.WriteLine("OK: bezpieczne metadane bieżącego utworu radia");
}

static void TestLiveRadioMetadata(string url)
{
    var metadata = RadioMediaOutput.TryReadStreamMetadataAsync(url, TimeSpan.FromSeconds(12))
        .GetAwaiter()
        .GetResult();
    if (metadata?.BitrateKbps is not > 0)
    {
        throw new InvalidOperationException(
            "Aktywny strumień nie ujawnił wiarygodnej przepływności.");
    }
    Console.WriteLine(
        $"OK: aktywny strumień podał {metadata.BitrateKbps} kb/s, {metadata.Codec ?? "format nieznany"}");
}

static byte[] CreateAdtsFrames(int frameLength, int frameCount, int sampleRateIndex)
{
    var result = new byte[frameLength * frameCount];
    for (var frame = 0; frame < frameCount; frame++)
    {
        var offset = frame * frameLength;
        result[offset] = 0xFF;
        result[offset + 1] = 0xF1;
        result[offset + 2] = (byte)((1 << 6) | (sampleRateIndex << 2));
        result[offset + 3] = (byte)((2 << 6) | ((frameLength >> 11) & 0x03));
        result[offset + 4] = (byte)((frameLength >> 3) & 0xFF);
        result[offset + 5] = (byte)(((frameLength & 0x07) << 5) | 0x1F);
        result[offset + 6] = 0xFC;
    }
    return result;
}

static void TestLegacyRadioContentTypes()
{
    Assert(LegacyIcyMp3StreamReader.IsSupportedMp3ContentType("audio/mpeg"), "Odrzucono MIME MP3.");
    Assert(LegacyIcyMp3StreamReader.IsSupportedMp3ContentType("audio/mp3; charset=binary"), "Odrzucono MIME audio/mp3.");
    Assert(!LegacyIcyMp3StreamReader.IsSupportedMp3ContentType("audio/aacp"), "Awaryjny dekoder MP3 zaakceptował AAC+.");
    Assert(!LegacyIcyMp3StreamReader.IsSupportedMp3ContentType("audio/ogg"), "Awaryjny dekoder MP3 zaakceptował OGG.");
    Console.WriteLine("OK: awaryjny dekoder ICY nie myli AAC i OGG z MP3");
}

static void TestRadioMp3Recording()
{
    var directory = Path.Combine(
        Path.GetTempPath(),
        $"amc-radio-recording-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var mp3Path = Path.Combine(directory, "radio-test.mp3");
    try
    {
        var format = new WaveFormat(44_100, 16, 2);
        using var recorder = RadioMp3Recorder.Start(mp3Path, format);
        var pcm = new byte[format.AverageBytesPerSecond];
        for (var frame = 0; frame < format.SampleRate; frame++)
        {
            var sample = (short)(Math.Sin(2 * Math.PI * 440 * frame / format.SampleRate) * short.MaxValue * 0.1);
            var offset = frame * format.BlockAlign;
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(offset, 2), sample);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(offset + 2, 2), sample);
        }
        recorder.Write(pcm, 0, pcm.Length);
        var result = recorder.Stop();

        Assert(result == mp3Path && File.Exists(mp3Path), "Nie opublikowano gotowego nagrania MP3.");
        Assert(!File.Exists(mp3Path + ".amc-partial"), "Pozostał tymczasowy plik nagrania.");
        using var reader = new MediaFoundationReader(mp3Path);
        Assert(reader.TotalTime > TimeSpan.FromMilliseconds(500), "Nagranie MP3 ma nieprawidłowy czas.");
        Assert(reader.WaveFormat.SampleRate == 44_100, "Nagranie MP3 ma nieprawidłową częstotliwość.");
        using var frameStream = File.OpenRead(mp3Path);
        var firstFrame = Mp3Frame.LoadFromStream(frameStream);
        Assert(firstFrame?.BitRate == RadioMp3Recorder.DesiredBitRate,
            $"Nagranie MP3 ma bitrate {firstFrame?.BitRate ?? 0} zamiast {RadioMp3Recorder.DesiredBitRate}.");

        var aacPath = Path.Combine(directory, "radio-test.m4a");
        using (var aacRecorder = RadioMp3Recorder.Start(
                   aacPath,
                   format,
                   RadioRecordingFormat.Aac,
                   160))
        {
            aacRecorder.Write(pcm, 0, pcm.Length);
            aacRecorder.Stop();
        }
        using (var aacReader = new MediaFoundationReader(aacPath))
        {
            Assert(aacReader.TotalTime > TimeSpan.FromMilliseconds(500),
                "Nagranie M4A/AAC ma nieprawidłowy czas.");
        }

        var narrowFormat = new WaveFormat(24_000, 16, 1);
        var narrowPcm = new byte[narrowFormat.AverageBytesPerSecond];
        for (var frame = 0; frame < narrowFormat.SampleRate; frame++)
        {
            var sample = (short)(Math.Sin(2 * Math.PI * 440 * frame / narrowFormat.SampleRate)
                * short.MaxValue * 0.1);
            BinaryPrimitives.WriteInt16LittleEndian(
                narrowPcm.AsSpan(frame * narrowFormat.BlockAlign, 2),
                sample);
        }
        var narrowAacPath = Path.Combine(directory, "radio-test-24-khz.m4a");
        using (var narrowAacRecorder = RadioMp3Recorder.Start(
                   narrowAacPath,
                   narrowFormat,
                   RadioRecordingFormat.Aac,
                   128))
        {
            narrowAacRecorder.Write(narrowPcm, 0, narrowPcm.Length);
            narrowAacRecorder.Stop();
        }
        using (var narrowAacReader = new MediaFoundationReader(narrowAacPath))
        {
            Assert(narrowAacReader.TotalTime > TimeSpan.FromMilliseconds(500),
                "Nagranie M4A/AAC ze stacji 24 kHz ma nieprawidłowy czas.");
        }

        TestNarrowRadioMp3Recording(directory, 22_050, 44_100, "357");
        TestNarrowRadioMp3Recording(directory, 24_000, 48_000, "Białystok");

        var pausedWavPath = Path.Combine(directory, "radio-test-pause.wav");
        using (var pausedRecorder = RadioMp3Recorder.Start(
                   pausedWavPath,
                   format,
                   RadioRecordingFormat.Wav,
                   192))
        {
            Assert(pausedRecorder.CanPause && !pausedRecorder.IsPaused,
                "Nagrywarka kodowana nie zgłasza gotowości do pauzy.");
            pausedRecorder.Write(pcm, 0, pcm.Length);
            pausedRecorder.Pause();
            Assert(pausedRecorder.IsPaused,
                "Nagrywarka nie zapamiętała pauzy.");
            pausedRecorder.Write(pcm, 0, pcm.Length);
            Assert(Math.Abs(pausedRecorder.RecordedDuration.TotalSeconds - 1) < 0.05,
                "Dźwięk odebrany podczas pauzy został dopisany do czasu nagrania.");
            pausedRecorder.Resume();
            pausedRecorder.Write(pcm, 0, pcm.Length);
            Assert(Math.Abs(pausedRecorder.RecordedDuration.TotalSeconds - 2) < 0.05,
                "Nagrywanie nie zostało prawidłowo wznowione.");
            pausedRecorder.Stop();
        }
        using (var pausedWavReader = new WaveFileReader(pausedWavPath))
        {
            Assert(pausedWavReader.TotalTime > TimeSpan.FromMilliseconds(1900)
                   && pausedWavReader.TotalTime < TimeSpan.FromMilliseconds(2100),
                $"Pauza utworzyła nieprawidłową długość WAV: {pausedWavReader.TotalTime}.");
        }

        var wavPath = Path.Combine(directory, "radio-test.wav");
        using (var wavRecorder = RadioMp3Recorder.Start(
                   wavPath,
                   format,
                   RadioRecordingFormat.Wav,
                   192))
        {
            wavRecorder.Write(pcm, 0, pcm.Length);
            wavRecorder.Stop();
        }
        using (var wavReader = new WaveFileReader(wavPath))
        {
            Assert(wavReader.TotalTime > TimeSpan.FromMilliseconds(900),
                "Nagranie WAV ma nieprawidłowy czas.");
            Assert(wavReader.WaveFormat.SampleRate == 44_100,
                "Nagranie WAV ma nieprawidłową częstotliwość.");
        }

        if (FfmpegRadioWaveProvider.FindExecutable() is not null)
        {
            var flacPath = Path.Combine(directory, "radio-test.flac");
            using (var flacRecorder = RadioMp3Recorder.Start(
                       flacPath,
                       format,
                       RadioRecordingFormat.Flac,
                       192))
            {
                flacRecorder.Write(pcm, 0, pcm.Length);
                flacRecorder.Stop();
            }
            var flacHeader = File.ReadAllBytes(flacPath).AsSpan(0, 4);
            Assert(flacHeader.SequenceEqual("fLaC"u8), "Nagranie FLAC nie ma prawidłowego nagłówka.");

            TestOriginalRadioRecording(mp3Path, directory);
        }

        Assert(
            RadioOriginalStreamRecorder.Describe("https://example.test/live.m3u8", "AAC")
                is { Extension: ".ts", Muxer: "mpegts" },
            "HLS nie otrzymał bezkonwersyjnego kontenera transportowego.");
        Assert(
            RadioOriginalStreamRecorder.Describe("https://example.test/live", "AAC+")
                is { Extension: ".aac", Muxer: "adts" },
            "Bezpośredni AAC nie otrzymał oryginalnego kontenera ADTS.");

        var shutdownPath = Path.Combine(directory, "zamkniecie.mp3");
        using (var shutdownRecorder = RadioMp3Recorder.Start(shutdownPath, format))
        {
            shutdownRecorder.Write(pcm, 0, pcm.Length / 2);
        }
        Assert(File.Exists(shutdownPath) && !File.Exists(shutdownPath + ".amc-partial"),
            "Zamykanie programu nie zakończyło nagrania MP3.");

        var abortedPath = Path.Combine(directory, "przerwane.mp3");
        using (var abortedRecorder = RadioMp3Recorder.Start(abortedPath, format))
        {
            abortedRecorder.Write(pcm, 0, pcm.Length / 4);
            abortedRecorder.Abort();
        }
        Assert(!File.Exists(abortedPath) && !File.Exists(abortedPath + ".amc-partial"),
            "Przerwane kodowanie pozostawiło plik udający gotowe nagranie.");
        Console.WriteLine("OK: nagrywanie radia do MP3, M4A/AAC, FLAC, WAV i oryginalnego strumienia");
    }
    finally
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}

static void TestNarrowRadioMp3Recording(
    string directory,
    int sourceSampleRate,
    int expectedSampleRate,
    string stationName)
{
    var format = new WaveFormat(sourceSampleRate, 16, 2);
    var pcm = new byte[format.AverageBytesPerSecond];
    for (var frame = 0; frame < format.SampleRate; frame++)
    {
        var sample = (short)(Math.Sin(2 * Math.PI * 440 * frame / format.SampleRate)
            * short.MaxValue * 0.1);
        var offset = frame * format.BlockAlign;
        BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(offset, 2), sample);
        BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(offset + 2, 2), sample);
    }

    var path = Path.Combine(directory, $"radio-test-{sourceSampleRate}.mp3");
    using (var recorder = RadioMp3Recorder.Start(
               path,
               format,
               RadioRecordingFormat.Mp3,
               128))
    {
        recorder.Write(pcm, 0, pcm.Length);
        recorder.Stop();
    }

    using (var reader = new MediaFoundationReader(path))
    {
        Assert(reader.TotalTime > TimeSpan.FromMilliseconds(500),
            $"Nagranie MP3 stacji {stationName} ma nieprawidłowy czas.");
        Assert(reader.WaveFormat.SampleRate == expectedSampleRate,
            $"Nagranie MP3 stacji {stationName} ma częstotliwość {reader.WaveFormat.SampleRate} zamiast {expectedSampleRate} Hz.");
    }
    using var frameStream = File.OpenRead(path);
    var firstFrame = Mp3Frame.LoadFromStream(frameStream);
    Assert(firstFrame?.BitRate == 128_000,
        $"Nagranie MP3 stacji {stationName} ma bitrate {firstFrame?.BitRate ?? 0} zamiast 128000.");
}

static void TestOriginalRadioRecording(string sourceMp3Path, string outputDirectory)
{
    var sourceBytes = File.ReadAllBytes(sourceMp3Path);
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var endpoint = (IPEndPoint)listener.LocalEndpoint;
    using var serverCancellation = new CancellationTokenSource();
    var server = Task.Run(async () =>
    {
        try
        {
            using var connection = await listener.AcceptTcpClientAsync(serverCancellation.Token);
            await using var stream = connection.GetStream();
            var request = new byte[4_096];
            var requestLength = 0;
            while (requestLength < request.Length)
            {
                var read = await stream.ReadAsync(
                    request.AsMemory(requestLength, 1),
                    serverCancellation.Token);
                if (read == 0) return;
                requestLength += read;
                if (requestLength >= 4
                    && request[requestLength - 4] == '\r'
                    && request[requestLength - 3] == '\n'
                    && request[requestLength - 2] == '\r'
                    && request[requestLength - 1] == '\n') break;
            }
            var header = Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 OK\r\n" +
                "Content-Type: audio/mpeg\r\n" +
                "Connection: close\r\n\r\n");
            await stream.WriteAsync(header, serverCancellation.Token);
            while (!serverCancellation.IsCancellationRequested)
            {
                await stream.WriteAsync(sourceBytes, serverCancellation.Token);
                await stream.FlushAsync(serverCancellation.Token);
                await Task.Delay(10, serverCancellation.Token);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException
            or IOException
            or ObjectDisposedException
            or SocketException)
        {
        }
    });

    var source = $"http://127.0.0.1:{endpoint.Port}/live";
    var target = RadioOriginalStreamRecorder.Describe(source, "MP3");
    var outputPath = Path.Combine(outputDirectory, "radio-original.mp3");
    try
    {
        using var recorder = RadioOriginalStreamRecorder.Start(outputPath, source, target);
        Thread.Sleep(1_200);
        recorder.Write([], 0, 0);
        recorder.Stop();
        var saved = File.ReadAllBytes(outputPath);
        Assert(
            AccessibleMediaController.Core.LocalMedia.Mp3StructureProbe.TryFindConsecutiveFrameOffset(saved, out _),
            "Oryginalne nagranie nie zachowało prawidłowych ramek MP3.");
    }
    finally
    {
        serverCancellation.Cancel();
        listener.Stop();
        try { server.Wait(TimeSpan.FromSeconds(3)); } catch (AggregateException) { }
    }
}

static void TestRadioRecordingFolderFallback()
{
    var root = Path.Combine(Path.GetTempPath(), $"amc-radio-folder-{Guid.NewGuid():N}");
    var fallback = Path.Combine(root, "fallback");
    var blocked = Path.Combine(root, "not-a-folder");
    Directory.CreateDirectory(root);
    File.WriteAllText(blocked, "plik blokuje utworzenie folderu");
    try
    {
        var resolution = RadioRecordingFolderResolver.Resolve(blocked, fallback);
        Assert(resolution.UsedFallback, "Niedostępny folder nie uruchomił bezpiecznego fallbacku.");
        Assert(string.Equals(resolution.Path, fallback, StringComparison.OrdinalIgnoreCase),
            "Nagranie nie przeszło do wskazanego folderu zastępczego.");
        Assert(Directory.Exists(fallback), "Folder zastępczy nie został utworzony.");
        Assert(!Directory.EnumerateFiles(fallback, ".amc-write-test-*.tmp").Any(),
            "Po sprawdzeniu zapisu pozostał plik próbny.");
        Console.WriteLine("OK: niedostępny folder nagrania ma bezpieczny fallback");
    }
    finally
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

static void TestRadioRecordingSplitControl()
{
    var control = new RadioRecordingControl();
    var split = control.SplitRecording();
    Assert(split.Kind == RadioRecordingSplitChangeKind.NotReady,
        "Podział niegotowego nagrania nie został bezpiecznie odrzucony.");
    Assert(control.CompletedPaths.Count == 0 && control.CurrentPath is null,
        "Odrzucony podział ujawnił nieistniejące pliki nagrania.");
    Console.WriteLine("OK: bezpieczne odrzucenie podziału niegotowego nagrania");
}

static void TestRadioRecordingPublicationCollision()
{
    var root = Path.Combine(Path.GetTempPath(), $"amc-radio-publish-{Guid.NewGuid():N}");
    Directory.CreateDirectory(root);
    try
    {
        var final = Path.Combine(root, "nagranie.mp3");
        File.WriteAllBytes(final, [1, 2, 3]);
        var staging = Path.Combine(root, "roboczy.mp3");
        File.WriteAllBytes(staging, [4, 5, 6, 7]);
        var published = RadioRecordingStagingStore.Publish(staging, final, uniqueOnConflict: true);
        Assert(published == Path.Combine(root, "nagranie (2).mp3"),
            "Kolizja nazwy nie wybrała nowej ścieżki.");
        Assert(File.ReadAllBytes(final).SequenceEqual(new byte[] { 1, 2, 3 }),
            "Istniejące nagranie zostało nadpisane.");
        Assert(File.ReadAllBytes(published).SequenceEqual(new byte[] { 4, 5, 6, 7 }),
            "Nowe nagranie nie zostało zapisane w całości.");
        Assert(!File.Exists(staging), "Pozostała niepotrzebna kopia robocza.");
        Console.WriteLine("OK: kolizja nazwy zapisuje nowy plik bez nadpisania starego");
    }
    finally
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

static void TestRadioRecordingControlKeepsPublishedFileAfterStreamFailure()
{
    var root = Path.Combine(Path.GetTempPath(), $"amc-radio-stream-failure-{Guid.NewGuid():N}");
    Directory.CreateDirectory(root);
    var publishedPath = Path.Combine(root, "poznan.mp3");
    try
    {
        // Odtwarzacz publikuje plik podczas zwalniania uszkodzonego potoku,
        // zanim koordynator nagrania otrzyma późniejsze żądanie Stop.
        File.WriteAllBytes(publishedPath, [1, 2, 3, 4]);
        var backend = new TestRadioRecordingBackend(publishedPath)
        {
            ReturnNullWhenStopping = true
        };
        var control = new RadioRecordingControl();
        control.Attach(backend, root, RadioRecordingFormat.Mp3, 192, publishedPath);

        var completedPath = control.StopCurrentSegment(backend);

        Assert(string.Equals(completedPath, publishedPath, StringComparison.OrdinalIgnoreCase),
            "Domknięty plik po zerwaniu strumienia nie wrócił do koordynatora.");
        Assert(control.CompletedPaths.Count == 1
               && string.Equals(control.CompletedPaths[0], publishedPath, StringComparison.OrdinalIgnoreCase),
            "Domknięty plik po zerwaniu strumienia nie trafił do historii nagrania.");
        Assert(control.CurrentPath is null,
            "Po odzyskaniu domkniętego pliku pozostała fałszywa bieżąca ścieżka.");

        var emptyPath = Path.Combine(root, "pusty.mp3");
        File.WriteAllBytes(emptyPath, []);
        var emptyBackend = new TestRadioRecordingBackend(emptyPath)
        {
            ReturnNullWhenStopping = true
        };
        var emptyControl = new RadioRecordingControl();
        emptyControl.Attach(emptyBackend, root, RadioRecordingFormat.Mp3, 192, emptyPath);
        Assert(emptyControl.StopCurrentSegment(emptyBackend) is null
               && emptyControl.CompletedPaths.Count == 0,
            "Pusty plik roboczy został błędnie uznany za ukończone nagranie.");
        Console.WriteLine("OK: plik zapisany przed awarią strumienia pozostaje w historii");
    }
    finally
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

static void TestRadioRecordingSplitPipeline()
{
    var folder = Path.Combine(Path.GetTempPath(), "amc-radio-split-test");
    var firstPath = Path.Combine(folder, "part-1.wav");
    var backend = new TestRadioRecordingBackend(firstPath);
    var control = new RadioRecordingControl();
    control.Attach(
        backend,
        folder,
        RadioRecordingFormat.Wav,
        192,
        firstPath,
        partNumber => $"Audycja-{partNumber:00}");

    backend.RecentAudio = new RadioAudioSnapshot(
        new byte[48_000 * 2 * 2 * 3],
        new WaveFormat(48_000, 16, 2),
        TimeSpan.FromSeconds(3));
    Assert(control.TryGetRecentAudio(TimeSpan.FromSeconds(3), out var recognitionAudio)
           && recognitionAudio?.Duration == TimeSpan.FromSeconds(3),
        "Kontroler nagrania nie udostępnia bufora rozpoznawaniu bez drugiego połączenia ze stacją.");

    var firstTarget = control.CaptureBookmarkTarget();
    Assert(firstTarget is not null
           && string.Equals(firstTarget.Path, firstPath, StringComparison.OrdinalIgnoreCase)
           && firstTarget.Position == TimeSpan.FromMinutes(1),
        "Szybka zakładka nie pobrała ścieżki i czasu bieżącej części nagrania.");
    var quickBookmark = control.AddBookmark(firstTarget!);
    Assert(quickBookmark.Kind == RadioRecordingBookmarkChangeKind.Added
           && string.IsNullOrEmpty(quickBookmark.Marker.Name),
        "B nie utworzyło nienazwanej zakładki nagrania.");
    var namedBookmark = control.AddBookmark(firstTarget!, "  Ważna   rozmowa  ");
    Assert(namedBookmark.Kind == RadioRecordingBookmarkChangeKind.NameChanged
           && namedBookmark.Marker.Name == "Ważna rozmowa",
        "Shift+B nie nadało nazwy istniejącej zakładce z tej samej sekundy.");
    var duplicateBookmark = control.AddBookmark(firstTarget!, "Ważna rozmowa");
    Assert(duplicateBookmark.Kind == RadioRecordingBookmarkChangeKind.Duplicate,
        "Ponowne B w tej samej sekundzie utworzyło duplikat zakładki nagrania.");

    var pause = control.SetPaused(true);
    Assert(pause.Kind == RadioRecordingPauseChangeKind.Paused && backend.IsRecordingPaused,
        "Testowy backend nie został wstrzymany przed podziałem.");
    var split = control.SplitRecording();

    Assert(split.Kind == RadioRecordingSplitChangeKind.Split,
        $"Nie udało się podzielić rzeczywistego stanu nagrania: {split.Error}");
    Assert(string.Equals(split.CompletedPath, firstPath, StringComparison.OrdinalIgnoreCase),
        "Podział nie opublikował pierwszej części.");
    Assert(!string.Equals(split.CompletedPath, split.CurrentPath, StringComparison.OrdinalIgnoreCase),
        "Nowa część otrzymała tę samą ścieżkę co poprzednia.");
    Assert(string.Equals(
            split.CurrentPath,
            Path.Combine(folder, "Audycja-02.wav"),
            StringComparison.OrdinalIgnoreCase),
        "Nowa część nie użyła szablonu i dwucyfrowego tokenu części.");
    Assert(backend.IsRecording && backend.IsRecordingPaused,
        "Podział nie zachował stanu pauzy w nowej części.");
    Assert(control.CompletedPaths.Count == 1 && control.CurrentPath == split.CurrentPath,
        "Kontroler nie zapamiętał pierwszej i bieżącej części.");

    var repeatedSplit = control.SplitRecording();
    Assert(repeatedSplit.Kind == RadioRecordingSplitChangeKind.TooSoon,
        "Szybkie podwójne T nie zostało bezpiecznie pominięte.");
    Assert(backend.IsRecording
           && control.CompletedPaths.Count == 1
           && string.Equals(control.CurrentPath, split.CurrentPath, StringComparison.OrdinalIgnoreCase),
        "Drugie szybkie T zatrzymało albo ponownie podzieliło świeżą część nagrania.");

    var secondTarget = control.CaptureBookmarkTarget();
    Assert(secondTarget is not null
           && string.Equals(secondTarget.Path, split.CurrentPath, StringComparison.OrdinalIgnoreCase)
           && control.AddBookmark(secondTarget).Kind == RadioRecordingBookmarkChangeKind.Added,
        "Zakładka po podziale nie została przypisana do nowego pliku.");

    var finalPath = control.StopCurrentSegment(backend);
    control.Detach(backend);
    Assert(control.CompletedPaths.Count == 2 && control.CurrentPath is null,
        "Finalizacja po podziale nie zapisała dokładnie dwóch części.");
    Assert(control.Markers.Count == 3
           && control.Markers.Count(marker => string.Equals(
               marker.Path,
               firstPath,
               StringComparison.OrdinalIgnoreCase)) == 2
           && control.Markers.Count(marker => string.Equals(
               marker.Path,
               split.CurrentPath,
               StringComparison.OrdinalIgnoreCase)) == 1,
        "Zakładki i punkt pauzy nie pozostały przypisane do właściwych części.");

    var stoppingBackend = new TestRadioRecordingBackend(firstPath);
    var stoppingControl = new RadioRecordingControl();
    stoppingControl.Attach(stoppingBackend, folder, RadioRecordingFormat.Wav, 192, firstPath);
    stoppingControl.RequestStop();
    var rejectedSplit = stoppingControl.SplitRecording();
    Assert(rejectedSplit.Kind == RadioRecordingSplitChangeKind.StopRequested,
        "Żądanie zatrzymania nie wygrało z późnym podziałem nagrania.");
    Assert(string.Equals(stoppingBackend.CurrentPath, firstPath, StringComparison.OrdinalIgnoreCase),
        "Późny podział po zatrzymaniu uruchomił nową część.");
    stoppingControl.StopCurrentSegment(stoppingBackend);
    stoppingControl.Detach(stoppingBackend);
    Console.WriteLine("OK: zakładki, części i szybkie podwójne T zachowują stan nagrania");
}

static void TestRadioRecordingStagingPublication()
{
    var root = Path.Combine(Path.GetTempPath(), $"amc-radio-publish-{Guid.NewGuid():N}");
    Directory.CreateDirectory(root);
    var finalPath = Path.Combine(root, "nagranie.mp3");
    var stagingPath = RadioRecordingStagingStore.CreatePath(finalPath);
    try
    {
        File.WriteAllText(stagingPath, "nowe nagranie");
        File.WriteAllText(finalPath + ".amc-publishing", "stary plik o innej treści");
        RadioRecordingStagingStore.Publish(stagingPath, finalPath);
        Assert(File.ReadAllText(finalPath) == "nowe nagranie",
            "Publikacja pomyliła nowe nagranie ze starym plikiem chmurowym.");
        Assert(!Directory.EnumerateFiles(root, "*.amc-publishing").Any(path =>
                !string.Equals(path, finalPath + ".amc-publishing", StringComparison.OrdinalIgnoreCase)),
            "Po poprawnej publikacji pozostał unikatowy plik roboczy.");
        Console.WriteLine("OK: lokalne przygotowanie i atomowa publikacja nagrania");
    }
    finally
    {
        RadioRecordingStagingStore.TryDelete(stagingPath);
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}

static void TestScheduledRadioSegmentation()
{
    var whole = TimeSpan.FromHours(2);
    var firstWait = ScheduledRadioRecorder.CalculateNextWait(whole, 15);
    Assert(firstWait == TimeSpan.FromMinutes(15),
        "Dwugodzinny plan nie wyznaczył pierwszej części 15-minutowej.");
    Assert(ScheduledRadioRecorder.ShouldStartNextSegment(
            firstWait,
            whole - firstWait,
            15),
        "Plan nie rozpoczął następnej części po pełnych 15 minutach.");
    Assert(ScheduledRadioRecorder.CalculateNextWait(whole, 0) == whole,
        "Tryb jednego pliku nie zachował całego pozostałego czasu.");
    var finalWait = ScheduledRadioRecorder.CalculateNextWait(TimeSpan.FromMinutes(10), 15);
    Assert(finalWait == TimeSpan.FromMinutes(10)
           && !ScheduledRadioRecorder.ShouldStartNextSegment(
               finalWait,
               TimeSpan.Zero,
               15),
        "Ostatnia krótsza część próbowała uruchomić dodatkowy plik.");
    Console.WriteLine("OK: harmonogram wyznacza pełne i ostatnią krótszą część nagrania");
}

static void TestScheduledRadioRecordingInterruptionTracker()
{
    var tracker = new ScheduledRadioRecordingInterruptionTracker();
    var start = DateTime.UtcNow.AddMinutes(-5).Ticks;
    tracker.Suspend("plan-1", start);
    Assert(tracker.IsSuspended("plan-1", start),
        "Zatrzymane wystąpienie harmonogramu nie zostało zapamiętane.");
    Assert(tracker.RequestResume("plan-1", start)
           && tracker.ConsumeResumeRequest("plan-1", start)
           && !tracker.IsSuspended("plan-1", start),
        "Szybkie drugie R nie wznowiło tego samego wystąpienia harmonogramu.");

    tracker.Suspend("plan-2", start);
    var matching = new RadioRecordingScheduleSettings
    {
        Id = "plan-2",
        NextStartUtcTicks = start,
        Enabled = true
    };
    tracker.RetainMatching([matching]);
    Assert(tracker.IsSuspended("plan-2", start),
        "Niezmieniony harmonogram zgubił stan ręcznego zatrzymania.");
    matching.NextStartUtcTicks++;
    tracker.RetainMatching([matching]);
    Assert(!tracker.IsSuspended("plan-2", start),
        "Zmienione wystąpienie odziedziczyło zatrzymanie poprzedniego terminu.");

    tracker.Suspend("plan-3", start);
    Assert(tracker.TakeForResume("plan-3", start)
           && !tracker.IsSuspended("plan-3", start),
        "Ponowne R po finalizacji pliku nie podjęło zaplanowanego wystąpienia.");
    Console.WriteLine("OK: zatrzymanie i wznowienie zachowuje to samo wystąpienie harmonogramu");
}

static byte[] CreateTestMp3()
{
    var mp3Path = Path.Combine(Path.GetTempPath(), $"amc-icy-source-{Guid.NewGuid():N}.mp3");
    try
    {
        var format = new WaveFormat(44_100, 16, 2);
        using (var recorder = RadioMp3Recorder.Start(mp3Path, format))
        {
            var pcm = new byte[format.AverageBytesPerSecond];
            for (var frame = 0; frame < format.SampleRate; frame++)
            {
                var sample = (short)(Math.Sin(2 * Math.PI * 440 * frame / format.SampleRate) * short.MaxValue * 0.1);
                var offset = frame * format.BlockAlign;
                BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(offset, 2), sample);
                BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(offset + 2, 2), sample);
            }
            recorder.Write(pcm, 0, pcm.Length);
            recorder.Stop();
        }
        var mp3 = File.ReadAllBytes(mp3Path);
        Assert(
            AccessibleMediaController.Core.LocalMedia.Mp3StructureProbe.TryFindConsecutiveFrameOffset(mp3, out _),
            "Testowy plik MP3 nie zawiera dwóch rozpoznanych ramek.");
        return mp3;
    }
    finally
    {
        if (File.Exists(mp3Path)) File.Delete(mp3Path);
    }
}

static void TestIcyFrameRadio()
{
    // Jak u foobar2000: własne połączenie ICY idzie za przekierowaniem CDN,
    // składa ramki MP3 z drobnych pakietów i oddaje tytuł utworu.
    var mp3 = CreateTestMp3();
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    var releaseServer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var server = Task.Run(async () =>
    {
        static async Task<string> ReadRequestAsync(NetworkStream stream)
        {
            var request = new StringBuilder();
            var one = new byte[1];
            while (!request.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal)
                   && await stream.ReadAsync(one) == 1)
                request.Append((char)one[0]);
            return request.ToString();
        }

        using (var redirect = await listener.AcceptTcpClientAsync())
        {
            var stream = redirect.GetStream();
            await ReadRequestAsync(stream);
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 302 Found\r\nLocation: /live?token=1\r\n\r\n"));
        }
        using var connection = await listener.AcceptTcpClientAsync();
        var live = connection.GetStream();
        var request = await ReadRequestAsync(live);
        Assert(request.StartsWith("GET /live?token=1 ", StringComparison.Ordinal),
            "Klient nie poszedł za przekierowaniem stacji.");
        Assert(request.Contains("Icy-MetaData: 1", StringComparison.OrdinalIgnoreCase),
            "Klient nie poprosił o tytuł bieżącego utworu.");
        const int metadataInterval = 1_024;
        await live.WriteAsync(Encoding.ASCII.GetBytes(
            $"HTTP/1.0 200 OK\r\nContent-Type: audio/mpeg\r\nicy-metaint: {metadataInterval}\r\n\r\n"));
        var metadataText = Encoding.UTF8.GetBytes("StreamTitle='Artysta - Utwór';");
        var metadata = new byte[(metadataText.Length + 15) / 16 * 16];
        metadataText.CopyTo(metadata, 0);
        for (var offset = 0; offset < mp3.Length; offset += metadataInterval)
        {
            var count = Math.Min(metadataInterval, mp3.Length - offset);
            for (var sent = 0; sent < count; sent += 257)
            {
                await live.WriteAsync(mp3.AsMemory(offset + sent, Math.Min(257, count - sent)));
                await live.FlushAsync();
            }
            if (count == metadataInterval)
            {
                await live.WriteAsync(new[] { (byte)(metadata.Length / 16) });
                await live.WriteAsync(metadata);
            }
        }
        await releaseServer.Task;
    });

    try
    {
        using var provider = IcyFrameRadioWaveProvider.TryOpenAsync(
                $"http://127.0.0.1:{port}/stacja",
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        Assert(provider is not null && provider.Codec == "MP3", "Własne połączenie ICY nie otworzyło stacji MP3.");
        Assert(provider!.WaveFormat.SampleRate == 44_100, "Dekoder MP3 Windows podał złą częstotliwość.");
        var buffer = new byte[provider.WaveFormat.AverageBytesPerSecond / 4];
        Assert(provider.Read(buffer, 0, buffer.Length) > 0, "Własne połączenie ICY nie zwróciło dźwięku.");
        Assert(provider.StreamTitle == "Artysta - Utwór", "Własne połączenie ICY nie odczytało tytułu utworu.");
        releaseServer.TrySetResult();
        Assert(server.Wait(TimeSpan.FromSeconds(2)), "Testowy serwer ICY nie zakończył odpowiedzi.");
        Console.WriteLine("OK: radio przez własne połączenie ICY z przekierowaniem i tytułem");
    }
    finally
    {
        releaseServer.TrySetResult();
        listener.Stop();
    }
}

static void TestLegacyIcyMp3Stream()
{
    var mp3 = CreateTestMp3();

    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var endpoint = (IPEndPoint)listener.LocalEndpoint;
    var releaseServer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var server = Task.Run(async () =>
    {
        using var connection = await listener.AcceptTcpClientAsync();
        await using var stream = connection.GetStream();
        var request = new byte[4_096];
        var requestLength = 0;
        while (requestLength < request.Length)
        {
            var read = await stream.ReadAsync(request.AsMemory(requestLength, 1));
            if (read == 0) throw new EndOfStreamException("Klient nie wysłał pełnego żądania.");
            requestLength += read;
            if (requestLength >= 4
                && request[requestLength - 4] == '\r'
                && request[requestLength - 3] == '\n'
                && request[requestLength - 2] == '\r'
                && request[requestLength - 1] == '\n') break;
        }
        Assert(
            Encoding.ASCII.GetString(request, 0, requestLength)
                .Contains("Icy-MetaData: 1", StringComparison.OrdinalIgnoreCase),
            "Klient zgodności nie poprosił o tytuł bieżącego utworu.");
        const int metadataInterval = 4_096;
        var header = Encoding.ASCII.GetBytes(
            "ICY 200 OK\r\n" +
            "Content-Type: audio/mpeg\r\n" +
            "icy-name: Stacja testowa\r\n" +
            $"icy-metaint: {metadataInterval}\r\n\r\n");
        await stream.WriteAsync(header);
        // A real radio delivers one MP3 frame across multiple TCP packets.
        // Sending one large buffer hid a regression where a short network
        // read was incorrectly treated as the permanent end of the station.
        var metadataText = Encoding.UTF8.GetBytes("StreamTitle='Artysta testowy - Utwór testowy';");
        var metadataBlocks = (metadataText.Length + 15) / 16;
        var metadata = new byte[metadataBlocks * 16];
        metadataText.CopyTo(metadata, 0);
        for (var offset = 0; offset < mp3.Length;)
        {
            var segmentLength = Math.Min(metadataInterval, mp3.Length - offset);
            for (var sent = 0; sent < segmentLength; sent += 257)
            {
                var count = Math.Min(257, segmentLength - sent);
                await stream.WriteAsync(mp3.AsMemory(offset + sent, count));
                await stream.FlushAsync();
                await Task.Delay(1);
            }
            offset += segmentLength;
            if (segmentLength == metadataInterval)
            {
                await stream.WriteAsync(new byte[] { (byte)metadataBlocks });
                await stream.WriteAsync(metadata);
            }
        }
        await releaseServer.Task;
    });

    try
    {
        using var reader = LegacyIcyMp3StreamReader.OpenAsync(
                $"http://127.0.0.1:{endpoint.Port}/;.mp3",
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        Assert(reader.WaveFormat.SampleRate == 44_100, "Strumień ICY podał złą częstotliwość.");
        Assert(reader.WaveFormat.Encoding == WaveFormatEncoding.IeeeFloat,
            "Strumień ICY nie został znormalizowany do bezpiecznego formatu float.");
        Assert(reader.StreamTitle == "Artysta testowy - Utwór testowy",
            "Dekoder ICY nie zachował tytułu odczytanego podczas przygotowania.");
        var buffer = new byte[16_384];
        Assert(reader.Read(buffer, 0, buffer.Length) > 0, "Strumień ICY nie zwrócił dźwięku.");
        releaseServer.TrySetResult();
        Assert(server.Wait(TimeSpan.FromSeconds(2)), "Testowy serwer ICY nie zakończył odpowiedzi.");
        Console.WriteLine("OK: starszy strumień radiowy ICY MP3");
    }
    finally
    {
        releaseServer.TrySetResult();
        listener.Stop();
    }
}

static void TestLegacyIcyCancellation()
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var endpoint = (IPEndPoint)listener.LocalEndpoint;
    var server = Task.Run(async () =>
    {
        try
        {
            using var connection = await listener.AcceptTcpClientAsync();
            await Task.Delay(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or SocketException)
        {
        }
    });
    try
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var _ = LegacyIcyMp3StreamReader.OpenAsync(
                    $"http://127.0.0.1:{endpoint.Port}/stream",
                    cancellation.Token)
                .GetAwaiter()
                .GetResult();
            throw new InvalidOperationException("Nie anulowano oczekiwania na odpowiedź radia.");
        }
        catch (OperationCanceledException)
        {
            Assert(stopwatch.Elapsed < TimeSpan.FromSeconds(2), "Anulowanie starego połączenia radia trwało zbyt długo.");
        }
        Console.WriteLine("OK: szybkie przełączanie anuluje oczekiwanie na starszy strumień");
    }
    finally
    {
        listener.Stop();
        _ = server.ContinueWith(_ => { }, TaskScheduler.Default);
    }
}

static void TestBassCancellation()
{
    Assert(BassRadioWaveProvider.IsAvailable, "Nie załadowano dołączonego dekodera BASS.");
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var endpoint = (IPEndPoint)listener.LocalEndpoint;
    var server = Task.Run(async () =>
    {
        try
        {
            using var connection = await listener.AcceptTcpClientAsync();
            await Task.Delay(TimeSpan.FromSeconds(5));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or SocketException)
        {
        }
    });
    try
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var _ = BassRadioWaveProvider.OpenAsync(
                    $"http://127.0.0.1:{endpoint.Port}/stream",
                    cancellation.Token)
                .GetAwaiter()
                .GetResult();
            throw new InvalidOperationException("BASS nie anulował oczekiwania na odpowiedź radia.");
        }
        catch (OperationCanceledException)
        {
            Assert(stopwatch.Elapsed < TimeSpan.FromSeconds(2),
                "Anulowanie połączenia BASS trwało zbyt długo.");
        }
        Console.WriteLine("OK: BASS jest dostępny i anuluje nieaktualne połączenie");
    }
    finally
    {
        listener.Stop();
        _ = server.ContinueWith(_ => { }, TaskScheduler.Default);
    }
}

static void TestLiveBassRadio(string source)
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
    using var reader = BassRadioWaveProvider.OpenAsync(source, cancellation.Token)
        .GetAwaiter()
        .GetResult();
    var buffer = new byte[32_768];
    var decodedBytes = 0;
    for (var attempt = 0; attempt < 4; attempt++)
    {
        var read = reader.Read(buffer, 0, buffer.Length);
        Assert(read > 0, $"BASS zakończył internetowy strumień po {decodedBytes} bajtach dźwięku.");
        decodedBytes += read;
    }
    Assert(decodedBytes > 0, "BASS nie zdekodował internetowego radia.");
    Console.WriteLine($"OK: internetowy strumień przez BASS, {reader.WaveFormat}");
}

static void TestLiveHlsRadio(string source)
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(25));
    using var reader = FfmpegRadioWaveProvider.TryOpenAsync(source, cancellation.Token)
        .GetAwaiter()
        .GetResult() ?? throw new InvalidOperationException("Nie znaleziono FFmpeg dla testu HLS.");
    var buffer = new byte[32_768];
    var read = reader.Read(buffer, 0, buffer.Length);
    Assert(read > 0, "FFmpeg nie zwrócił dźwięku z transmisji HLS.");
    Assert(reader.WaveFormat.SampleRate == 48_000 && reader.WaveFormat.Channels == 2,
        "FFmpeg zwrócił nieoczekiwany format wyjściowy.");
    Console.WriteLine($"OK: dźwięk z transmisji HLS przez FFmpeg, {reader.WaveFormat}");
}

static void TestLiveSystemRadio(string source)
{
    using var reader = new MediaFoundationReader(source);
    var buffer = new byte[32_768];
    Assert(reader.Read(buffer, 0, buffer.Length) > 0,
        "Dekoder systemowy nie zwrócił dźwięku ze zwykłego strumienia.");
    Console.WriteLine($"OK: zwykły strumień przez dekoder systemowy, {reader.WaveFormat}");
}

static void TestLiveLegacyRadio(string source)
{
    using var legacyStream = LegacyIcyAudioStream.OpenAsync(source, CancellationToken.None)
        .GetAwaiter()
        .GetResult();
    IWaveProvider reader;
    IDisposable readerLifetime;
    string decoder;
    if (legacyStream.IsOgg)
    {
        var vorbis = new LiveVorbisWaveProvider(legacyStream);
        reader = vorbis;
        readerLifetime = vorbis;
        decoder = "OGG/Vorbis";
    }
    else if (legacyStream.IsAac)
    {
        throw new NotSupportedException("Testowany starszy strumień AAC wymaga zgodnego wariantu MP3.");
    }
    else
    {
        legacyStream.Dispose();
        var mp3 = LegacyIcyMp3StreamReader.OpenAsync(source, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        reader = mp3;
        readerLifetime = mp3;
        decoder = "MP3";
    }

    using (readerLifetime)
    {
        var buffer = new byte[Math.Max(16_384, reader.WaveFormat.AverageBytesPerSecond / 10)];
        long decodedBytes = 0;
        for (var index = 0; index < 12; index++)
        {
            var read = reader.Read(buffer, 0, buffer.Length);
            Assert(read > 0, $"Internetowy strumień ICY zakończył się po {decodedBytes} bajtach dźwięku.");
            decodedBytes += read;
        }
        Console.WriteLine($"OK: internetowy strumień ICY {decoder}, {reader.WaveFormat}");
    }
}

static void TestRadioCompatibilityCandidates()
{
    var programOne = RadioStreamResolver.GetPlaybackCandidates(
        "http://stream3.polskieradio.pl:8950/;.mp3");
    Assert(
        programOne.Count == 2 && programOne[0] == "http://mp3.polskieradio.pl:8900/;.mp3",
        "Nie wybrano zgodnego MP3 dla Programu 1.");

    var programTwo = RadioStreamResolver.GetPlaybackCandidates(
        "http://stream3.polskieradio.pl:8952/;.mp3");
    Assert(
        programTwo.Count == 2 && programTwo[0].Contains(":8902/", StringComparison.Ordinal),
        "Nie wybrano zgodnego MP3 dla Programu 2.");

    var programThree = RadioStreamResolver.GetPlaybackCandidates(
        "http://stream3.polskieradio.pl:8954/;.mp3");
    Assert(
        programThree.Count == 2 && programThree[0] == "http://mp3.polskieradio.pl:8904/;.mp3",
        "Nie wybrano zgodnego MP3 dla Programu 3.");

    var hlsProgramFour = RadioStreamResolver.GetPlaybackCandidates(
        "https://stream14.polskieradio.pl/pr4/pr4.sdp/playlist.m3u8");
    Assert(
        hlsProgramFour.Count == 2
        && hlsProgramFour[0] == "https://stream14.polskieradio.pl/pr4/pr4.sdp/playlist.m3u8"
        && hlsProgramFour[1].Contains(":8906/", StringComparison.Ordinal),
        "HLS Programu 4 powinien poprzedzać awaryjny wariant MP3.");

    var hlsProgramThree = RadioStreamResolver.GetPlaybackCandidates(
        "https://stream13.polskieradio.pl/pr3/pr3.sdp/playlist.m3u8");
    Assert(
        hlsProgramThree.Count == 2
        && hlsProgramThree[0] == "https://stream13.polskieradio.pl/pr3/pr3.sdp/playlist.m3u8"
        && hlsProgramThree[1] == "http://mp3.polskieradio.pl:8904/;.mp3",
        "HLS Trójki powinien poprzedzać awaryjny wariant MP3.");

    var chopin = RadioStreamResolver.GetPlaybackCandidates(
        "http://stream3.polskieradio.pl:8960/;");
    Assert(
        chopin.Count == 2 && chopin[0] == "http://mp3.polskieradio.pl:8910/;.mp3",
        "Nie wybrano zgodnego MP3 dla Radia Chopin.");

    var eska = RadioStreamResolver.GetPlaybackCandidates(
        "https://radio.stream.smcdn.pl/icradio-p/2180-1.aac/playlist.m3u8");
    Assert(
        eska.Count == 2
        && eska[0] == "https://radio.stream.smcdn.pl/icradio-p/2180-1.aac/playlist.m3u8"
        && eska[1] == "http://ic2.smcdn.pl/2180-1.mp3",
        "HLS Eski powinien poprzedzać awaryjny wariant MP3.");

    var unrelated = "https://radio.example/live.mp3";
    var unchanged = RadioStreamResolver.GetPlaybackCandidates(unrelated);
    Assert(unchanged.Count == 1 && unchanged[0] == unrelated, "Zmieniono nieznany adres stacji.");
    Assert(
        RadioMediaOutput.ShouldPreferBass("http://mp3.polskieradio.pl:8900/;.mp3")
        && RadioMediaOutput.ShouldPreferBass("http://stream.radioemaus.pl:8000/oggstream"),
        "Nie wybrano BASS dla rozpoznanego starszego strumienia.");
    Assert(
        !RadioMediaOutput.ShouldPreferBass("https://n19a-eu.rcs.revma.com/an1ugyygzk8uv"),
        "Zwykły strumień Radia 357 nie powinien oczekiwać najpierw na BASS.");
    Console.WriteLine("OK: bezpieczne warianty zgodności znanych stacji");
}

static void TestRadioReconnectFormatCompatibility()
{
    var expected = WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2);
    var same = WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2);
    var differentRate = WaveFormat.CreateIeeeFloatWaveFormat(44_100, 2);
    var differentChannels = WaveFormat.CreateIeeeFloatWaveFormat(48_000, 1);
    var differentEncoding = new WaveFormat(48_000, 16, 2);

    Assert(
        RadioMediaOutput.AreCompatibleRadioFormats(expected, same),
        "Odrzucono zgodny format po ponownym połączeniu radia.");
    Assert(
        !RadioMediaOutput.AreCompatibleRadioFormats(expected, differentRate),
        "Zaakceptowano zmianę częstotliwości bez przebudowy toru radia.");
    Assert(
        !RadioMediaOutput.AreCompatibleRadioFormats(expected, differentChannels),
        "Zaakceptowano zmianę liczby kanałów bez przebudowy toru radia.");
    Assert(
        !RadioMediaOutput.AreCompatibleRadioFormats(expected, differentEncoding),
        "Zaakceptowano zmianę kodowania bez przebudowy toru radia.");
    Console.WriteLine("OK: bezpieczna zgodność formatu przy ponownym łączeniu radia");
}

static void TestCompleteOutputChainMonitor()
{
    var inner = new BlockingSampleProvider();
    var monitor = new DecoderReadMonitorSampleProvider(inner);
    var readTask = Task.Run(() => monitor.Read(new float[1_024], 0, 1_024));
    Assert(inner.ReadStarted.Wait(TimeSpan.FromSeconds(1)), "Końcowy tor dźwięku nie rozpoczął odczytu.");
    Assert(monitor.IsReadStalled(TimeSpan.Zero), "Nie wykryto zatrzymania pełnego toru dźwięku.");
    inner.AllowReadToFinish.Set();
    Assert(readTask.Wait(TimeSpan.FromSeconds(1)), "Nie zakończono testu pełnego toru dźwięku.");
    inner.Dispose();
    Console.WriteLine("OK: nadzór obejmuje pełny tor dekodera i zmiany prędkości");
}

static void TestInvalidSamplesAreSilenced()
{
    var monitor = new DecoderReadMonitorSampleProvider(new InvalidSampleProvider());
    var buffer = new float[8];
    var read = monitor.Read(buffer, 0, buffer.Length);
    Assert(read == buffer.Length, "Nie odczytano testowych próbek.");
    Assert(buffer.All(float.IsFinite), "Nieprawidłowa próbka dotarła do urządzenia audio.");
    Assert(buffer[1] == 0f && buffer[2] == 0f, "Nie zastąpiono NaN i nieskończoności ciszą.");
    Console.WriteLine("OK: nieprawidłowe próbki są bezpiecznie zastępowane ciszą");
}

static void TestPlaybackAudioProcessors()
{
    var loudSource = new PositionedConstantSampleProvider(1_000, 1, 0.90f, 10_000);
    var loudNormalizer = new LoudnessNormalizationSampleProvider(loudSource, enabled: true);
    var loudBuffer = new float[100];
    Assert(loudNormalizer.Read(loudBuffer, 0, loudBuffer.Length) == loudBuffer.Length,
        "Normalizator nie zwrócił głośnego bloku testowego.");
    Assert(loudBuffer.Max(Math.Abs) <= 0.98f && loudBuffer.Average(Math.Abs) < 0.30f,
        "Normalizator nie ograniczył głośnego utworu albo dopuścił przesterowanie.");

    var quietSource = new PositionedConstantSampleProvider(1_000, 1, 0.05f, 10_000);
    var quietNormalizer = new LoudnessNormalizationSampleProvider(quietSource, enabled: true);
    var quietBuffer = new float[100];
    quietNormalizer.Read(quietBuffer, 0, quietBuffer.Length);
    Assert(quietBuffer.Average(Math.Abs) > 0.10f && quietBuffer.Max(Math.Abs) <= 0.98f,
        "Normalizator nie podniósł bezpiecznie cichego utworu.");

    var transitionSource = new PositionedConstantSampleProvider(1_000, 1, 1f, 1_000);
    var transition = new TrackTransitionSampleProvider(
        transitionSource,
        () => transitionSource.Position,
        () => transitionSource.Duration,
        fadeDurationMilliseconds: 100);
    Assert(WindowsMediaOutput.SmoothTrackTransitionDuration == TimeSpan.FromSeconds(4),
        "Łagodne przejście nie rozpoczyna wyciszenia cztery sekundy przed końcem.");
    var transitionBuffer = new float[100];
    transition.Read(transitionBuffer, 0, transitionBuffer.Length);
    Assert(transitionBuffer[0] < transitionBuffer[^1],
        "Łagodne wejście nie zwiększa poziomu początku utworu.");
    Assert(transitionBuffer[24] < 0.20f,
        "Łagodne wejście nadal używa gwałtownej, liniowej zmiany poziomu.");
    transitionSource.PositionFrames = 900;
    transition.Read(transitionBuffer, 0, transitionBuffer.Length);
    Assert(transitionBuffer[0] > transitionBuffer[^1] && transitionBuffer[^1] <= 0.01f,
        "Łagodne wyjście nie wygasza naturalnego końca utworu.");

    var manualSource = new PositionedConstantSampleProvider(1_000, 1, 1f, 10_000)
    {
        PositionFrames = 5_000
    };
    var manualTransition = new TrackTransitionSampleProvider(
        manualSource,
        () => manualSource.Position,
        () => manualSource.Duration,
        fadeDurationMilliseconds: 100);
    manualTransition.Read(transitionBuffer, 0, transitionBuffer.Length);
    manualTransition.BeginManualFadeOut();
    manualTransition.Read(transitionBuffer, 0, transitionBuffer.Length);
    Assert(transitionBuffer[0] > transitionBuffer[^1] && transitionBuffer[^1] <= 0.01f,
        "Ręczna zmiana utworu nie wygasza poprzedniego toru.");
    Console.WriteLine("OK: normalizacja i łagodne przejścia lokalnego dźwięku");
}

static void TestFormatMetadata(string mediaPath)
{
    Assert(File.Exists(mediaPath), $"Nie istnieje plik testowy: {mediaPath}");
    var result = WindowsMediaOutput.TryReadMetadataAsync(
            mediaPath,
            TimeSpan.FromSeconds(5))
        .GetAwaiter()
        .GetResult();
    Assert(!result.TimedOut, $"Odczyt formatu przekroczył limit: {mediaPath}");
    Assert(result.Success, $"Nie odczytano formatu: {mediaPath}");
    Assert(result.Duration > TimeSpan.Zero, $"Format nie podał czasu: {mediaPath}");
    Assert(result.SampleRateHz > 0, $"Format nie podał częstotliwości: {mediaPath}");
    Console.WriteLine($"OK: {Path.GetExtension(mediaPath).ToUpperInvariant()}, {result.Duration}, {result.SampleRateHz} Hz");
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AddGranuleOffset(byte[] data, long sampleOffset)
{
    var pageOffset = 0;
    while (pageOffset <= data.Length - 27)
    {
        if (data[pageOffset] != (byte)'O'
            || data[pageOffset + 1] != (byte)'g'
            || data[pageOffset + 2] != (byte)'g'
            || data[pageOffset + 3] != (byte)'S')
        {
            throw new InvalidDataException("Nieprawidłowy nagłówek strony OGG w pliku testowym.");
        }

        var segmentCount = data[pageOffset + 26];
        var segmentTableEnd = checked(pageOffset + 27 + segmentCount);
        if (segmentTableEnd > data.Length) throw new InvalidDataException("Niepełna tablica segmentów OGG.");

        var bodyLength = 0;
        for (var index = 0; index < segmentCount; index++)
        {
            bodyLength += data[pageOffset + 27 + index];
        }
        var pageLength = checked(27 + segmentCount + bodyLength);
        if (pageOffset + pageLength > data.Length) throw new InvalidDataException("Niepełna strona OGG.");

        var granule = BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(pageOffset + 6, sizeof(long)));
        if (granule > 0)
        {
            BinaryPrimitives.WriteInt64LittleEndian(
                data.AsSpan(pageOffset + 6, sizeof(long)),
                checked(granule + sampleOffset));
            data.AsSpan(pageOffset + 22, sizeof(uint)).Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(
                data.AsSpan(pageOffset + 22, sizeof(uint)),
                CalculateOggChecksum(data.AsSpan(pageOffset, pageLength)));
        }

        pageOffset += pageLength;
    }

    if (pageOffset != data.Length) throw new InvalidDataException("Dodatkowe dane za ostatnią stroną OGG.");
}

static uint CalculateOggChecksum(ReadOnlySpan<byte> page)
{
    const uint polynomial = 0x04C11DB7;
    uint checksum = 0;
    foreach (var value in page)
    {
        checksum ^= (uint)value << 24;
        for (var bit = 0; bit < 8; bit++)
        {
            checksum = (checksum & 0x80000000) != 0
                ? (checksum << 1) ^ polynomial
                : checksum << 1;
        }
    }
    return checksum;
}

static void TestYouTubeChannelFeedAddresses()
{
    var channelFeed = YouTubeChannelFeedClient.TryBuildFeedAddress("UCrJAuStJc0Hs4PqBir-baOw", true);
    Assert(channelFeed?.AbsoluteUri
           == "https://www.youtube.com/feeds/videos.xml?channel_id=UCrJAuStJc0Hs4PqBir-baOw",
        "Adres kanałowego źródła dat YouTube jest nieprawidłowy.");
    var playlistFeed = YouTubeChannelFeedClient.TryBuildFeedAddress("PL1234567890", false);
    Assert(playlistFeed?.AbsoluteUri
           == "https://www.youtube.com/feeds/videos.xml?playlist_id=PL1234567890",
        "Adres playlistowego źródła dat YouTube jest nieprawidłowy.");
    Assert(YouTubeChannelFeedClient.TryBuildFeedAddress(string.Empty, true) is null
           && YouTubeChannelFeedClient.TryBuildFeedAddress("a", true) is null
           && YouTubeChannelFeedClient.TryBuildFeedAddress("UC/../etc", true) is null
           && YouTubeChannelFeedClient.TryBuildFeedAddress("UC?x=1", true) is null
           && YouTubeChannelFeedClient.TryBuildFeedAddress(new string('U', 200), true) is null,
        "Niebezpieczny albo pusty identyfikator kolekcji nie został odrzucony.");
    Console.WriteLine("OK: adresy kanałowego źródła dat YouTube są budowane bezpiecznie");
}

static void TestYouTubeChannelFeedParsing()
{
    const string feed = """
        <?xml version="1.0" encoding="UTF-8"?>
        <feed xmlns:yt="http://www.youtube.com/xml/schemas/2015"
              xmlns="http://www.w3.org/2005/Atom">
          <title>72.dominikanie</title>
          <entry>
            <yt:videoId>sffEm2k2hK0</yt:videoId>
            <title>Skąd wiem, co dobre, a co złe?</title>
            <published>2026-09-10T13:00:26+00:00</published>
          </entry>
          <entry>
            <yt:videoId>Z_M-GBTKuzw</yt:videoId>
            <title>Zrezygnuj z siebie</title>
            <published>2026-09-04T09:15:00+02:00</published>
          </entry>
          <entry>
            <yt:videoId>bez-daty-01</yt:videoId>
            <title>Materiał bez daty</title>
            <published>to nie jest data</published>
          </entry>
          <entry>
            <yt:videoId>short123456</yt:videoId>
            <title>Short</title>
            <published>2026-09-02T10:00:00+00:00</published>
            <link rel="alternate" href="https://www.youtube.com/shorts/short123456" />
          </entry>
          <entry>
            <yt:videoId>zly/znak</yt:videoId>
            <title>Odrzucony identyfikator</title>
            <published>2026-09-01T00:00:00+00:00</published>
          </entry>
        </feed>
        """;
    var entries = YouTubeChannelFeedClient.ParseEntries(feed);
    Assert(entries.Count == 4,
        "Kanałowe źródło dat YouTube nie odrzuciło materiału o niebezpiecznym identyfikatorze.");
    Assert(entries["short123456"].IsShort && !entries["sffEm2k2hK0"].IsShort,
        "Adres Shorts w RSS musi odróżniać krótki film od zwykłego.");
    Assert(entries["sffEm2k2hK0"].Published == new DateTimeOffset(2026, 9, 10, 13, 0, 26, TimeSpan.Zero)
           && entries["sffEm2k2hK0"].Title == "Skąd wiem, co dobre, a co złe?",
        "Dokładna data publikacji albo tytuł nie zostały odczytane z kanałowego źródła.");
    Assert(entries["Z_M-GBTKuzw"].Published == new DateTimeOffset(2026, 9, 4, 7, 15, 0, TimeSpan.Zero),
        "Data publikacji z przesunięciem strefy nie została przeliczona na czas powszechny.");
    Assert(entries["bez-daty-01"].Published is null
           && entries["bez-daty-01"].Title == "Materiał bez daty",
        "Nieprawidłowa data nie została pominięta z zachowaniem tytułu.");
    Assert(YouTubeChannelFeedClient.ParseEntries("to nie jest XML").Count == 0
           && YouTubeChannelFeedClient.ParseEntries(
                  "<html xmlns=\"http://www.w3.org/1999/xhtml\"><body/></html>").Count == 0,
        "Uszkodzona odpowiedź kanałowego źródła dat nie została odrzucona bez wyjątku.");
    Console.WriteLine("OK: kanałowe źródło dat YouTube podaje dokładne daty i oryginalne tytuły");
}

static void TestPodcastFeedClient()
{
    const string feedXml = """
        <rss version="2.0"><channel><title>Podcast sieciowy</title>
          <item><guid>1</guid><title>Odcinek</title>
            <enclosure url="https://cdn.example.test/audio.mp3" type="audio/mpeg" />
          </item>
        </channel></rss>
        """;
    var handler = new PodcastHttpHandler(request =>
    {
        if (request.RequestUri == new Uri("https://example.test/start"))
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Redirect);
            redirect.Headers.Location = new Uri("/feed.xml", UriKind.Relative);
            return redirect;
        }
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(feedXml, Encoding.UTF8, "application/rss+xml")
        };
    });
    using var client = new PodcastFeedClient(handler, TimeSpan.FromSeconds(2));
    var feed = client.FetchAsync(new Uri("https://example.test/start"), CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(feed.Title == "Podcast sieciowy", "Klient nie odczytał kanału po bezpiecznym przekierowaniu.");
    Assert(feed.Episodes.Count == 1, "Klient nie odczytał metadanych odcinka.");
    Assert(handler.Requests.Count == 2, "Klient wykonał nieoczekiwaną liczbę żądań.");
    Assert(handler.Requests.All(uri => uri.Host == "example.test"), "Klient pobrał plik audio zamiast samych metadanych kanału.");

    Console.WriteLine("OK: ograniczony klient kanałów podcastów");
}

static void TestSoundCloudPodcastClient()
{
    const string profileHtml = """
        <html><body><script>
        window.__sc_hydration = [
          {"hydratable":"user","data":{
            "id":878535568,
            "urn":"soundcloud:users:878535568",
            "permalink":"redakcja",
            "username":"Redakcja"
          }}
        ];</script></body></html>
        """;
    var handler = new PodcastHttpHandler(request =>
    {
        Assert(request.RequestUri == new Uri("https://soundcloud.com/redakcja"),
            "Resolver SoundCloud wysłał żądanie pod nieoczekiwany adres.");
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(profileHtml, Encoding.UTF8, "text/html")
        };
    });
    using var client = new SoundCloudPodcastClient(handler, TimeSpan.FromSeconds(2));
    var feed = client.ResolveFeedAddressAsync(
            new Uri("https://www.soundcloud.com/redakcja/?utm_source=test"),
            CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(
        feed == new Uri(
            "https://feeds.soundcloud.com/users/soundcloud:users:878535568/sounds.rss"),
        "Profil SoundCloud nie został rozwiązany do publicznego RSS.");
    Assert(handler.Requests.Count == 1,
        "Resolver SoundCloud wykonał nieoczekiwaną liczbę żądań.");

    Assert(SoundCloudPodcastClient.TryNormalizeFeedAddress(
               new Uri("http://feeds.soundcloud.com/users/soundcloud:users:878535568/sounds.rss"),
               out var normalizedFeed)
           && normalizedFeed.Scheme == "https",
        "Bezpośredni RSS SoundCloud nie został rozpoznany i znormalizowany.");
    Assert(!SoundCloudPodcastClient.IsSoundCloudAddress(
               new Uri("https://soundcloud.com/redakcja/pojedynczy-utwor"))
           && !SoundCloudPodcastClient.IsSoundCloudAddress(
               new Uri("https://soundcloud.com/search?q=redakcja"))
           && !SoundCloudPodcastClient.IsSoundCloudAddress(
               new Uri("https://uzytkownik:haslo@soundcloud.com/redakcja")),
        "Resolver SoundCloud zaakceptował utwór, wyszukiwanie albo dane logowania.");
    Assert(SoundCloudPodcastClient.IsSoundCloudSearchResult(new MediaItem
        {
            Id = "podcast-directory:apple:1",
            Title = "Podcast SoundCloud",
            Source = normalizedFeed.AbsoluteUri
        }),
        "Wynik katalogu z RSS SoundCloud nie dostał jawnego rodzaju źródła.");
    Console.WriteLine("OK: publiczny profil SoundCloud prowadzi do podcastowego RSS");
}

static void TestSoundCloudPodcastDirectoryClient()
{
    var client = new SoundCloudPodcastDirectoryClient();
    var dominicans = client.SearchAsync("Dominikanie", CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(dominicans.Count == 3,
        "Katalog SoundCloud nie zwrócił trzech zweryfikowanych polskich podcastów.");

    var freta = client.SearchAsync("Dominikanie Freta", CancellationToken.None)
        .GetAwaiter().GetResult();
    var sluzew = client.SearchAsync("dominikanie sluzew", CancellationToken.None)
        .GetAwaiter().GetResult();
    var rzeszow = client.SearchAsync("Rzeszów", CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(freta is [{ Title: "Freta10" }]
           && sluzew is [{ Title: "Dominikanie Służew" }]
           && rzeszow is [{ Title: "Dominikanie – Rzeszów" }],
        "Katalog SoundCloud nie wyszukuje polskich znaków albo nazw klasztorów.");
    Assert(client.SearchAsync("Dominikanie Jarosław", CancellationToken.None)
            .GetAwaiter().GetResult().Count == 0,
        "Katalog SoundCloud reklamuje profil bez odcinków w RSS.");

    foreach (var item in dominicans)
    {
        Assert(item.Kind == MediaItemKind.Podcast
               && item.IsAvailable
               && !item.IsInLibrary
               && SoundCloudPodcastClient.IsSoundCloudSearchResult(item)
               && Uri.TryCreate(item.Source, UriKind.Absolute, out var feed)
               && feed.Host.Equals(
                   "feeds.soundcloud.com",
                   StringComparison.OrdinalIgnoreCase)
               && Uri.TryCreate(item.PublicUri, UriKind.Absolute, out var profile)
               && profile.Host.Equals(
                   "soundcloud.com",
                   StringComparison.OrdinalIgnoreCase),
            "Wynik polskiego katalogu SoundCloud nie jest zwykłym podcastem RSS.");
        Assert(!item.AccessibleLabel.Contains(item.ExternalId!, StringComparison.Ordinal)
               && !item.AccessibleLabel.Contains(item.Id, StringComparison.Ordinal),
            "Etykieta katalogu SoundCloud ujawnia techniczny identyfikator.");
    }
    Console.WriteLine(
        "OK: Ctrl+F znajduje zweryfikowane polskie podcasty SoundCloud bez konta");
}

static void TestLiveSoundCloudPodcast(string profileUrl)
{
    using var resolver = new SoundCloudPodcastClient();
    var feedAddress = resolver.ResolveFeedAddressAsync(
            new Uri(profileUrl, UriKind.Absolute),
            CancellationToken.None)
        .GetAwaiter().GetResult();
    using var feeds = new PodcastFeedClient();
    var feed = feeds.FetchAsync(feedAddress, CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(feed.Episodes.Count > 0,
        "Publiczny RSS SoundCloud nie zwrócił odcinków.");
    Assert(feed.Episodes.All(episode =>
            episode.MediaUri.IsAbsoluteUri
            && episode.MediaUri.Scheme is "http" or "https"
            && (episode.MediaType ?? string.Empty).StartsWith(
                "audio/",
                StringComparison.OrdinalIgnoreCase)),
        "RSS SoundCloud nie zwrócił zwykłych plików audio podcastu.");
    using var audioClient = new HttpClient(new HttpClientHandler
    {
        AllowAutoRedirect = true,
        AutomaticDecompression = DecompressionMethods.GZip
            | DecompressionMethods.Deflate
            | DecompressionMethods.Brotli,
        UseCookies = false
    })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };
    using var audioRequest = new HttpRequestMessage(
        HttpMethod.Get,
        feed.Episodes[0].MediaUri);
    audioRequest.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 0);
    using var audioResponse = audioClient.SendAsync(
            audioRequest,
            HttpCompletionOption.ResponseHeadersRead,
            CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(audioResponse.IsSuccessStatusCode
           && (audioResponse.Content.Headers.ContentType?.MediaType ?? string.Empty)
               .StartsWith("audio/", StringComparison.OrdinalIgnoreCase),
        "Bezpośredni adres odcinka SoundCloud nie zwrócił pliku audio.");
    Console.WriteLine(
        $"OK: SoundCloud na żywo — {feed.Title}, pliki audio: {feed.Episodes.Count}");
}

static void TestLiveSoundCloudSearch(string query)
{
    using var client = new ApplePodcastDirectoryClient();
    var results = client.SearchAsync(query, CancellationToken.None)
        .GetAwaiter().GetResult();
    var soundCloud = results
        .Where(SoundCloudPodcastClient.IsSoundCloudSearchResult)
        .ToArray();
    Assert(soundCloud.Length > 0,
        "Publiczny katalog nie zwrócił żadnego podcastu SoundCloud.");
    Assert(soundCloud.All(item =>
            Uri.TryCreate(item.Source, UriKind.Absolute, out var address)
            && SoundCloudPodcastClient.TryNormalizeFeedAddress(address, out _)),
        "Wynik wyszukiwania SoundCloud nie wskazuje prawidłowego RSS.");
    Console.WriteLine(
        $"OK: wyszukiwanie SoundCloud na żywo — wyniki: {soundCloud.Length}");
    foreach (var result in soundCloud.Take(5)) Console.WriteLine($"  {result.Title}");
}

static void TestLiveYouTubeRadio(string pageUrl)
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(90));
    var resolved = YouTubeSourceResolver.ResolveLiveAudioAsync(pageUrl, cancellation.Token)
        .GetAwaiter()
        .GetResult();
    Assert(resolved.IsLive, "YouTube: źródło nie zostało oznaczone jako transmisja na żywo.");
    Assert(
        !string.Equals(resolved.PageUrl, resolved.StreamUrl, StringComparison.Ordinal),
        "YouTube: resolver nie oddzielił stabilnej strony od czasowego adresu audio.");
    using var reader = FfmpegRadioWaveProvider.TryOpenAsync(
            resolved.StreamUrl,
            cancellation.Token,
            forceLiveHls: resolved.IsHls)
        .GetAwaiter()
        .GetResult();
    if (reader is null)
        throw new InvalidOperationException("YouTube: FFmpeg nie otworzył rozwiązanego strumienia audio.");
    var bytes = new byte[32_768];
    Assert(reader.Read(bytes, 0, bytes.Length) > 0, "YouTube: strumień nie zwrócił próbek audio.");
    Console.WriteLine($"OK: publiczna transmisja YouTube, {resolved.Title}, przez izolowany resolver i FFmpeg");
}

static void TestPodcastChapterClient()
{
    const string chaptersJson = """
        { "version": "1.2.0", "chapters": [
          { "startTime": 0, "title": "Wprowadzenie" },
          { "startTime": 42.5, "title": "Rozmowa" }
        ] }
        """;
    var handler = new PodcastHttpHandler(request =>
    {
        if (request.RequestUri == new Uri("https://example.test/start"))
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Redirect);
            redirect.Headers.Location = new Uri("/chapters.json", UriKind.Relative);
            return redirect;
        }
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(chaptersJson, Encoding.UTF8, "application/json+chapters")
        };
    });
    using var client = new PodcastChapterClient(handler, TimeSpan.FromSeconds(2));
    var chapters = client.FetchAsync(new Uri("https://example.test/start"), CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(chapters.Count == 2 && chapters[1].Start == TimeSpan.FromSeconds(42.5),
        "Klient nie odczytał zewnętrznych rozdziałów Podcasting 2.0.");
    Assert(handler.Requests.Count == 2,
        "Klient rozdziałów nie obsłużył kontrolowanego przekierowania.");

    const string pageHtml = """
        <html><body><h3>Znaczniki czasu:</h3>
        <p>Wprowadzenie 00:00:00<br />Rozmowa 00:00:42</p></body></html>
        """;
    var pageHandler = new PodcastHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(pageHtml, Encoding.UTF8, "text/html")
    });
    using var pageClient = new PodcastChapterClient(pageHandler, TimeSpan.FromSeconds(2));
    var pageChapters = pageClient.FetchFromEpisodePageAsync(
            new Uri("https://example.test/episode"),
            TimeSpan.FromMinutes(5),
            CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(pageChapters.Count == 2 && pageChapters[1].Start == TimeSpan.FromSeconds(42),
        "Klient nie odtworzył rozdziałów opisanych bezpośrednio na stronie odcinka.");

    var tyfloHandler = new PodcastHttpHandler(request =>
    {
        var content = request.RequestUri?.Host.Equals(
            "new.tyflopodcast.pl",
            StringComparison.OrdinalIgnoreCase) == true
                ? "<html><body>Stara pusta strona</body></html>"
                : pageHtml;
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(content, Encoding.UTF8, "text/html")
        };
    });
    using var tyfloClient = new PodcastChapterClient(tyfloHandler, TimeSpan.FromSeconds(2));
    var migratedChapters = tyfloClient.FetchFromEpisodePageAsync(
            new Uri("https://new.tyflopodcast.pl/2025-09-22/tyfloprzeglad-odcinek-nr-300/"),
            TimeSpan.FromHours(6),
            CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(migratedChapters.Count == 2
           && tyfloHandler.Requests.Count == 2
           && tyfloHandler.Requests[1] == new Uri("https://tyflopodcast.net/tyfloprzeglad-odcinek-nr-300/"),
        "Klient nie ponowił pustej strony starego TyfloPodcastu pod kanonicznym adresem.");
    Console.WriteLine("OK: rozdziały Podcasting 2.0 są pobierane osobno i z limitem");
}

static void TestLivePodcastChapterPage(string address)
{
    using var client = new PodcastChapterClient();
    var chapters = client.FetchFromEpisodePageAsync(
            new Uri(address, UriKind.Absolute),
            TimeSpan.FromHours(12),
            CancellationToken.None)
        .GetAwaiter().GetResult();
    Assert(chapters.Count > 0, "Publiczna strona odcinka nie zwróciła żadnych rozdziałów.");
    Console.WriteLine($"OK: publiczna strona odcinka, rozdziały: {chapters.Count}");
}

static void TestPodcastEpisodeDownloader()
{
    var directory = Path.Combine(Path.GetTempPath(), $"amc-podcast-download-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    try
    {
        var payload = Encoding.UTF8.GetBytes("bezpieczny test odcinka");
        var handler = new PodcastHttpHandler(request =>
        {
            if (request.RequestUri == new Uri("https://example.test/start"))
            {
                var redirect = new HttpResponseMessage(HttpStatusCode.Redirect);
                redirect.Headers.Location = new Uri("/episode.mp3", UriKind.Relative);
                return redirect;
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(payload)
            };
        });
        using (var downloader = new PodcastEpisodeDownloader(handler))
        {
            var finalPath = Path.Combine(directory, "odcinek.mp3");
            var result = downloader.DownloadAsync(
                    new Uri("https://example.test/start"),
                    finalPath,
                    progress: null,
                    CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert(result.Path == finalPath && result.BytesWritten == payload.Length,
                "Pobieranie odcinka nie zwróciło prawidłowej ścieżki albo rozmiaru.");
            Assert(File.ReadAllBytes(finalPath).SequenceEqual(payload),
                "Kompletny odcinek nie został opublikowany bez zmian.");
            Assert(handler.Requests.Count == 2,
                "Pobieranie odcinka nie obsłużyło kontrolowanego przekierowania.");
        }

        var largePayload = new byte[4 * 1024 * 1024];
        var updates = new List<PodcastDownloadProgress>();
        var largeHandler = new PodcastHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(largePayload)
        });
        using (var downloader = new PodcastEpisodeDownloader(largeHandler))
        {
            var largePath = Path.Combine(directory, "duzy-odcinek.mp3");
            var progressClock = Stopwatch.StartNew();
            downloader.DownloadAsync(
                    new Uri("https://example.test/large.mp3"),
                    largePath,
                    new PodcastProgressCollector(updates),
                    CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert(updates.Count >= 1
                && updates.Count <= Math.Ceiling(progressClock.Elapsed.TotalSeconds * 2) + 2,
                "Pobieranie wysłało nadmiarowe powiadomienia o postępie.");
            Assert(updates[^1].BytesReceived == largePayload.Length
                && updates[^1].TotalBytes == largePayload.Length,
                "Ostatnie powiadomienie nie potwierdziło pełnego pobrania.");
        }

        var truncatedHandler = new PodcastHttpHandler(_ =>
        {
            var content = new ByteArrayContent(payload);
            content.Headers.ContentLength = payload.Length + 10;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        using (var downloader = new PodcastEpisodeDownloader(truncatedHandler))
        {
            var truncatedPath = Path.Combine(directory, "niepelny.mp3");
            var rejected = false;
            try
            {
                downloader.DownloadAsync(
                        new Uri("https://example.test/truncated.mp3"),
                        truncatedPath,
                        progress: null,
                        CancellationToken.None)
                    .GetAwaiter().GetResult();
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }
            Assert(rejected && !File.Exists(truncatedPath),
                "Niepełna odpowiedź została błędnie opublikowana jako gotowy odcinek.");
        }
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }

    Console.WriteLine("OK: odporne pobieranie odcinków podcastów");
}

static void TestPodcastEpisodeFileActionKeyboardMap()
{
    Assert(
        MainWindowShortcutRouter.ResolvePodcastEpisodeFileAction(
            Key.D,
            ModifierKeys.Control,
            "podcasts",
            itemContext: true) == CommandIds.DownloadInService,
        "Ctrl+D nie uruchamia pobierania odcinka w Podcastach.");
    Assert(
        MainWindowShortcutRouter.ResolvePodcastEpisodeFileAction(
            Key.S,
            ModifierKeys.Control,
            "podcasts",
            itemContext: true) == CommandIds.SavePodcastAs,
        "Ctrl+S nie uruchamia Zapisu jako w Podcastach.");
    Assert(
        MainWindowShortcutRouter.ResolvePodcastEpisodeFileAction(
            Key.D,
            ModifierKeys.Control,
            "radio",
            itemContext: true) is null,
        "Ctrl+D nie może pobierać podcastu w innej sesji.");
    Assert(
        MainWindowShortcutRouter.ResolvePodcastEpisodeFileAction(
            Key.S,
            ModifierKeys.Control,
            "podcasts",
            itemContext: false) is null,
        "Ctrl+S nie może przejmować pola tekstowego ani menu poza listą i odtwarzaczem.");
    Assert(
        MainWindowShortcutRouter.ResolvePodcastEpisodeFileAction(
            Key.D,
            ModifierKeys.Control | ModifierKeys.Shift,
            "podcasts",
            itemContext: true) is null,
        "Ctrl+Shift+D nie może zostać pomylone z pobieraniem odcinka.");

    Console.WriteLine("OK: skróty pobierania i zapisu odcinków Podcastów");
}

static void TestPodcastDownloadSettingsAccessibility()
{
    Exception? failure = null;
    var directory = Path.Combine(Path.GetTempPath(), $"amc-podcast-settings-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    var thread = new Thread(() =>
    {
        SettingsWindow? window = null;
        try
        {
            var state = ConfigurationStore.CreateDefaultState();
            state.Podcasts.DownloadsFolder = Path.Combine(directory, "Podcasty");
            state.Radio.UsePodcastDownloadsFolderForRecordings = true;
            var store = new ConfigurationStore(
                Path.Combine(directory, "state.json"),
                Path.Combine(directory, "library.db"));
            window = new SettingsWindow(state, store, SettingsTarget.PodcastDownloadsFolder);
            var folder = (TextBox)window.FindName("PodcastDownloadsFolderBox");
            var browse = (Button)window.FindName("BrowsePodcastDownloadsFolderButton");
            Assert(folder.IsReadOnly && folder.Text == state.Podcasts.DownloadsFolder,
                "Ustawienia nie pokazują zapamiętanego folderu pobierania podcastów.");
            Assert(AutomationProperties.GetName(folder) == "Domyślny folder pobierania podcastów"
                   && AutomationProperties.GetName(browse) == "Wybierz domyślny folder pobierania podcastów",
                "Kontrolki folderu pobierania podcastów nie mają stabilnych etykiet dla NVDA.");
            var radioFolderMode = (ComboBox)window.FindName("RadioRecordingsFolderModeCombo");
            var radioFolder = (TextBox)window.FindName("RadioRecordingsFolderBox");
            Assert((radioFolderMode.SelectedItem as ComboBoxItem)?.Tag?.ToString() == "Podcasts"
                   && radioFolderMode.Items.OfType<ComboBoxItem>().All(item =>
                       !string.IsNullOrWhiteSpace(AutomationProperties.GetName(item)))
                   && !radioFolder.IsEnabled,
                "Wspólny folder Radia i Podcastów nie ma czytelnego, trwałego wyboru.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            window?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    try
    {
        Directory.Delete(directory, recursive: true);
    }
    catch (IOException)
    {
    }
    if (failure is not null)
        throw new InvalidOperationException("Test ustawień pobierania podcastów nie powiódł się.", failure);

    Console.WriteLine("OK: dostępne ustawienia pobierania podcastów");
}

static void TestApplePodcastDirectoryClient()
{
    const string json = """
        {
          "resultCount": 4,
          "results": [
            {
              "collectionId": 123,
              "collectionName": "Podcast Testowy",
              "artistName": "Redakcja",
              "feedUrl": "https://example.test/feed.xml",
              "collectionViewUrl": "https://podcasts.apple.com/pl/podcast/test/id123",
              "primaryGenreName": "Wiadomości"
            },
            {
              "collectionId": 124,
              "collectionName": "Duplikat",
              "feedUrl": "https://example.test/feed.xml"
            },
            {
              "collectionId": 125,
              "collectionName": "Niebezpieczny",
              "feedUrl": "file:///c:/sekret.xml"
            },
            {
              "collectionId": 126,
              "collectionName": "Podcast SoundCloud",
              "artistName": "Autor SoundCloud",
              "feedUrl": "https://feeds.soundcloud.com/users/soundcloud:users:878535568/sounds.rss",
              "collectionViewUrl": "https://podcasts.apple.com/pl/podcast/soundcloud/id126"
            }
          ]
        }
        """;
    using var client = new ApplePodcastDirectoryClient(
        new FixedJsonHandler(json),
        TimeSpan.FromSeconds(2));
    var results = client.SearchAsync("test", CancellationToken.None).GetAwaiter().GetResult();
    Assert(results.Count == 2, "Katalog Apple nie odfiltrował duplikatu albo niebezpiecznego adresu kanału.");
    var result = results[0];
    Assert(result.Title == "Podcast Testowy" && result.Artist == "Redakcja",
        "Katalog Apple nie zachował użytkowych metadanych podcastu.");
    Assert(result.Source == "https://example.test/feed.xml"
           && result.PublicUri?.StartsWith("https://podcasts.apple.com/", StringComparison.Ordinal) == true,
        "Katalog Apple pomylił kanał RSS ze stroną podcastu.");
    Assert(result.Kind == MediaItemKind.Podcast && !result.IsInLibrary,
        "Wynik katalogu Apple został błędnie uznany za istniejący element Biblioteki.");
    Assert(SoundCloudPodcastClient.IsSoundCloudSearchResult(results[1])
           && results[1].Title == "Podcast SoundCloud",
        "Katalog Apple nie zachował wyszukiwalnego podcastu SoundCloud.");
    Console.WriteLine("OK: bezpieczne wyszukiwanie katalogu Apple Podcasts");
}

static void TestSpreakerPodcastDirectoryClient()
{
    const string json = """
        {
          "response": {
            "items": [
              {
                "show_id": 123456,
                "title": "Podcast ze Spreaker",
                "site_url": "https://www.spreaker.com/show/podcast-testowy"
              },
              {
                "show_id": 123456,
                "title": "Duplikat",
                "site_url": "https://www.spreaker.com/show/duplikat"
              },
              {
                "show_id": 0,
                "title": "Nieprawidłowy"
              }
            ]
          }
        }
        """;
    using var client = new SpreakerPodcastDirectoryClient(
        new FixedJsonHandler(json),
        TimeSpan.FromSeconds(2));
    var results = client.SearchAsync("test", CancellationToken.None).GetAwaiter().GetResult();
    Assert(results.Count == 1, "Katalog Spreaker nie odfiltrował duplikatu albo nieprawidłowego wyniku.");
    var result = results[0];
    Assert(result.Title == "Podcast ze Spreaker",
        "Katalog Spreaker nie zachował użytkowej nazwy podcastu.");
    Assert(result.Source == "https://www.spreaker.com/show/123456/episodes/feed"
           && result.PublicUri == "https://www.spreaker.com/show/podcast-testowy",
        "Katalog Spreaker pomylił publiczną stronę z adresem kanału RSS.");
    Assert(result.Id == "podcast-directory:spreaker:123456"
           && result.Kind == MediaItemKind.Podcast
           && !result.IsInLibrary,
        "Wynik katalogu Spreaker nie ma stabilnej tożsamości albo został uznany za element Biblioteki.");
    Console.WriteLine("OK: bezpieczne wyszukiwanie katalogu Spreaker");
}

static void TestLiveApplePodcastDirectory(string query)
{
    using var client = new ApplePodcastDirectoryClient();
    var results = client.SearchAsync(query, CancellationToken.None).GetAwaiter().GetResult();
    Assert(results.Count > 0, "Publiczny katalog Apple Podcasts nie zwrócił wyników.");
    Assert(results.All(item => item.Kind == MediaItemKind.Podcast
        && item.Id.StartsWith("podcast-directory:apple:", StringComparison.Ordinal)
        && Uri.TryCreate(item.Source, UriKind.Absolute, out _)),
        "Odpowiedź katalogu Apple Podcasts zawiera nieprawidłowy wynik.");
    Console.WriteLine($"OK: katalog Apple Podcasts na żywo — wyniki: {results.Count}");
    foreach (var result in results.Take(5)) Console.WriteLine($"  {result.Title}");
}

static void TestLiveSpreakerPodcastDirectory(string query)
{
    using var client = new SpreakerPodcastDirectoryClient();
    var results = client.SearchAsync(query, CancellationToken.None).GetAwaiter().GetResult();
    Assert(results.Count > 0, "Publiczny katalog Spreaker nie zwrócił wyników.");
    Assert(results.All(item => item.Kind == MediaItemKind.Podcast
        && item.Id.StartsWith("podcast-directory:spreaker:", StringComparison.Ordinal)
        && Uri.TryCreate(item.Source, UriKind.Absolute, out _)),
        "Odpowiedź katalogu Spreaker zawiera nieprawidłowy wynik.");
    Console.WriteLine($"OK: katalog Spreaker na żywo — wyniki: {results.Count}");
    foreach (var result in results.Take(5)) Console.WriteLine($"  {result.Title}");
}

static void TestPodcastOpmlImportSelectionAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        PodcastOpmlImportWindow? window = null;
        try
        {
            var entries = new[]
            {
                new PodcastOpmlEntry(
                    "Audycja Alfa",
                    new Uri("https://example.test/alfa.xml"),
                    new Uri("https://example.test/alfa")),
                new PodcastOpmlEntry(
                    "Podcast Beta",
                    new Uri("https://example.test/beta.xml"),
                    null)
            };
            window = new PodcastOpmlImportWindow(entries);
            window.Show();
            DrainPodcastDispatcher(window.Dispatcher);
            var list = (ListBox)window.FindName("FeedsList");
            var status = (AccessibleStatusTextBlock)window.FindName("ImportStatus");
            Assert(list.SelectionMode == SelectionMode.Single
                   && TextSearch.GetTextPath(list) == "NavigationText",
                "Lista OPML nie rozdziela fokusu od wyboru podcastów do importu.");
            Assert(window.SelectedEntries.Count == 2 && list.SelectedIndex == 0,
                "Import OPML nie rozpoczyna od wszystkich podcastów i pierwszego wiersza.");
            var first = list.SelectedItem;
            var firstLabel = first?.GetType().GetProperty("AccessibleLabel")?.GetValue(first)?.ToString();
            Assert(!string.IsNullOrWhiteSpace(firstLabel)
                   && firstLabel.Contains("zaznaczony do importu", StringComparison.Ordinal)
                   && !firstLabel.Contains('{', StringComparison.Ordinal),
                "Pierwszy kanał OPML nie ma użytkowej informacji o stanie wyboru.");
            Assert(window.ToggleCurrentEntry() && window.SelectedEntries.Count == 1,
                "Spacja nie odznacza bieżącego kanału OPML.");
            list.SelectedIndex = 1;
            Assert(window.SelectedEntries.Count == 1,
                "Sama nawigacja strzałkami zmienia wybór kanałów OPML.");
            Assert(window.ToggleCurrentEntry() && window.SelectedEntries.Count == 0,
                "Spacja nie odznacza drugiego kanału OPML.");
            window.SelectAllEntries();
            Assert(window.SelectedEntries.Count == 2
                   && status.Text == "Wybrano podcasty: 2 z 2.",
                "Ctrl+A nie zaznacza wszystkich kanałów OPML albo nie podaje liczby.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            window?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null)
        throw new InvalidOperationException("Test dostępnego wyboru podcastów z OPML nie powiódł się.", failure);

    Console.WriteLine("OK: dostępny wybór podcastów z OPML");

    static void DrainPodcastDispatcher(System.Windows.Threading.Dispatcher dispatcher)
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ApplicationIdle,
            () => frame.Continue = false);
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }
}

static void TestTidalPlaylistPickerAccessibility()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        TidalPlaylistPickerWindow? window = null;
        try
        {
            var playlists = new[]
            {
                new MediaItem
                {
                    Id = "tidal:playlists:one",
                    ExternalId = "playlists:one",
                    Title = "Kolędy",
                    Kind = MediaItemKind.Playlist,
                    IsInLibrary = true
                },
                new MediaItem
                {
                    Id = "tidal:playlists:two",
                    ExternalId = "playlists:two",
                    Title = "Wieczorem",
                    Kind = MediaItemKind.Playlist,
                    IsInLibrary = true
                }
            };
            var album = new MediaItem
            {
                Id = "tidal:albums:carols",
                ExternalId = "albums:carols",
                Title = "Najpiękniejsze kolędy",
                Kind = MediaItemKind.Album
            };
            window = new TidalPlaylistPickerWindow(playlists, [album], "playlists:two");
            window.Show();
            DrainTidalDispatcher(window.Dispatcher);
            var list = (ListBox)window.FindName("PlaylistList");
            Assert(list.SelectionMode == SelectionMode.Extended
                   && list.DisplayMemberPath == "Label"
                   && TextSearch.GetTextPath(list) == "NavigationText"
                   && AutomationProperties.GetName(list) == "Playlisty TIDAL",
                "Lista docelowych playlist TIDAL nie ma dostępnego kontraktu wielokrotnego wyboru.");
            Assert(list.SelectedIndex == 1 && list.Items.Count == 2,
                "Lista playlist TIDAL nie przywraca ostatnio używanej playlisty.");
            var newButton = (Button)window.FindName("NewPlaylistButton");
            Assert(newButton.Content?.ToString() == "_Nowa…"
                   && AutomationProperties.GetName(newButton) == "Utwórz nową playlistę TIDAL"
                   && AutomationProperties.GetHelpText(newButton) == "Ctrl+N lub Insert",
                "Wybór playlist TIDAL nie udostępnia przycisku utworzenia nowej playlisty.");
            var first = list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
            Assert(first is not null
                   && AutomationProperties.GetName(first) == "Kolędy"
                   && first.DataContext?.ToString() == "Kolędy"
                   && !AutomationProperties.GetName(first).Contains('{', StringComparison.Ordinal),
                "Wiersz playlisty TIDAL ujawnia obiekt techniczny zamiast nazwy użytkowej.");

            window.Close();
            window = new TidalPlaylistPickerWindow([], [album], "playlists:missing");
            window.Show();
            DrainTidalDispatcher(window.Dispatcher);
            list = (ListBox)window.FindName("PlaylistList");
            newButton = (Button)window.FindName("NewPlaylistButton");
            Assert(list.Items.Count == 0
                   && list.SelectedIndex == -1
                   && newButton.IsKeyboardFocused,
                "Puste konto TIDAL nie przenosi fokusu na dostępne tworzenie pierwszej playlisty.");
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            window?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null)
        throw new InvalidOperationException("Test dostępnego wyboru playlist TIDAL nie powiódł się.", failure);

    Console.WriteLine("OK: dostępny wybór playlist TIDAL");

    static void DrainTidalDispatcher(System.Windows.Threading.Dispatcher dispatcher)
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ApplicationIdle,
            () => frame.Continue = false);
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }
}

static void TestTidalRefreshRequest()
{
    var handler = new TidalOAuthRefreshHandler();
    using var http = new HttpClient(handler);
    using var oauth = new TidalOAuthClient(http);
    var settings = new TidalSettings
    {
        ClientId = "desktop-client-id",
        RedirectUri = "http://127.0.0.1:43821/tidal/callback/"
    };
    var current = new TidalTokenSet(
        "old-access-token",
        "durable-refresh-token",
        DateTimeOffset.UtcNow.AddMinutes(-1),
        "user.read collection.read",
        settings.ClientId);

    var refreshed = oauth.RefreshAsync(settings, current, CancellationToken.None)
        .GetAwaiter().GetResult();
    var form = ParseForm(handler.RequestBody);
    Assert(form.GetValueOrDefault("client_id") == settings.ClientId,
        "Odświeżenie TIDAL nie wysyła identyfikatora aplikacji.");
    Assert(form.GetValueOrDefault("grant_type") == "refresh_token"
           && form.GetValueOrDefault("refresh_token") == current.RefreshToken,
        "Odświeżenie TIDAL nie wysyła prawidłowego rodzaju żądania i tokenu.");
    Assert(form.GetValueOrDefault("scope")?.Contains("collection.read", StringComparison.Ordinal) == true,
        "Odświeżenie TIDAL nie zachowuje wymaganego zakresu uprawnień.");
    // Odswiezenie nie moze zadac uprawnien szerszych niz przyznane: serwer
    // odrzucilby takie zadanie i wylogowal uzytkownika po aktualizacji AMC,
    // w ktorej lista zadanych zakresow rosnie.
    Assert(form.GetValueOrDefault("scope") == current.Scope,
        "Odswiezenie TIDAL zada innego zakresu niz przyznany, co grozi wylogowaniem po aktualizacji.");
    Assert(refreshed.AccessToken == "new-access-token"
           && refreshed.RefreshToken == current.RefreshToken,
        "Odświeżenie TIDAL nie zachowuje starego tokenu odświeżającego, gdy serwer nie obraca go w odpowiedzi.");
    Console.WriteLine("OK: trwałe odświeżanie logowania TIDAL");

    static Dictionary<string, string> ParseForm(string body) => body
        .Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(part => part.Split('=', 2))
        .ToDictionary(
            pair => Uri.UnescapeDataString(pair[0].Replace('+', ' ')),
            pair => pair.Length == 2
                ? Uri.UnescapeDataString(pair[1].Replace('+', ' '))
                : string.Empty,
            StringComparer.Ordinal);
}

static void TestSkrotHistoriiNagrywaniaJestWywolywany()
{
    // 2026-09-15: ZGLOSZENIE "nie dziala Alt+Shift+R". Skrot byl podpiety
    // WYLACZNIE do TryResolveKeyboardHelpCommand, czyli do trybu pomocy, ktory
    // tylko OPISUJE klawisze. Zadna sciezka nie wywolywala polecenia naprawde:
    // tryb pomocy mowil "Pokaz historie nagrywania", menu i paleta polecen
    // zapowiadaly skrot, a nacisniety nie robil NIC.
    //
    // Istniejacy test ResolveRecordedRadioFilesView przechodzil, bo sprawdzal
    // sam rozpoznawacz klawisza - a ten byl poprawny. Dlatego tu sprawdzamy co
    // innego: ze wynik rozpoznawacza jest gdzies PODANY DO WYKONANIA, poza
    // sciezka pomocy.
    var zrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));
    var nazwaPomocy = "TryResolveKeyboardHelpCommand";
    var wywolania = new List<int>();
    var od = 0;
    while (true)
    {
        var i = zrodlo.IndexOf("TryResolveTransientPreviewShortcut", od, StringComparison.Ordinal);
        if (i < 0) break;
        wywolania.Add(i);
        od = i + 1;
    }
    if (wywolania.Count == 0)
    {
        throw new InvalidOperationException(
            "Alt+Shift+R nie jest w ogole rozpoznawany w obsludze klawiszy okna.");
    }

    // Granice metody pomocy: od jej deklaracji do deklaracji nastepnej metody.
    var poczatekPomocy = zrodlo.IndexOf("private bool " + nazwaPomocy, StringComparison.Ordinal);
    var koniecPomocy = poczatekPomocy < 0
        ? -1
        : zrodlo.IndexOf("\n    private ", poczatekPomocy + 1, StringComparison.Ordinal);
    if (koniecPomocy < 0) koniecPomocy = poczatekPomocy;

    var pozaPomoca = wywolania.Any(i => i < poczatekPomocy || i > koniecPomocy);
    if (!pozaPomoca)
    {
        throw new InvalidOperationException(
            "Alt+Shift+R jest rozpoznawany TYLKO w trybie pomocy "
            + $"({nazwaPomocy}), wiec skrot jest zapowiadany, ale nacisniety nic "
            + "nie robi. Historia nagrywania musi byc wywolywana takze ze "
            + "zwyklej obslugi klawiszy.");
    }
}

static void TestOpisPodcastuStrzalkaWPrawoIPrzegladanie()
{
    // ZGLOSZENIE Michala 15.09.2026: strzalka w prawo zamiast Alt+D (tylko na
    // LISCIE podcastow, nie w odtwarzaczu - tam strzalka przewija dzwiek),
    // oraz okno nawigowalne jak w HTML, zamykane Escape.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));

    // 1. Strzalka w prawo na liscie podcastow otwiera opis.
    var pozycjaSkrotu = okno.IndexOf("ExecuteCommand(CommandIds.PodcastDescription);\r\n            e.Handled = true;", StringComparison.Ordinal);
    if (pozycjaSkrotu < 0)
        pozycjaSkrotu = okno.IndexOf("ExecuteCommand(CommandIds.PodcastDescription);\n            e.Handled = true;", StringComparison.Ordinal);
    Assert(pozycjaSkrotu > 0, "Strzalka w prawo na liscie musi wywolywac polecenie opisu podcastu.");
    Assert(okno.Contains("MediaItemKind.Podcast or MediaItemKind.Episode }", StringComparison.Ordinal),
        "Skrot musi dzialac tylko na podcascie albo odcinku.");
    Assert(okno.Contains("string.Equals(_sessions.Current.Id, \"podcasts\", StringComparison.Ordinal)\r\n            && SelectedItem is { Kind: MediaItemKind.Podcast", StringComparison.Ordinal)
        || okno.Contains("string.Equals(_sessions.Current.Id, \"podcasts\", StringComparison.Ordinal)\n            && SelectedItem is { Kind: MediaItemKind.Podcast", StringComparison.Ordinal),
        "Skrot musi byc ograniczony do sesji podcastow.");

    // 2. Nowa obsluga NIE MOZE ruszac odtwarzacza - tam strzalka w prawo przewija.
    Assert(okno.Contains("(ModifierKeys.None, Key.Right) => CommandIds.SeekForward10", StringComparison.Ordinal),
        "W odtwarzaczu strzalka w prawo musi dalej przewijac dzwiek o 10 sekund.");

    // 3. Okno informacji ma tryb przegladania HTML.
    var dokument = File.ReadAllText(ZnajdzPlikZrodlowy("InformationDocument.cs"));
    Assert(dokument.Contains("<!DOCTYPE html", StringComparison.Ordinal),
        "Tresc musi byc skladana jako dokument HTML - inaczej nie ma trybu przegladania.");
    Assert(dokument.Contains("WebUtility.HtmlEncode", StringComparison.Ordinal),
        "Tresc musi byc ucieczkowana, inaczej znak mniejszosci w opisie rozwali dokument.");

    // Znak mniejszosci w opisie nie moze stac sie znacznikiem.
    var zloszliwy = InformationDocument.LinkifyAndEscape("cena <5 zl & wiecej");
    Assert(!zloszliwy.Contains("<5", StringComparison.Ordinal),
        "Znak mniejszosci z opisu musi byc ucieczkowany.");
    Assert(zloszliwy.Contains("&amp;", StringComparison.Ordinal),
        "Ampersand z opisu musi byc ucieczkowany.");

    // Adres w tresci musi stac sie prawdziwym laczem, a kropka na koncu zdania
    // nie moze wejsc do adresu.
    var zLaczem = InformationDocument.LinkifyAndEscape("Wiecej na https://example.com/a.");
    Assert(zLaczem.Contains("<a href=\"https://example.com/a\">", StringComparison.Ordinal),
        "Adres w tresci musi byc klikalnym laczem bez kropki koncowej.");

    // Pusta linia dzieli akapity - po nich czytnik skacze w trybie przegladania.
    var akapity = InformationDocument.Paragraphs("pierwszy\n\ndrugi\nciag dalszy");
    Assert(akapity.Count == 2, $"Pusta linia musi dzielic akapity, bylo {akapity.Count}.");

    // BLAD ZGLOSZONY 15.09.2026: na koncu dokumentu byl naglowek "Lacza" z tymi
    // SAMYMI adresami, ktore sa juz nawigowalne w tresci. Adres obecny w opisie
    // NIE moze byc powtarzany w sekcji na dole.
    var zDublem = InformationDocument.Build(
        "Odcinek: https://example.com/odcinek.mp3 - posluchaj.",
        new[] { new InformationLink("Odcinek", "https://example.com/odcinek.mp3") },
        "Opis");
    Assert(!zDublem.Contains("<h2>Łącza</h2>", StringComparison.Ordinal),
        "Adres obecny w tresci nie moze byc dublowany sekcja Lacza.");
    Assert(zDublem.Contains("<a href=\"https://example.com/odcinek.mp3\">", StringComparison.Ordinal),
        "Adres z tresci musi zostac nawigowalnym laczem.");

    // Adres, ktorego w tresci NIE MA, musi zostac wypisany - inaczej stracilibysmy
    // odnosnik do strony podcastu.
    var bezDubla = InformationDocument.Build(
        "Opis bez adresow.",
        new[] { new InformationLink("Strona", "https://example.com/strona") },
        "Opis");
    Assert(bezDubla.Contains("<h2>Łącza</h2>", StringComparison.Ordinal)
        && bezDubla.Contains("https://example.com/strona", StringComparison.Ordinal),
        "Lacze nieobecne w tresci musi zostac pokazane osobno.");

    // 4. Escape zamyka okno TAKZE z wnetrza dokumentu - klawisze z WebView2 nie
    // docieraja do PreviewKeyDown okna, wiec bez tego skryptu Escape by nie dzialal.
    var oknoInfo = File.ReadAllText(ZnajdzPlikZrodlowy("InformationWindow.xaml.cs"));
    Assert(oknoInfo.Contains("AddScriptToExecuteOnDocumentCreatedAsync", StringComparison.Ordinal)
        && oknoInfo.Contains("postMessage('zamknij')", StringComparison.Ordinal),
        "Escape musi zamykac okno takze wtedy, gdy ognisko jest w dokumencie HTML.");
    Assert(oknoInfo.Contains("WebView2RuntimeNotFoundException", StringComparison.Ordinal),
        "Brak WebView2 musi wracac do starego pola tekstowego, nie wywalac okna.");
    Assert(oknoInfo.Contains("e.Cancel = true;", StringComparison.Ordinal),
        "Lacza musi otwierac przegladarka systemowa, nie okno wlasciwosci.");
    Assert(oknoInfo.Contains("if (_links.Count > 0) LinksList.Visibility = Visibility.Visible;", StringComparison.Ordinal),
        "Gdy tryb przegladania nie wstanie, lista laczy musi wrocic.");

    var xamlInfo = File.ReadAllText(ZnajdzPlikZrodlowy("InformationWindow.xaml"));
    Assert(xamlInfo.Contains("InformationBrowser", StringComparison.Ordinal),
        "Okno musi miec widok dokumentu.");
}

static void TestOpcjeStrumieniaStacjiRadiowej()
{
    // ZGLOSZENIE Michala 15.09.2026: Alt+Shift+Enter na stacji ma dawac dwie
    // rzeczy - zapasowy adres strumienia i wlasny folder nagran tej stacji.
    //
    // Ten test oblalby sie przed poprawka, bo ShowItemPlaybackOptions dla sesji
    // radio wchodzilo w galaz "Opcje elementu zostana udostepnione przez
    // adapter tej uslugi", a RadioStationSettings nie mialo tych dwoch pol.
    var ustawienia = File.ReadAllText(ZnajdzPlikZrodlowy("AppSettings.cs"));
    Assert(ustawienia.Contains("public string? BackupStreamUrl", StringComparison.Ordinal),
        "Stacja musi pamietac zapasowy adres strumienia.");
    Assert(ustawienia.Contains("public string? RecordingFolder", StringComparison.Ordinal),
        "Stacja musi pamietac wlasny folder nagran.");

    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));

    // 1. Skrot naprawde prowadzi do nowego okna, a nie do komunikatu o braku obslugi.
    Assert(okno.Contains("ShowRadioStationOptions(item)", StringComparison.Ordinal),
        "Alt+Shift+Enter na stacji musi otwierac opcje strumienia.");
    var pozycjaRadia = okno.IndexOf("ShowRadioStationOptions(item);", StringComparison.Ordinal);
    var pozycjaOdmowy = okno.IndexOf("Opcje elementu zostaną udostępnione przez adapter", StringComparison.Ordinal);
    Assert(pozycjaRadia > 0 && pozycjaOdmowy > 0 && pozycjaRadia < pozycjaOdmowy,
        "Galaz radia musi byc SPRAWDZANA PRZED komunikatem o braku obslugi, inaczej okno sie nie otworzy.");

    // 2. Nowe pola nie moga byc wymazywane przy zapisie stanu - lista stacji
    // jest w CaptureRadioState budowana od nowa z MediaItem, ktory ich nie ma.
    Assert(okno.Contains("BackupStreamUrl = saved?.BackupStreamUrl", StringComparison.Ordinal),
        "CaptureRadioState musi przepisywac zapasowy adres, inaczej zapis stanu go wymaze.");
    Assert(okno.Contains("RecordingFolder = saved?.RecordingFolder", StringComparison.Ordinal),
        "CaptureRadioState musi przepisywac folder nagran, inaczej zapis stanu go wymaze.");

    // 3. Folder stacji musi byc UZYWANY przy nagrywaniu, nie tylko zapisany.
    Assert(okno.Contains("ResolveRadioRecordingsFolder(station)", StringComparison.Ordinal),
        "Reczne nagrywanie musi pytac o folder TEJ stacji.");
    Assert(okno.Contains("ResolveScheduledStationRecordingsFolder", StringComparison.Ordinal),
        "Nagrywanie z harmonogramu musi tez uwzgledniac folder stacji.");

    // 4. Zapasowy adres musi byc UZYWANY po awarii glownego.
    Assert(okno.Contains("TryPlayRadioBackupStream", StringComparison.Ordinal),
        "Po bledzie odtwarzania program musi sprobowac zapasowego adresu.");
    var pozycjaProby = okno.IndexOf("TryPlayRadioBackupStream(radio, radio.CurrentItem))", StringComparison.Ordinal);
    var pozycjaStopu = okno.IndexOf("if (radio is not null) radio.StopPlayback();", StringComparison.Ordinal);
    Assert(pozycjaProby > 0 && pozycjaStopu > 0 && pozycjaProby < pozycjaStopu,
        "Proba zapasowego adresu musi nastapic PRZED zatrzymaniem odtwarzania.");

    // Bez tego czyszczenia zapasowy adres zadzialalby tylko raz na uruchomienie.
    Assert(okno.Contains("_radioBackupAttempted.Remove(item.Id)", StringComparison.Ordinal),
        "Reczne wlaczenie stacji musi zerowac licznik prob zapasowego adresu.");

    var oknoOpcji = File.ReadAllText(ZnajdzPlikZrodlowy("ItemPlaybackOptionsWindow.xaml.cs"));
    Assert(oknoOpcji.Contains("RadioStation", StringComparison.Ordinal),
        "Okno opcji musi znac tryb stacji radiowej.");
    Assert(oknoOpcji.Contains("adres.Scheme is \"http\" or \"https\"", StringComparison.Ordinal),
        "Zapasowy adres musi byc sprawdzany, zeby literowka nie dala ciszy po awarii.");

    var xaml = File.ReadAllText(ZnajdzPlikZrodlowy("ItemPlaybackOptionsWindow.xaml"));
    Assert(xaml.Contains("BackupStreamUrlBox", StringComparison.Ordinal),
        "Musi byc pole na zapasowy adres.");
    Assert(xaml.Contains("RadioRecordingFolderBox", StringComparison.Ordinal),
        "Musi byc pole na wlasny folder nagran.");
    // Czytnik ekranu musi wiedziec, co to za pola.
    Assert(xaml.Contains("Zapasowy adres strumienia tej stacji", StringComparison.Ordinal)
        && xaml.Contains("Folder nagrań tej stacji", StringComparison.Ordinal),
        "Oba pola musza miec nazwy dla czytnika ekranu.");
}

static void TestTransmisjaZObrazemDajeDzwiek()
{
    // ZGLOSZENIE Michala: "A linki Hermanice dalej prywatny ze niby nie udostepnia."
    //
    // ZMIERZONE 15.09.2026 na transmisji Dominikanow z Ustronia Hermanic
    // (txtC7cxR6m8): transmisja jest PUBLICZNA i gra, a yt-dlp oddaje z niej
    // wylacznie formaty 91-95, czyli obraz RAZEM z dzwiekiem. Zadnego formatu
    // tylko-audio ten kanal nie wystawia.
    //
    // PRZYCZYNA BLEDU: SelectAudio przyjmowal tylko formaty, w ktorych nie ma
    // obrazu (vcodec none), wiec odrzucal wszystko, co przyszlo, i program
    // klamal komunikatem o braku publicznego strumienia audio.
    //
    // Ten test oblalby sie przed poprawka, bo wtedy IsUsableAudio bylo
    // jednoargumentowe i bezwarunkowo wymagalo braku obrazu.
    var zrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("Services/YouTubeSourceResolver.cs"));

    Assert(zrodlo.Contains("IsUsableAudio(JsonElement candidate, bool requireAudioOnly)", StringComparison.Ordinal),
        "SelectAudio musi rozrozniac 'tylko dzwiek' od 'obraz z dzwiekiem', a nie odrzucac drugiego.");

    Assert(zrodlo.Contains("if (!requireAudioOnly) return true;", StringComparison.Ordinal),
        "Format z obrazem i dzwiekiem musi byc przyjmowany, gdy nie ma sciezki tylko-audio.");

    var pozycjaTylkoAudio = zrodlo.IndexOf("foreach (var audioOnly in new[] { true, false })", StringComparison.Ordinal);
    Assert(pozycjaTylkoAudio > 0,
        "Kolejnosc musi byc stala: najpierw sciezka bez obrazu, dopiero potem z obrazem.");

    Assert(zrodlo.Contains("root.TryGetProperty(\"formats\"", StringComparison.Ordinal),
        "Gdy yt-dlp nie wskazal formatu wprost, trzeba przejrzec pelna liste 'formats'.");

    // Brak dzwieku nadal musi dyskwalifikowac format - inaczej wpadlby nam
    // strumien z samym obrazem i cisza.
    Assert(zrodlo.Contains("audioCodec.Equals(\"none\", StringComparison.OrdinalIgnoreCase)", StringComparison.Ordinal),
        "Format bez dzwieku musi byc odrzucany.");

    // Zapytanie do YouTube tez nie moze zawezac sie do samego audio.
    Assert(zrodlo.Contains("best[acodec!=none]", StringComparison.Ordinal),
        "Zapytanie o format musi miec zapas na strumien z obrazem i dzwiekiem.");
}

static void TestBuforTransmisjiLezyNaDyskuGdyDuzy()
{
    // ZGLOSZENIE Michala 15.09.2026: "10 min to za malo".
    //
    // PRZYCZYNA: bufor byl tablica w PAMIECI z twardym limitem 256 MB, co przy
    // 44,1 kHz stereo 16-bit dawalo najwyzej ~24 minuty, niezaleznie od
    // ustawienia. Dlatego dluzszy czas nie dzialal.
    //
    // Duzy bufor schodzi teraz na dysk (plik tymczasowy, kasowany przy
    // zamknieciu stacji), maly zostaje w pamieci - zeby nie ruszac dysku bez
    // potrzeby.
    var zrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("RadioMediaOutput.cs"));

    Assert(zrodlo.Contains("TimeshiftRingStorage", StringComparison.Ordinal)
        && zrodlo.Contains("MemoryMappedFile", StringComparison.Ordinal),
        "Brak plikowego magazynu bufora transmisji (TimeshiftRingStorage).");

    // Bufor musi byc KASOWANY, inaczej pliki odkladalyby sie na dysku.
    Assert(zrodlo.Contains("DeleteOnClose", StringComparison.Ordinal)
        || zrodlo.Contains("FileOptions.DeleteOnClose", StringComparison.Ordinal),
        "Plik bufora transmisji nie jest usuwany przy zamknieciu.");

    // Maly bufor NIE MOZE ruszac dysku.
    Assert(zrodlo.Contains("InMemoryLimitBytes", StringComparison.Ordinal),
        "Brak progu, ponizej ktorego bufor zostaje w pamieci.");

    // Dawny limit 256 MB nie moze wracac - to on obcinal czas.
    Assert(!zrodlo.Contains("256 * 1024 * 1024", StringComparison.Ordinal),
        "Wrocil dawny limit 256 MB, ktory obcinal czas bufora.");
}

static void TestBuforTransmisjiMaRegulacjePredkosci()
{
    if (AccessibleMediaController.Windows.SmokeTests.TimeshiftTempoAudioTests.Run() != 0)
        throw new Exception("Pomiar tempa rzeczywistych próbek audio nie przeszedł.");
}

static void TestLogRadiaZapisujeTrescBledu()
{
    // ZGLOSZENIE Michala 15.09.2026: "Logi doszczegolowic". Log zapisywal sam
    // TYP wyjatku ("blad ArgumentException"), bez tresci komunikatu, ktora
    // wskazywala przyczyne wprost ("Input wave provider must be IEEE float").
    // Diagnoza usterki radia zajela z tego powodu cala sesje.
    var radio = File.ReadAllText(ZnajdzPlikZrodlowy("RadioMediaOutput.cs"));

    // Zaden log w obsludze radia nie moze konczyc sie na samym typie wyjatku.
    Assert(!radio.Contains("GetType().Name}.\"", StringComparison.Ordinal),
        "Log radia nie moze zapisywac samego typu wyjatku - potrzebna jest tresc komunikatu.");

    // Blad otwierania stacji: typ, tresc, przyczyna wewnetrzna i adres.
    var indeksOtwierania = radio.IndexOf("Nie udało się otworzyć stacji", StringComparison.Ordinal);
    Assert(indeksOtwierania > 0, "Nie znaleziono logu bledu otwierania stacji.");
    var wpis = radio[indeksOtwierania..Math.Min(radio.Length, indeksOtwierania + 600)];
    Assert(wpis.Contains("exception.Message", StringComparison.Ordinal),
        "Log bledu otwierania stacji musi zapisywac tresc komunikatu bledu.");
    Assert(wpis.Contains("InnerException", StringComparison.Ordinal),
        "Log bledu otwierania stacji musi zapisywac przyczyne wewnetrzna, gdy istnieje.");
    Assert(wpis.Contains("item.Source", StringComparison.Ordinal),
        "Log bledu otwierania stacji musi zapisywac adres strumienia.");
}

static void TestStacjaGraGdyFormatBezRegulacjiPredkosci()
{
    TimeshiftRateIntegrationTests.Run();
}

static void TestOknoStacjiBezMartwychPolOdtwarzania()
{
    // ZGLOSZENIE Michala 15.09.2026: pod Alt+Shift+Enter dla stacji radiowej
    // byla PREDKOSC ODTWARZANIA - bez sensu przy transmisji na zywo.
    // Przy sprawdzaniu wyszlo wiecej: predkosc, normalizacja i urzadzenie
    // audio NIE BYLY W OGOLE ZAPISYWANE (ShowRadioStationOptions zapisuje
    // tylko BackupStreamUrl i RecordingFolder), czyli byly martwe.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("ItemPlaybackOptionsWindow.xaml.cs"));
    var start = okno.IndexOf("ItemPlaybackOptionsTarget.RadioStation)", StringComparison.Ordinal);
    Assert(start > 0, "Nie znaleziono galezi okna dla stacji radiowej.");
    var koniec = okno.IndexOf("ItemPlaybackOptionsTarget.Podcast or", start, StringComparison.Ordinal);
    Assert(koniec > start, "Nie znaleziono konca galezi stacji radiowej.");
    var galaz = okno[start..koniec];

    foreach (var pole in new[] { "PlaybackRateBox", "LoudnessNormalizationBox", "OutputDeviceBox" })
    {
        Assert(galaz.Contains($"{pole}.Visibility = Visibility.Collapsed;", StringComparison.Ordinal),
            $"Pole {pole} nic nie zapisuje dla stacji radiowej i musi byc ukryte w tym oknie.");
    }

    // Zapasowy adres i folder nagran DZIALAJA - musza zostac widoczne.
    Assert(galaz.Contains("RadioSettingsPanel.Visibility = Visibility.Visible;", StringComparison.Ordinal),
        "Zapasowy adres i folder nagran stacji musza zostac w oknie.");

    // Zapis stacji nadal obejmuje wylacznie te dwa dzialajace ustawienia.
    var main = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));
    var zapisStart = main.IndexOf("private void ShowRadioStationOptions", StringComparison.Ordinal);
    Assert(zapisStart > 0, "Nie znaleziono ShowRadioStationOptions.");
    var zapis = main[zapisStart..(zapisStart + 2500)];
    Assert(zapis.Contains("saved.BackupStreamUrl = dialog.SelectedRadioBackupStreamUrl;", StringComparison.Ordinal)
        && zapis.Contains("saved.RecordingFolder", StringComparison.Ordinal),
        "Okno stacji musi dalej zapisywac zapasowy adres i folder nagran.");
}

static void TestHistoriaNagrywaniaBezPobranychPodcastow()
{
    // ZGLOSZENIE Michala 15.09.2026: pod Alt+Shift+R (historia nagrywania)
    // pojawialy sie POBRANE ODCINKI PODCASTOW oraz rozpoczete pobrania.
    // Powod: Michal celowo trzyma nagrania radia w tym samym folderze co
    // pobrane podcasty, a indeks wstecz oznaczal jako nagranie radia KAZDY
    // plik z tego folderu.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));

    // 1. Pobrane odcinki musza byc wykluczane po SCIEZCE POBRANIA odcinka -
    // to jedyny pewny znak, ze plik nie jest nagraniem radia.
    Assert(okno.Contains("sciezkiPodcastow", StringComparison.Ordinal)
        && okno.Contains("odcinek.DownloadPath is { Length: > 0 }", StringComparison.Ordinal),
        "Indeks nagran musi pomijac pliki bedace pobranymi odcinkami podcastow.");
    Assert(okno.Contains("if (sciezkiPodcastow.Contains(path)) continue;", StringComparison.Ordinal),
        "Brak realnego pominiecia pobranego odcinka przy oznaczaniu nagran.");

    // 2. Wpisy oznaczone bledem starszych wersji sa JUZ w bibliotece - sam
    // filtr przy dodawaniu ich nie usunie, musi byc czyszczenie.
    Assert(okno.Contains("item.IsRadioRecording = false;", StringComparison.Ordinal),
        "Brak zdejmowania blednej flagi z wpisow zapisanych przez starsze wersje.");

    // 3. Pliki tymczasowe rozpoznawane po nazwie.
    Assert(MainWindow.JestPlikiemTymczasowym(@"C:\a\odcinek.mp3.part"),
        "Plik .part to rozpoczete pobranie, nie nagranie.");
    Assert(MainWindow.JestPlikiemTymczasowym(@"C:\a\.amc-download-abc.tmp"),
        "Plik tymczasowy AMC nie moze byc nagraniem.");
    Assert(MainWindow.JestPlikiemTymczasowym(@"C:\a\audycja.partial"),
        "Plik .partial to niedokonczony zapis.");
    Assert(!MainWindow.JestPlikiemTymczasowym(@"C:\a\Program Trzeci 2026-09-15.mp3"),
        "Gotowe nagranie radia NIE moze byc uznane za plik tymczasowy.");
    Assert(!MainWindow.JestPlikiemTymczasowym(@"C:\a\audycja.flac"),
        "Nagranie FLAC nie moze byc uznane za plik tymczasowy.");
    Assert(!MainWindow.JestPlikiemTymczasowym(string.Empty),
        "Pusta sciezka nie moze wywalac sprawdzenia.");
}

static void TestPomocKontekstowaPodShiftF1()
{
    // ZGLOSZENIE Michala 15.09.2026: podpowiedzi maja byc dostepne w calym
    // programie kontekstowo pod Shift+F1 - czyli sekcja pasujaca do biezacego
    // widoku ma byc pierwsza, bez szukania.
    var katalog = File.ReadAllText(ZnajdzPlikZrodlowy("ShortcutHelpCatalog.cs"));
    Assert(katalog.Contains("CreateForContext", StringComparison.Ordinal),
        "Brak doboru sekcji skrotow do biezacego widoku.");

    // Skrot musi byc naprawde PODPIETY, nie tylko opisany.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));
    Assert(okno.Contains("(ModifierKeys.Shift, Key.F1) => CommandIds.ContextHelp", StringComparison.Ordinal),
        "Shift+F1 nie jest podpiete do pomocy kontekstowej.");
    Assert(okno.Contains("ShowContextHelp", StringComparison.Ordinal),
        "Brak wywolania pomocy kontekstowej w oknie glownym.");

    // BLAD ZGLOSZONY 15.09.2026: Shift+F1 tylko PRZESTAWIALO kolejnosc sekcji,
    // a dalej wypisywalo wszystkie - w odtwarzaczu radia byly tez podcasty i
    // biblioteka lokalna. Ma pokazywac to, co dziala TU I TERAZ.
    var profil = KeyboardProfile.CreateDefault();
    var ustawienia = new AppSettings();
    var wRadiu = ShortcutHelpCatalog.CreateForContext(profil, ustawienia, "radio", inPlayer: true);
    var idRadio = wRadiu.Select(s => s.Id).ToArray();

    Assert(!idRadio.Contains("podcasts"),
        "W odtwarzaczu radia Shift+F1 nie moze wypisywac sekcji podcastow.");
    Assert(!idRadio.Contains("library"),
        "W odtwarzaczu radia Shift+F1 nie moze wypisywac biblioteki lokalnej.");
    Assert(idRadio.Length > 0 && idRadio[0] == "player",
        "W odtwarzaczu sekcja odtwarzacza musi byc pierwsza.");
    Assert(idRadio.Contains("radio"),
        "W sesji radia sekcja radia musi zostac.");
    Assert(idRadio.Contains("general"),
        "Skroty ogolne dzialaja zawsze - musza zostac.");

    // Filtr nie moze byc tak ostry, zeby zostawic puste okno.
    var wNieznanej = ShortcutHelpCatalog.CreateForContext(profil, ustawienia, "cos-nieznanego", inPlayer: false);
    Assert(wNieznanej.Count > 0, "Pomoc kontekstowa nie moze byc pusta.");

    // Pelny spis (F1) ma dalej zawierac WSZYSTKO - kontekst go nie okroil.
    var pelny = ShortcutHelpCatalog.Create(profil, ustawienia).Select(s => s.Id).ToArray();
    Assert(pelny.Contains("podcasts") && pelny.Contains("library"),
        "Pelny spis skrotow musi dalej zawierac wszystkie sekcje.");
}

static void TestZywaTransmisjaMaZapasDzwieku()
{
    // ZGLOSZENIE Michala 15.09.2026: "mini zaciecia, mini przerwy" na TVP Info
    // z YouTube, przy czym radio internetowe nie zacina.
    //
    // POMIAR na komputerze Michala (ten sam ffmpeg co w AMC, 90 s): pokrycie
    // 99,3%, ale 14 przestojow - po rozruchu REGULARNIE co ~7 s po 240-330 ms.
    // To normalny rytm pobierania segmentow HLS, nie awaria lacza.
    //
    // PRZYCZYNA: zywa transmisja czytala WPROST ze strumienia ffmpeg, bez zapasu,
    // wiec karta dzwiekowa czekala dokladnie te 300 ms. Radio nie zacina, bo ma
    // osobny watek zbierajacy dzwiek do bufora (CaptureLoopAsync).
    //
    // Ten test pilnuje, ze zapas naprawde ISTNIEJE i jest UZYWANY - samo
    // zadeklarowanie stalej nic nie daje.
    var zrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("FfmpegLocalAudioWaveStream.cs"));

    Assert(zrodlo.Contains("LiveBufferTarget", StringComparison.Ordinal)
        && zrodlo.Contains("LivePrerollTarget", StringComparison.Ordinal),
        "Brak zapasu dzwieku dla zywej transmisji (LiveBufferTarget/LivePrerollTarget).");

    // Zapas musi byc napelniany przez OSOBNY watek, jak w radiu - inaczej nadal
    // wszystko wisi na watku odtwarzania.
    Assert(zrodlo.Contains("StartLivePumpLocked", StringComparison.Ordinal)
        && zrodlo.Contains("new Thread(", StringComparison.Ordinal),
        "Zapas zywej transmisji nie jest napelniany osobnym watkiem.");

    // NAJWAZNIEJSZE: Read musi brac z zapasu, a nie wprost z ffmpeg. Bez tego
    // warunku poprawka byla by tylko opisana, tak jak Alt+Shift+R w wersji 371.
    var czytaZZapasu = zrodlo.Contains("? ReadLiveFromBuffer(buffer, offset, alignedCount)", StringComparison.Ordinal)
        || (zrodlo.Contains("ReadLiveFromBuffer", StringComparison.Ordinal)
            && zrodlo.Contains("_liveStream", StringComparison.Ordinal)
            && zrodlo.IndexOf("ReadLiveFromBuffer(buffer", StringComparison.Ordinal) > 0);
    Assert(czytaZZapasu,
        "Odczyt zywej transmisji nie idzie przez zapas - karta nadal czyta wprost z ffmpeg.");

    // Watek musi byc tlowy, inaczej zablokuje zamkniecie programu.
    Assert(zrodlo.Contains("IsBackground = true", StringComparison.Ordinal),
        "Watek zapasu nie jest tlowy - moze zablokowac zamkniecie programu.");

    // Zapas musi byc zatrzymywany przy zwalnianiu dekodera, inaczej watek
    // zostaje po zmianie stacji.
    Assert(zrodlo.Contains("StopLivePumpLocked", StringComparison.Ordinal)
        && zrodlo.Contains("if (_liveStream) StopLivePumpLocked();", StringComparison.Ordinal),
        "Watek zapasu nie jest zatrzymywany razem z dekoderem.");

    // Zapas musi miec gorna granice, inaczej pamiec rosnie bez konca.
    Assert(zrodlo.Contains("_liveBufferedBytes >= target", StringComparison.Ordinal),
        "Zapas zywej transmisji nie ma gornej granicy.");

    Console.WriteLine("OK: zywa transmisja ma zapas dzwieku napelniany osobnym watkiem");
}

static void TestBrakDyskuChmurowegoMowiPrawde()
{
    // ZGLOSZENIE Michala 15.09.2026: nagranie Radia Koszalin na dysku H (Google
    // Drive) "nie mozna odtworzyc", a program mowil "usluga chmurowa nie
    // odpowiedziala, ponow probe za 20 s". Dziennik pokazal cos innego:
    // DirectoryNotFoundException 0x80070003 - NIE MA CALEJ SCIEZKI, bo dysk
    // chmurowy nie byl wcale podlaczony. Michal: "jezeli jest problem z
    // dociagnieciem, to powinien byc inny komunikat".
    var brakKatalogu = WindowsMediaOutput.FriendlyPlaybackError(
        new DirectoryNotFoundException("System nie może odnaleźć określonej ścieżki."));
    Assert(brakKatalogu.Contains("katalogu", StringComparison.OrdinalIgnoreCase),
        "Brak katalogu na dysku chmurowym nie mowi o katalogu: " + brakKatalogu);
    Assert(brakKatalogu.Contains("Dysk Google", StringComparison.OrdinalIgnoreCase)
        || brakKatalogu.Contains("chmurow", StringComparison.OrdinalIgnoreCase),
        "Komunikat nie podpowiada sprawdzenia uslugi chmurowej: " + brakKatalogu);

    // Najwazniejsze: zadna rada "ponow za N sekund", bo czekanie nie podlaczy dysku.
    Assert(!brakKatalogu.Contains("Ponów", StringComparison.OrdinalIgnoreCase)
        && !brakKatalogu.Contains("Ponow", StringComparison.OrdinalIgnoreCase),
        "Komunikat o braku dysku nadal radzi czekac, a czekanie nic nie da: " + brakKatalogu);

    // Sam brakujacy plik to inna sprawa niz brak calego katalogu - komunikaty
    // musza sie roznic, inaczej znowu zlewaja sie dwie rozne przyczyny.
    var brakPliku = WindowsMediaOutput.FriendlyPlaybackError(
        new FileNotFoundException("nie ma pliku"));
    Assert(!string.Equals(brakPliku, brakKatalogu, StringComparison.Ordinal),
        "Brak pliku i brak calego katalogu daja ten sam komunikat.");

    Console.WriteLine("OK: brak dysku chmurowego mowi prawde, bez rady \"ponow za chwile\"");
}

static void TestLiveYouTubeUsesFfmpegAndDoesNotSeek()
{
    // 2026-09-14: ZGLOSZENIE. Transmisje na zywo (TVP Info, Korbielow) albo nie
    // graly, albo dzwiek cofal sie o kilka sekund co kilka sekund, a Rzeszow
    // gral dobrze. Przyczyny byly dwie i ten test broni obu naraz:
    //  1) rozwiazywanie adresu musi pytac klienta "android", bo czesc kanalow
    //     (np. Dominikanie Ustron) NIE oddaje strumienia zadnemu innemu;
    //  2) zywa transmisja musi isc przez ffmpeg i NIE MOZE udawac pliku o
    //     znanej dlugosci - inaczej warstwa wyzej przewija i zapetla dzwiek.
    var resolverZrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("YouTubeSourceResolver.cs"));
    if (!resolverZrodlo.Contains("player_client=default,android", StringComparison.Ordinal))
    {
        throw new InvalidOperationException(
            "Rozwiazywanie adresu YouTube nie pyta klienta android, wiec czesc "
            + "transmisji na zywo w ogole nie zwroci strumienia audio.");
    }

    var wyjscieZrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("WindowsMediaOutput.cs"));
    var indeksZywej = wyjscieZrodlo.IndexOf("FfmpegLocalAudioWaveStream.TryOpenLive", StringComparison.Ordinal);
    if (indeksZywej < 0)
    {
        throw new InvalidOperationException(
            "Transmisja na zywo nie idzie przez ffmpeg (brak TryOpenLive), wiec "
            + "wraca do systemowego odtwarzacza, ktory cofa dzwiek.");
    }
    // Szukamy UTWORZENIA systemowego odtwarzacza, a nie samej nazwy - inaczej
    // trafiamy we wlasny komentarz, ktory te nazwe wymienia.
    var indeksSystemowego = wyjscieZrodlo.IndexOf("new MediaFoundationReader(", StringComparison.Ordinal);
    if (indeksSystemowego >= 0 && indeksSystemowego < indeksZywej)
    {
        throw new InvalidOperationException(
            "Systemowy odtwarzacz jest wybierany przed ffmpegiem, wiec zywa "
            + "transmisja znowu trafi do odtwarzacza, ktory cofa dzwiek.");
    }

    var dekoderZrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("FfmpegLocalAudioWaveStream.cs"));
    foreach (var wymagane in new[]
    {
        "CanSeek => !_liveStream",
        "-live_start_index",
        "if (_liveStream) return;"
    })
    {
        if (!dekoderZrodlo.Contains(wymagane, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Dekoder zywej transmisji stracil zabezpieczenie \"{wymagane}\" - "
                + "dzwiek moze znowu sie cofac.");
        }
    }

    Console.WriteLine("OK: zywa transmisja YouTube idzie przez ffmpeg, bez przewijania i zapetlania");
}

// Zgloszenie 16.09.2026: "Ctrl+Shift+T niepotrzebnie mowi az tyle: Oryginalny
// TIDAL, odtwarzanie: Luka, Suzanne Vega, dlugosc 3 minut 51 sekund" oraz
// "Ctrl+E i R tez cos tam za duzo mowi". Sam czas ma wystarczyc.
//
// DWIE niezalezne przyczyny, dlatego dwie grupy asercji:
// 1. TimeTotal byl przechwytywany razem z ItemProperties PRZED sciezka czasu,
//    wiec mowil caly opis "co gra teraz" z dlugoscia slowami.
// 2. Pozostale czasy mialy przedrostki "Czas od poczatku:" / "Czas pozostaly:".
static void TestTidalDesktopCzasMowiSamaLiczbe()
{
    var glowneOkno = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));
    var indeksWlasciwosci = glowneOkno.IndexOf(
        "if (commandId == CommandIds.ItemProperties)", StringComparison.Ordinal);
    Assert(indeksWlasciwosci >= 0,
        "Nie znaleziono galezi wlasciwosci oryginalnego TIDALa - test nic nie mierzy.");
    var galazWlasciwosci = glowneOkno.Substring(
        indeksWlasciwosci,
        Math.Min(400, glowneOkno.Length - indeksWlasciwosci));
    Assert(!galazWlasciwosci.Contains("CommandIds.TimeTotal", StringComparison.Ordinal),
        "Czas calkowity znowu trafia do galezi wlasciwosci, wiec zamiast liczby "
        + "program powie caly opis utworu z dlugoscia slowami.");

    var indeksCzasu = glowneOkno.IndexOf(
        "TryAnnounceTidalDesktopTimeAsync(commandId)", StringComparison.Ordinal);
    Assert(indeksCzasu >= 0,
        "Skroty czasu nie wolaja juz sciezki czasu oryginalnego TIDALa.");

    var tidalZrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.TidalDesktop.cs"));
    foreach (var przedrostek in new[]
    {
        "$\"Czas od początku: {CommandRouter.FormatTime",
        "$\"Czas całkowity: {CommandRouter.FormatTime",
        "$\"Czas pozostały: {CommandRouter.FormatTime"
    })
    {
        Assert(!tidalZrodlo.Contains(przedrostek, StringComparison.Ordinal),
            $"Odczyt czasu oryginalnego TIDALa znowu dokleja przedrostek ({przedrostek}) - "
            + "Michal prosil o sama liczbe.");
    }
    // Asercja pozytywna: liczba naprawde jest mowiona, a nie usunieta razem
    // z przedrostkiem.
    foreach (var wymagane in new[]
    {
        "Announce(state.HasPosition\r\n                ? CommandRouter.FormatTime(state.Position)",
        "Announce(state.Duration > TimeSpan.Zero\r\n                ? CommandRouter.FormatTime(state.Duration)",
        "Announce(CommandRouter.FormatTime(pozostalo));"
    })
    {
        var bezCr = wymagane.Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert(
            tidalZrodlo.Contains(wymagane, StringComparison.Ordinal)
            || tidalZrodlo.Contains(bezCr, StringComparison.Ordinal),
            $"Odczyt czasu oryginalnego TIDALa nie mowi juz samej liczby ({bezCr}).");
    }

    Console.WriteLine("OK: czas utworu z oryginalnego TIDALa mowiony sama liczba");
}

static void TestSpotifyOknoOpcjiBezMartwychDsp()
{
    // ZGLOSZENIE Michala 18.09.2026: "Spotify ALT+SHIFT+ENTER jeszcze nie
    // podlaczone". Okno musi realnie powstac dla celu Spotify, dac wybor pamieci
    // pozycji i NIE pokazywac pol, ktorych wyjscie Spotify nie obsluguje
    // (predkosc, normalizacja, przejscia, cisza) - martwa kontrolka pod NVDA
    // to obietnica, ktorej program nie dowiezie.
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        ItemPlaybackOptionsWindow? utwor = null;
        ItemPlaybackOptionsWindow? album = null;
        ItemPlaybackOptionsWindow? sesja = null;
        try
        {
            utwor = new ItemPlaybackOptionsWindow(
                "Utwor Spotify",
                ResumePositionMode.Remember,
                playbackRateOverride: null,
                loudnessNormalizationOverride: null,
                smoothTrackTransitionsOverride: null,
                interTrackSilenceMillisecondsOverride: null,
                target: ItemPlaybackOptionsTarget.SpotifyItem);

            var pamiec = (ComboBox)utwor.FindName("ResumeModeBox");
            Assert(pamiec.IsEnabled && pamiec.Visibility == System.Windows.Visibility.Visible,
                "Pamiec pozycji Spotify musi byc aktywna - to jedyne realne ustawienie tej sesji.");
            Assert(pamiec.SelectedItem?.ToString() == "Pamiętaj pozycję odtwarzania",
                "Okno nie wczytalo zapisanego wyboru pamieci pozycji Spotify.");
            Assert(AutomationProperties.GetName(pamiec) == "Pozycja odtwarzania tego utworu lub odcinka",
                "Lista pamieci pozycji nie ma nazwy dla czytnika ekranu.");

            foreach (var martwa in new[]
                     {
                         "PlaybackRateBox",
                         "LoudnessNormalizationBox",
                         "SmoothTransitionsBox",
                         "InterTrackSilenceBox",
                     })
            {
                var pole = (ComboBox)utwor.FindName(martwa);
                Assert(pole.Visibility == System.Windows.Visibility.Collapsed,
                    $"Pole {martwa} jest martwe w Spotify i nie moze byc widoczne dla NVDA.");
            }

            // Dziedziczenie: album ma wlasny poziom miedzy utworem a sesja.
            album = new ItemPlaybackOptionsWindow(
                "Album Spotify",
                ResumePositionMode.Inherit,
                playbackRateOverride: null,
                loudnessNormalizationOverride: null,
                smoothTrackTransitionsOverride: null,
                interTrackSilenceMillisecondsOverride: null,
                target: ItemPlaybackOptionsTarget.SpotifyContainer);
            var pamiecAlbumu = (ComboBox)album.FindName("ResumeModeBox");
            Assert(pamiecAlbumu.SelectedItem?.ToString() == "Zgodnie z ustawieniem sesji Spotify lub globalnym",
                "Album Spotify musi jasno mowic, po czym dziedziczy pamiec pozycji.");

            // Opcje sesji Spotify nie moga obiecywac DSP.
            sesja = new ItemPlaybackOptionsWindow(
                "Sesja: Spotify",
                ResumePositionMode.Inherit,
                playbackRateOverride: null,
                loudnessNormalizationOverride: null,
                smoothTrackTransitionsOverride: null,
                interTrackSilenceMillisecondsOverride: null,
                target: ItemPlaybackOptionsTarget.Session,
                showAudioProcessingOptions: false,
                showPlaybackRateOption: false);
            Assert(((ComboBox)sesja.FindName("ResumeModeBox")).Visibility == System.Windows.Visibility.Visible,
                "Sesja Spotify nadal musi pozwalac ustawic pamiec pozycji.");
            foreach (var martwa in new[]
                     {
                         "PlaybackRateBox",
                         "LoudnessNormalizationBox",
                         "SmoothTransitionsBox",
                         "InterTrackSilenceBox",
                     })
            {
                Assert(((ComboBox)sesja.FindName(martwa)).Visibility == System.Windows.Visibility.Collapsed,
                    $"Opcje sesji Spotify obiecuja nieobslugiwane {martwa}.");
            }
        }
        catch (Exception exception)
        {
            failure = exception;
        }
        finally
        {
            utwor?.Close();
            album?.Close();
            sesja?.Close();
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null)
        throw failure;
}

static void TestSpotifyAlbumPokazujeTytulyUtworow()
{
    // ZGLOSZENIE Michala 18.09.2026: "Enter otwiera album, ale wpierw jak
    // w Tidal powinien wyswietlac tytuly utworow".
    //
    // BLAD, ktory to wywolal: kolejnosc pol ustawiana byla TYLKO dla widokow
    // TIDAL. W albumie Spotify czytnik czytal wiec najpierw wykonawce - ten sam
    // w kazdym wierszu - zamiast tytulu utworu, ktory jedyny rozroznia wiersze.
    var zrodlo = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));
    var fragment = zrodlo.IndexOf("OrderFieldsForContainer", StringComparison.Ordinal);
    if (fragment < 0)
        throw new Exception("Brak ustawiania kolejnosci pol w kontenerze.");

    // Kolejnosc pol musi byc ustawiana takze dla widokow Spotify, nie tylko TIDAL.
    var okolica = zrodlo.Substring(fragment, Math.Min(2000, zrodlo.Length - fragment));
    if (!okolica.Contains("_spotifyContainerViews", StringComparison.Ordinal))
        throw new Exception("Album Spotify nie ustawia tytulu utworu na pierwszym miejscu.");
    Console.WriteLine("OK: album Spotify pokazuje tytuly utworow jak w TIDAL");
}

static void TestSpotifyObslugaListyJakTidal()
{
    // Michal zglosil 18.09.2026: "enter na albumie srednio dziala, cos mi
    // strzalka w prawo odtworzyla". Sesja Spotify miala obsluge listy zrobiona
    // tylko w polowie: strzalka w prawo owszem, ale Enter i przejscia do albumu
    // oraz wykonawcy pomijaly Spotify i wpadaly do galezi dla innych zrodel.
    // Test pilnuje wszystkich czterech miejsc naraz, bo kazde osobno wyglada
    // niewinnie, a razem daja "raz dziala, raz nie".
    var glowne = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));

    // 1. Enter na albumie, playliscie, wykonawcy i podcascie Spotify OTWIERA
    //    zawartosc. Bez tego Enter spadal do NavigateTo(item.Title) i pokazywal
    //    pusta liste pod tytulem albumu.
    var enter = glowne.IndexOf("private void ActivateSelected()", StringComparison.Ordinal);
    if (enter < 0) throw new Exception("Nie znaleziono ActivateSelected w oknie glownym.");
    var enterSpotify = glowne.IndexOf("CanOpenSpotifyContainer(item)", enter, StringComparison.Ordinal);
    var enterPodcast = glowne.IndexOf("item.Kind == MediaItemKind.Podcast", enter, StringComparison.Ordinal);
    if (enterSpotify < 0)
        throw new Exception("Enter na kontenerze Spotify nie otwiera jego zawartosci.");
    // Kolejnosc ma znaczenie: galaz podcastu ponizej zabralaby podcast Spotify
    // do wlasnej bazy podcastow AMC, gdzie tego identyfikatora nie ma.
    if (enterPodcast >= 0 && enterPodcast < enterSpotify)
        throw new Exception("Podcast Spotify trafia do bazy podcastow zamiast do Spotify.");

    // 2. Strzalka w prawo dziala TYLKO na tym, co ma co otworzyc. Bez tego
    //    warunku brala takze utwor i zachowywala sie nieprzewidywalnie.
    var strzalka = glowne.IndexOf("&& SelectedItem is { } spotifyItem", StringComparison.Ordinal);
    if (strzalka < 0)
        throw new Exception("Brak obslugi strzalki w prawo dla Spotify.");
    if (!glowne.AsSpan(strzalka, Math.Min(220, glowne.Length - strzalka))
            .Contains("HasSpotifyRelations(spotifyItem)", StringComparison.Ordinal))
    {
        throw new Exception(
            "Strzalka w prawo w Spotify nie sprawdza, czy element ma co otworzyc.");
    }

    // 3. i 4. Przejscie do albumu i do wykonawcy musi znac Spotify, inaczej
    //    szuka albumu w LOKALNEJ bibliotece i mowi, ze nie ma.
    foreach (var (metoda, opis) in new[]
             {
                 ("public void GoToRelatedAlbum()", "albumu"),
                 ("public void GoToRelatedArtist()", "wykonawcy")
             })
    {
        var start = glowne.IndexOf(metoda, StringComparison.Ordinal);
        if (start < 0) throw new Exception($"Nie znaleziono metody {metoda}.");
        var koniec = glowne.IndexOf("\n    }", start, StringComparison.Ordinal);
        var trescMetody = glowne[start..(koniec < 0 ? glowne.Length : koniec)];
        if (!trescMetody.Contains("SpotifyPlaybackSettingsResolver.IsSpotifySession(ActionSession.Id)", StringComparison.Ordinal))
            throw new Exception($"Przejscie do {opis} nie obsluguje obu sesji Spotify.");
        if (!trescMetody.Contains("OpenSpotifyContainerAsync", StringComparison.Ordinal))
            throw new Exception($"Przejscie do {opis} w Spotify nie otwiera zawartosci.");
    }

    // Mierz wynik fabryki zamiast szukac napisu w arbitralnym oknie znakow.
    var fabryka = typeof(MainWindow).GetMethod("CreateRelatedSpotifyContainer",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
        ?? throw new Exception("Brak CreateRelatedSpotifyContainer w oknie glownym.");
    var pozycja = new MediaItem
    {
        Kind = MediaItemKind.Track, RelatedAlbumExternalId = "probe-album",
        RelatedArtistExternalId = "probe-artist", RelatedAlbumTitle = "Album probny",
        RelatedArtistName = "Wykonawca probny"
    };
    foreach (var rodzaj in new[] { MediaItemKind.Album, MediaItemKind.Artist })
    {
        var powiazany = fabryka.Invoke(null, new object[] { pozycja, rodzaj }) as MediaItem;
        if (powiazany?.Kind != rodzaj || !powiazany.Id.StartsWith("spotify:", StringComparison.Ordinal))
            throw new Exception("Fabryka nie utworzyla powiazania Spotify w zadanym rodzaju.");
    }

    // Dane powiazan musza faktycznie przychodzic z Spotify, inaczej przejscia
    // beda poprawne w kodzie i puste w dzialaniu.
    var klient = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyApiClient.cs"));
    foreach (var pole in new[]
             {
                 "RelatedAlbumExternalId", "RelatedAlbumTitle",
                 "RelatedArtistExternalId", "RelatedArtistName"
             })
    {
        if (!klient.Contains(pole, StringComparison.Ordinal))
            throw new Exception($"SpotifyApiClient nie wypelnia pola {pole}.");
    }
}

static void TestSpotifyBibliotekaTrafiaDoSesji()
{
    // Michal zglosil: "konto potwierdzone, ale sie nie synchronizuje". Przyczyna
    // byla, ze zalogowanie istnialo, a pobierania biblioteki nie bylo wcale.
    // Ten test pilnuje CALEGO lancucha, bo kazdy jego czlon osobno wyglada na
    // zrobiony, a przerwany daje konto bez muzyki - dokladnie to, co widzial.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyAccountWindow.xaml"));
    if (!okno.Contains("Sync_Click", StringComparison.Ordinal))
        throw new Exception("Okno konta Spotify nie ma przycisku pobierania biblioteki.");

    var kod = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyAccountWindow.xaml.cs"));
    if (!kod.Contains("private async void Sync_Click", StringComparison.Ordinal))
        throw new Exception("Przycisk pobierania biblioteki Spotify nie ma obslugi.");
    if (!kod.Contains("integration.SynchronizeAsync", StringComparison.Ordinal))
        throw new Exception("Obsluga pobierania nie wola SynchronizeAsync.");
    // Zalogowanie musi pobrac biblioteke od razu: samo "zalogowano" przy pustej
    // sesji wyglada dla uzytkownika jak awaria.
    var login = kod.IndexOf("LoginAsync", StringComparison.Ordinal);
    var syncPoLogowaniu = kod.IndexOf("SynchronizeCoreAsync();", login < 0 ? 0 : login, StringComparison.Ordinal);
    if (login < 0 || syncPoLogowaniu < 0)
        throw new Exception("Po zalogowaniu Spotify nie nastepuje pobranie biblioteki.");

    var glowne = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));
    if (!glowne.Contains("dialog.SynchronizedItems is { } spotifyItems", StringComparison.Ordinal))
        throw new Exception("Okno glowne nie odbiera pobranej biblioteki Spotify.");
    if (!glowne.Contains("private void ApplySpotifyItems", StringComparison.Ordinal))
        throw new Exception("Brak ApplySpotifyItems w oknie glownym.");
    if (!glowne.Contains("RestoreSpotifyCachedItems();", StringComparison.Ordinal))
        throw new Exception("Zapamietana biblioteka Spotify nie wraca po uruchomieniu programu.");
    // Odlaczenie konta czysci pamiec, inaczej po wylogowaniu zostalaby lista
    // cudzej albo nieaktualnej muzyki.
    if (!glowne.Contains("_state.Spotify.CachedCollectionItems.Clear();", StringComparison.Ordinal))
        throw new Exception("Odlaczenie konta Spotify nie czysci zapamietanej biblioteki.");
    Console.WriteLine("OK: pobieranie biblioteki Spotify trafia do sesji i przezywa restart");
}

static void TestSpotifyCzesciowyWynikZachowany()
{
    // Spotify potrafi odmowic jednej kolekcji, dajac reszte. Zwrocenie wtedy
    // pustej listy wygladalo by jak puste konto, wiec czesciowy wynik MUSI
    // wracac razem z ostrzezeniem.
    var api = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyApiClient.cs"));
    if (!api.Contains("items.AddRange(collected);", StringComparison.Ordinal))
        throw new Exception("Czesciowo pobrane pozycje Spotify sa odrzucane przy bledzie.");
    if (!api.Contains("Retry-After", StringComparison.Ordinal) && !api.Contains("RetryAfter", StringComparison.Ordinal))
        throw new Exception("Brak posluszenstwa wobec Retry-After: grozi blokada calej aplikacji.");
    var usluga = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyIntegrationService.cs"));
    if (!usluga.Contains("Nie udało się pobrać żadnej części biblioteki Spotify", StringComparison.Ordinal))
        throw new Exception("Calkowita awaria pobierania Spotify nie jest zglaszana uzytkownikowi.");
    Console.WriteLine("OK: czesciowa awaria pobierania Spotify zachowuje wynik i ostrzega");
}

static void TestSpotifyKontoPodCtrlF5()
{
    // Michal wskazal, ze konto Spotify ma byc tam, gdzie TIDAL i WiiM: pod
    // Ctrl+F5 w swojej sesji. Sprawdzamy CALY lancuch, bo kazdy jego czlon
    // osobno wyglada na zrobiony, a przerwany daje skrot, ktory milczy.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml.cs"));
    var galazCtrlF5 = okno.IndexOf("Ctrl+F5 nie ma polecenia w bieżącej sesji", StringComparison.Ordinal);
    if (galazCtrlF5 < 0)
        throw new Exception("Nie znaleziono galezi obslugi Ctrl+F5 w MainWindow.xaml.cs.");
    // Rozpoznanie sesji Spotify musi stac PRZED galezia zbiorcza, ktora mowi
    // "nie ma polecenia" - postawione po niej nigdy sie nie wykona.
    var wpiecie = okno.IndexOf("CommandIds.ManageSpotifyConnection", StringComparison.Ordinal);
    if (wpiecie < 0)
        throw new Exception("Ctrl+F5 nie wywoluje polecenia konta Spotify.");
    if (wpiecie > galazCtrlF5)
        throw new Exception(
            "Sesja Spotify jest sprawdzana PO galezi zbiorczej Ctrl+F5, wiec skrot powie "
                + "\"nie ma polecenia\" zamiast otworzyc okno konta.");
    if (!okno.Contains("public void ShowSpotifyAccountManager()", StringComparison.Ordinal))
        throw new Exception("Brak ShowSpotifyAccountManager w oknie glownym.");

    var router = File.ReadAllText(ZnajdzPlikZrodlowy("CommandRouter.cs"));
    if (!router.Contains("application.ShowSpotifyAccountManager();", StringComparison.Ordinal))
        throw new Exception("CommandRouter nie kieruje polecenia Spotify do okna konta.");

    // Pozycja menu musi byc widoczna w sesji Spotify - ukryta klamie o tym,
    // co program potrafi, a przy czytniku ekranu menu jest droga rownolegla
    // do skrotu, nie ozdoba.
    var xaml = File.ReadAllText(ZnajdzPlikZrodlowy("MainWindow.xaml"));
    if (!xaml.Contains("ManageSpotifyConnectionMenuItem", StringComparison.Ordinal))
        throw new Exception("Brak pozycji menu konta Spotify.");
    if (!okno.Contains("ManageSpotifyConnectionMenuItem.Visibility", StringComparison.Ordinal))
        throw new Exception("Widocznosc pozycji menu Spotify nie jest ustawiana wedlug sesji.");

    var paleta = File.ReadAllText(ZnajdzPlikZrodlowy("CommandPaletteSearch.cs"));
    if (!paleta.Contains("Ctrl+F5 (Spotify)", StringComparison.Ordinal))
        throw new Exception("Paleta polecen nie podaje skrotu Ctrl+F5 dla konta Spotify.");
}

static void TestSpotifyNiePrzesuwaNumerowSesji()
{
    // Numery sesji sa skrotami Alt+cyfra, ktore Michal ma wyuczone. Nowa
    // sesja nie moze zmienic znaczenia zadnego z nich - stad Spotify na
    // koncu. Test negatywny: pilnuje, ze nikt nie wsunie sesji w srodek.
    var ustawienia = File.ReadAllText(ZnajdzPlikZrodlowy("AppSettings.cs"));
    var oczekiwane = new (int Numer, string Sesja)[]
    {
        (1, "local"), (2, "wiim"), (3, "tidal"), (4, "appleMusic"), (5, "radio"), (6, "podcasts")
    };
    foreach (var (numer, sesja) in oczekiwane)
    {
        var wpis = $"[{numer}] = \"{sesja}\"";
        if (!ustawienia.Contains(wpis, StringComparison.Ordinal))
            throw new Exception(
                $"Domyslny numer sesji sie przesunal: brak {wpis}. Skroty Alt+cyfra zmienily znaczenie.");
    }
    if (!ustawienia.Contains("[7] = \"spotify\"", StringComparison.Ordinal))
        throw new Exception("Sesja Spotify nie ma domyslnego numeru (oczekiwany 7).");

    var sesje = new SessionManager(new AppSettings());
    if (sesje.FindSession("spotify") is null || sesje.FindSlot("spotify") != 7)
        throw new Exception("SessionManager nie tworzy sesji Spotify.");
}

static void TestSpotifyAdresPowrotuBezLocalhost()
{
    // Spotify odrzuca adres powrotu z nazwa localhost i wymaga 127.0.0.1,
    // a jego komunikat bledu nie wyjasnia przyczyny. Program musi powiedziec
    // to sam, ZANIM uzytkownik pojdzie sie logowac.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyAccountWindow.xaml.cs"));
    if (!okno.Contains("nie przyjmuje adresu z nazwą localhost", StringComparison.Ordinal))
        throw new Exception("Okno konta Spotify nie ostrzega przed nazwa localhost w adresie powrotu.");
    if (!okno.Contains("redirect.IsLoopback", StringComparison.Ordinal))
        throw new Exception("Adres powrotu Spotify nie jest ograniczony do adresu lokalnego.");

    var domyslny = File.ReadAllText(ZnajdzPlikZrodlowy("AppSettings.cs"));
    var poczatek = domyslny.IndexOf("class SpotifySettings", StringComparison.Ordinal);
    if (poczatek < 0) throw new Exception("Brak klasy SpotifySettings w ustawieniach.");
    var koniec = domyslny.IndexOf("class ", poczatek + 10, StringComparison.Ordinal);
    var sekcja = koniec < 0 ? domyslny[poczatek..] : domyslny[poczatek..koniec];
    // Komentarze odrzucamy: sekcja WYJASNIA, dlaczego nie uzywamy nazwy
    // localhost, wiec szukanie tego slowa w calym tekscie pada na wlasnym
    // opisie poprawki - blad wygladajacy identycznie jak prawdziwa wada.
    var linieKodu = sekcja
        .Split('\n')
        .Where(linia => !linia.TrimStart().StartsWith("//", StringComparison.Ordinal))
        .ToArray();
    var kod = string.Join('\n', linieKodu);
    if (kod.Contains("localhost", StringComparison.OrdinalIgnoreCase))
        throw new Exception("Domyslny adres powrotu Spotify uzywa nazwy localhost, ktorej Spotify nie przyjmuje.");
    if (!kod.Contains("127.0.0.1", StringComparison.Ordinal))
        throw new Exception("Domyslny adres powrotu Spotify nie wskazuje na 127.0.0.1.");
    // Sekret aplikacji nie moze trafic do ustawien: PKCE go nie potrzebuje,
    // a zapisany w pliku stanu bylby jawnym haslem na dysku.
    if (kod.Contains("ClientSecret", StringComparison.Ordinal))
        throw new Exception("Ustawienia Spotify przechowuja sekret aplikacji - PKCE go nie wymaga.");
}

static void TestSpotifyOknoNieZamykaSieWTrakcie()
{
    // Przy czytniku ekranu Escape naciska sie odruchowo. Zamkniecie okna w
    // trakcie logowania anuluje je po cichu, a uzytkownik nie ma skad
    // wiedziec, ze operacja nie doszla do konca.
    var okno = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyAccountWindow.xaml.cs"));
    var zamykanie = okno.IndexOf("void Window_Closing", StringComparison.Ordinal);
    if (zamykanie < 0)
        throw new Exception("Okno konta Spotify nie obsluguje proby zamkniecia.");
    var ciezar = okno[zamykanie..];
    if (!ciezar.Contains("e.Cancel = true;", StringComparison.Ordinal))
        throw new Exception("Okno konta Spotify da sie zamknac w trakcie logowania.");
    // Anulowanie nie moze byc cicha: pusty catch przy czytniku ekranu jest
    // nieodroznialny od sukcesu.
    if (!okno.Contains("Operacja Spotify przerwana zamknięciem okna", StringComparison.Ordinal))
        throw new Exception("Przerwane logowanie Spotify konczy sie cisza, bez komunikatu.");

    var xaml = File.ReadAllText(ZnajdzPlikZrodlowy("SpotifyAccountWindow.xaml"));
    if (!xaml.Contains("Closing=\"Window_Closing\"", StringComparison.Ordinal))
        throw new Exception("Okno konta Spotify nie ma podpietej obslugi zamykania.");
}

static string ZnajdzPlikZrodlowy(string nazwa)
{
    var katalog = AppContext.BaseDirectory;
    for (var i = 0; i < 12 && katalog is not null; i++)
    {
        var kandydat = Path.Combine(katalog, "src", "AccessibleMediaController.Windows", "Services", nazwa);
        if (File.Exists(kandydat)) return kandydat;
        // 2026-09-15: nie kazdy plik lezy w Services (np. MainWindow.xaml.cs jest
        // w korzeniu projektu Windows).  Bez tej sciezki test podpiecia skrotu
        // wywalal sie na "nie znaleziono pliku", zamiast sprawdzic kod.
        var kandydatKorzen = Path.Combine(katalog, "src", "AccessibleMediaController.Windows", nazwa);
        if (File.Exists(kandydatKorzen)) return kandydatKorzen;
        // 2026-09-15: czesc sprawdzanego kodu lezy w projekcie Core (katalog
        // skrotow, polecenia). Bez tego test pomocy kontekstowej wywalal sie na
        // braku pliku, zamiast sprawdzic kod.
        foreach (var podkatalog in new[] { "Presentation", "Commands", "Input", "Configuration", "Sessions", "Spotify" })
        {
            var kandydatCore = Path.Combine(
                katalog, "src", "AccessibleMediaController.Core", podkatalog, nazwa);
            if (File.Exists(kandydatCore)) return kandydatCore;
        }
        katalog = Path.GetDirectoryName(katalog);
    }
    throw new FileNotFoundException($"Nie znaleziono pliku zrodlowego {nazwa} w drzewie projektu.");
}

sealed class BlockingWaveStream : WaveStream
{
    private readonly WaveFormat _format = WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2);
    private long _position;

    public ManualResetEventSlim ReadStarted { get; } = new(false);
    public ManualResetEventSlim AllowReadToFinish { get; } = new(false);
    public override WaveFormat WaveFormat => _format;
    public override long Length => _format.AverageBytesPerSecond * 60L;
    public override long Position
    {
        get => _position;
        set => _position = Math.Clamp(value, 0, Length);
    }
    public override void Flush()
    {
    }
    public override int Read(byte[] buffer, int offset, int count)
    {
        ReadStarted.Set();
        if (!AllowReadToFinish.Wait(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("Testowy odczyt nie został zwolniony.");
        return 0;
    }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            AllowReadToFinish.Set();
            ReadStarted.Dispose();
            AllowReadToFinish.Dispose();
        }
        base.Dispose(disposing);
    }
}

sealed class FixedJsonHandler(string json) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
        RequestMessage = request
    });
}

sealed class FailingMirrorHandler(string json) : HttpMessageHandler
{
    public List<string> Hosts { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var host = request.RequestUri?.Host ?? "";
        Hosts.Add(host);
        if (host == "de1.api.radio-browser.info")
            return Task.FromException<HttpResponseMessage>(new HttpRequestException("Serwer próbny niedostępny"));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            RequestMessage = request
        });
    }
}

sealed class FixedDurationWaveStream(TimeSpan duration) : WaveStream
{
    private readonly WaveFormat _format = WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2);
    private long _position;
    public override WaveFormat WaveFormat => _format;
    public override long Length => checked((long)(duration.TotalSeconds * _format.AverageBytesPerSecond));
    public override long Position
    {
        get => _position;
        set => _position = Math.Clamp(value, 0, Length);
    }
    public override void Flush()
    {
    }
    public override int Read(byte[] buffer, int offset, int count) => 0;
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

sealed class BlockingSampleProvider : ISampleProvider, IDisposable
{
    public ManualResetEventSlim ReadStarted { get; } = new(false);
    public ManualResetEventSlim AllowReadToFinish { get; } = new(false);
    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2);
    public int Read(float[] buffer, int offset, int count)
    {
        ReadStarted.Set();
        if (!AllowReadToFinish.Wait(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("Testowy tor dźwięku nie został zwolniony.");
        return 0;
    }
    public void Dispose()
    {
        AllowReadToFinish.Set();
        ReadStarted.Dispose();
        AllowReadToFinish.Dispose();
    }
}

sealed class InvalidSampleProvider : ISampleProvider
{
    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2);

    public int Read(float[] buffer, int offset, int count)
    {
        Array.Fill(buffer, 0.25f, offset, count);
        if (count > 1) buffer[offset + 1] = float.NaN;
        if (count > 2) buffer[offset + 2] = float.PositiveInfinity;
        return count;
    }
}

sealed class PodcastHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<Uri> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request.RequestUri!);
        return Task.FromResult(respond(request));
    }
}

sealed class TidalOAuthRefreshHandler : HttpMessageHandler
{
    public string RequestBody { get; private set; } = string.Empty;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        RequestBody = request.Content is null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                "{\"access_token\":\"new-access-token\",\"expires_in\":86400,\"scope\":\"user.read collection.read\"}",
                Encoding.UTF8,
                "application/json")
        };
    }
}

sealed class PositionedConstantSampleProvider(
    int sampleRate,
    int channels,
    float value,
    long lengthFrames) : ISampleProvider
{
    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
    public long PositionFrames { get; set; }
    public TimeSpan Position => TimeSpan.FromSeconds(PositionFrames / (double)sampleRate);
    public TimeSpan Duration => TimeSpan.FromSeconds(lengthFrames / (double)sampleRate);

    public int Read(float[] buffer, int offset, int count)
    {
        var availableSamples = checked((lengthFrames - PositionFrames) * channels);
        var read = (int)Math.Min(Math.Max(0L, availableSamples), count);
        read -= read % channels;
        Array.Fill(buffer, value, offset, read);
        PositionFrames += read / channels;
        return read;
    }
}

sealed class TestRadioRecordingBackend(string initialPath) : IRadioRecordingBackend
{
    private int _part = 1;
    private TimeSpan _recordingDuration = TimeSpan.FromMinutes(1);

    public bool IsRecording { get; private set; } = true;
    public bool CanPauseRecording => true;
    public bool IsRecordingPaused { get; private set; }
    public TimeSpan RecordingDuration => _recordingDuration;
    public string CurrentPath { get; private set; } = initialPath;

    public RadioAudioSnapshot? RecentAudio { get; set; }
    public bool ReturnNullWhenStopping { get; set; }

    public bool TryGetRecentAudio(TimeSpan duration, out RadioAudioSnapshot? snapshot)
    {
        snapshot = RecentAudio;
        return snapshot is not null;
    }

    public string StartRecording(
        string folder,
        RadioRecordingFormat format,
        int bitrateKbps,
        string? preferredBaseName = null)
    {
        _part++;
        CurrentPath = Path.Combine(folder, $"{preferredBaseName ?? $"part-{_part}"}.wav");
        IsRecording = true;
        IsRecordingPaused = false;
        _recordingDuration = TimeSpan.Zero;
        return CurrentPath;
    }

    public string? StopRecording()
    {
        if (!IsRecording) return null;
        IsRecording = false;
        IsRecordingPaused = false;
        return ReturnNullWhenStopping ? null : CurrentPath;
    }

    public void PauseRecording()
    {
        if (!IsRecording) throw new InvalidOperationException("Nagrywanie nie trwa.");
        IsRecordingPaused = true;
    }

    public void ResumeRecording()
    {
        if (!IsRecording) throw new InvalidOperationException("Nagrywanie nie trwa.");
        IsRecordingPaused = false;
    }
}

sealed class TestWavePlayer : IWavePlayer
{
    public event EventHandler<StoppedEventArgs>? PlaybackStopped;

    public Action? OnPlay { get; set; }
    public int PlayCount { get; private set; }
    public int PauseCount { get; private set; }
    public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;
    public WaveFormat OutputWaveFormat { get; private set; } = new WaveFormat(48_000, 16, 2);
    public float Volume { get; set; } = 1f;

    public void Init(IWaveProvider waveProvider)
    {
        OutputWaveFormat = waveProvider.WaveFormat;
    }

    public void Play()
    {
        PlayCount++;
        PlaybackState = PlaybackState.Playing;
        OnPlay?.Invoke();
    }

    public void Pause()
    {
        PauseCount++;
        PlaybackState = PlaybackState.Paused;
    }

    public void Stop()
    {
        PlaybackState = PlaybackState.Stopped;
        PlaybackStopped?.Invoke(this, new StoppedEventArgs());
    }

    public void Dispose()
    {
    }
}
sealed class PodcastProgressCollector(List<PodcastDownloadProgress> updates)
    : IProgress<PodcastDownloadProgress>
{
    public void Report(PodcastDownloadProgress value) => updates.Add(value);
}
