using Tappy.App.Services;
using Tappy.Core.Models;

namespace Tappy.App.Tests;

public sealed class AnimationLibraryStoreTests
{
    [Fact]
    public void SaveThenLoadRoundTripsExactly()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AnimationLibraryStore(root);
            var library = new LedAnimationLibrary
            {
                Animations = [new LedAnimationDefinition { Name = "Rainbow" }],
                LastOpenAnimationId = null,
            };
            library.Normalize();
            library.LastOpenAnimationId = library.Animations[0].Id;
            store.Save(new LedAnimationLibrarySnapshot(library));

            var loaded = store.Load();

            var animation = Assert.Single(loaded.Animations);
            Assert.Equal("Rainbow", animation.Name);
            Assert.Equal(animation.Id, loaded.LastOpenAnimationId);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LoadWithNoFilesYetReturnsAnEmptyLibrary()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AnimationLibraryStore(root);
            Assert.Empty(store.Load().Animations);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ACorruptedPrimaryFileFallsBackToTheLastKnownGoodCopy()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AnimationLibraryStore(root);
            var goodLibrary = new LedAnimationLibrary { Animations = [new LedAnimationDefinition { Name = "Good save" }] };
            goodLibrary.Normalize();
            store.Save(new LedAnimationLibrarySnapshot(goodLibrary));

            // A second save creates the .lkg backup of the first (now-good) save,
            // then this save's own primary file is corrupted after the fact —
            // simulating a crash/interrupted write or on-disk corruption.
            var secondLibrary = new LedAnimationLibrary { Animations = [new LedAnimationDefinition { Name = "Second save" }] };
            secondLibrary.Normalize();
            store.Save(new LedAnimationLibrarySnapshot(secondLibrary));

            var primaryPath = Path.Combine(root, "animation-library.json");
            File.WriteAllText(primaryPath, "{ this is not valid json");

            var loaded = store.Load();

            var animation = Assert.Single(loaded.Animations);
            Assert.Equal("Good save", animation.Name);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Unreadable_library_is_reported_and_cannot_be_silently_overwritten()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AnimationLibraryStore(root);
            File.WriteAllText(Path.Combine(root, "animation-library.json"), "not json at all");

            var loaded = store.Load();

            Assert.Empty(loaded.Animations);
            Assert.Contains("protected", store.LoadWarning);
            Assert.Throws<InvalidDataException>(() => store.Save(LedAnimationLibrarySnapshot.Empty));
            Assert.Equal("not json at all", File.ReadAllText(Path.Combine(root, "animation-library.json")));
            Assert.False(File.Exists(Path.Combine(root, "animation-library.json.lkg")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData("{ broken primary")]
    [InlineData("null")]
    public void Save_after_recovery_never_replaces_the_good_backup_with_the_bad_primary(string corruptContent)
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AnimationLibraryStore(root);
            var original = new LedAnimationLibrary { Animations = [new LedAnimationDefinition { Name = "Keep my work" }] };
            original.Normalize();
            store.Save(new LedAnimationLibrarySnapshot(original));
            store.Save(new LedAnimationLibrarySnapshot(original));
            var primary = Path.Combine(root, "animation-library.json");
            var backup = primary + ".lkg";
            var goodBackup = File.ReadAllText(backup);
            File.WriteAllText(primary, corruptContent);
            Assert.Equal("Keep my work", Assert.Single(store.Load().Animations).Name);
            Assert.Contains("recovered", store.LoadWarning);

            store.Save(store.Load());
            Assert.Equal(goodBackup, File.ReadAllText(backup));
            Assert.Null(store.LoadWarning);
            File.WriteAllText(primary, "broken again");
            Assert.Equal("Keep my work", Assert.Single(store.Load().Animations).Name);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_failed_library_write_cleans_its_temporary_file_without_touching_other_files()
    {
        var root = NewTemporaryDirectory();
        try
        {
            var store = new AnimationLibraryStore(root);
            var blocked = Path.Combine(root, "animation-library.json");
            Directory.CreateDirectory(blocked);
            var error = Record.Exception(() => store.Save(LedAnimationLibrarySnapshot.Empty));
            Assert.True(error is IOException or UnauthorizedAccessException);
            Assert.Empty(Directory.GetFiles(root, "*.tmp"));
            Assert.True(Directory.Exists(blocked));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static string NewTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"Tappy-AppTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
