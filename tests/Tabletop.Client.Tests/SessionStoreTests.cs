using Tabletop.Client.Core;

namespace Tabletop.Client.Tests;

public class SessionStoreTests
{
    const string Jwt = "aaa.bbb.ccc";

    [Fact]
    public void The_in_memory_store_holds_the_login_for_the_run_and_writes_no_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"store-{Guid.NewGuid():N}"); Directory.CreateDirectory(dir);
        var before = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = dir;
            var store = SessionStore.InMemory();
            Assert.Null(store.Read());
            store.Write(Jwt);
            Assert.Equal(Jwt, store.Read());
            Assert.Null(SessionStore.InMemory().Read());   // its own, not another's
            store.Write("not-a-jwt");
            Assert.Null(store.Read());                     // the same shape check as the file
            store.Clear();
            Assert.Null(store.Read());
            Assert.Empty(Directory.EnumerateFileSystemEntries(dir));
        }
        finally { Environment.CurrentDirectory = before; Directory.Delete(dir, true); }
    }
}
