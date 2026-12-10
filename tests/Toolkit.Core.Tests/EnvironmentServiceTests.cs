using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class EnvironmentServiceTests
{
    [Fact]
    public void Load_sorts_each_list_and_keeps_stored_spelling()
    {
        var store = new FakeStore();
        store.User["B"] = "2";
        store.User["a"] = "1";
        store.Process["PATH"] = @"C:\Windows";
        store.Process["A"] = "from-process";

        var result = new EnvironmentService(store).Load();

        Assert.True(result.Ok);
        Assert.Equal(["a", "B"], result.Value!.User.Select(row => row.Name));
        Assert.Equal(["1", "2"], result.Value.User.Select(row => row.Value));
        Assert.Equal(["A", "PATH"], result.Value.Process.Select(row => row.Name));
        Assert.Equal(["from-process", @"C:\Windows"], result.Value.Process.Select(row => row.Value));
    }

    [Fact]
    public void User_and_process_keep_their_own_path()
    {
        var store = new FakeStore();
        store.User["PATH"] = "user-path";
        store.Process["PATH"] = "process-path";

        var result = new EnvironmentService(store).Load();

        Assert.Equal("user-path", Assert.Single(result.Value!.User).Value);
        Assert.Equal("process-path", Assert.Single(result.Value.Process).Value);
    }

    [Fact]
    public void Save_new_name_writes_it_and_deletes_nothing()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).SaveUser("FOO", "bar", null);

        Assert.True(result.Ok);
        Assert.Equal("bar", store.User["FOO"]);
        Assert.Equal("1", store.User["KEEP"]);
        Assert.Equal(1, store.Mutations);
    }

    [Fact]
    public void Save_same_name_different_case_keeps_stored_spelling()
    {
        var store = new FakeStore();
        store.User["Path"] = "old";

        var result = new EnvironmentService(store).SaveUser("PATH", "new", "Path");

        Assert.True(result.Ok);
        Assert.Equal("new", store.User["Path"]);
        Assert.False(store.User.ContainsKey("PATH"));
        Assert.Equal("Path", Assert.Single(result.Value!.User).Name);
    }

    [Fact]
    public void Save_without_previous_name_updates_the_stored_key()
    {
        var store = new FakeStore();
        store.User["Path"] = "old";

        var result = new EnvironmentService(store).SaveUser("PATH", "new", null);

        Assert.True(result.Ok);
        Assert.Equal("new", store.User["Path"]);
        Assert.False(store.User.ContainsKey("PATH"));
    }

    [Fact]
    public void Rename_writes_the_new_name_then_removes_the_old_name()
    {
        var store = new FakeStore();
        store.User["OLD"] = "1";

        var result = new EnvironmentService(store).SaveUser("NEW", "2", "OLD");

        Assert.True(result.Ok);
        Assert.Equal("2", store.User["NEW"]);
        Assert.False(store.User.ContainsKey("OLD"));
    }

    [Fact]
    public void Save_keeps_spaces_in_the_value()
    {
        var store = new FakeStore();

        var result = new EnvironmentService(store).SaveUser("KEEP", " bar ", null);

        Assert.True(result.Ok);
        Assert.Equal(" bar ", store.User["KEEP"]);
    }

    [Fact]
    public void Rejected_names_leave_the_store_unchanged()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";
        var service = new EnvironmentService(store);

        Assert.Equal("Enter a name.", service.SaveUser("", "x", null).Error);
        Assert.Equal("Enter a name.", service.SaveUser("   ", "x", null).Error);
        Assert.Equal("A variable name cannot contain '='.", service.SaveUser("A=B", "x", null).Error);
        Assert.Equal("1", store.User["KEEP"]);
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Blank_value_leaves_the_store_unchanged()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).SaveUser("FOO", "", null);

        Assert.Equal("Enter a value.", result.Error);
        Assert.False(store.User.ContainsKey("FOO"));
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Store_exception_on_set_is_the_status_and_leaves_the_store_unchanged()
    {
        var store = new FakeStore { SetException = new ArgumentException("bad name") };

        var result = new EnvironmentService(store).SaveUser("FOO", "bar", null);

        Assert.False(result.Ok);
        Assert.Equal("bad name", result.Error);
        Assert.Empty(store.User);
    }

    [Fact]
    public void Rename_keeps_both_names_when_delete_throws()
    {
        var store = new FakeStore { DeleteException = new InvalidOperationException("delete failed") };
        store.User["OLD"] = "1";

        var result = new EnvironmentService(store).SaveUser("NEW", "2", "OLD");

        Assert.False(result.Ok);
        Assert.Equal("delete failed", result.Error);
        Assert.Equal("2", store.User["NEW"]);
        Assert.Equal("1", store.User["OLD"]);
    }

    [Fact]
    public void Delete_removes_the_stored_name_ignoring_case()
    {
        var store = new FakeStore();
        store.User["Path"] = "old";

        var result = new EnvironmentService(store).DeleteUser("PATH");

        Assert.True(result.Ok);
        Assert.False(store.User.ContainsKey("Path"));
        Assert.Empty(result.Value!.User);
    }

    [Fact]
    public void Delete_missing_name_returns_the_snapshot()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).DeleteUser("MISSING");

        Assert.True(result.Ok);
        Assert.Equal("KEEP", Assert.Single(result.Value!.User).Name);
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Delete_blank_name_does_not_call_the_store()
    {
        var store = new FakeStore();
        store.User["KEEP"] = "1";

        var result = new EnvironmentService(store).DeleteUser("");

        Assert.Equal("Enter a name.", result.Error);
        Assert.Equal("1", store.User["KEEP"]);
        Assert.Equal(0, store.Mutations);
    }

    [Fact]
    public void Filter_keeps_rows_whose_name_or_value_contains_the_query()
    {
        var rows = new List<EnvVariable> { new("FOO", "bar"), new("A", "book") };

        Assert.Equal(rows, EnvironmentService.Filter(rows, ""));
        Assert.Equal(["FOO", "A"], EnvironmentService.Filter(rows, "oo").Select(row => row.Name));
        Assert.Equal("FOO", Assert.Single(EnvironmentService.Filter(rows, "BAR")).Name);
        Assert.Empty(EnvironmentService.Filter(rows, "zz"));
        Assert.Empty(EnvironmentService.Filter(new List<EnvVariable> { new("FOO", "bar") }, " "));
        Assert.Equal("A", Assert.Single(EnvironmentService.Filter(new List<EnvVariable> { new("A", "b c") }, " ")).Name);
    }

    private sealed class FakeStore : IEnvironmentStore
    {
        public Dictionary<string, string> User { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Process { get; } = new(StringComparer.Ordinal);
        public Exception? SetException { get; init; }
        public Exception? DeleteException { get; init; }
        public int Mutations { get; private set; }

        public IReadOnlyDictionary<string, string> Read(EnvironmentVariableTarget target)
        {
            var source = target == EnvironmentVariableTarget.Process ? Process : User;
            return new Dictionary<string, string>(source, StringComparer.Ordinal);
        }

        public void SetUser(string name, string? value)
        {
            if (value is null)
            {
                if (DeleteException is not null)
                    throw DeleteException;
                Mutations++;
                User.Remove(name);
                return;
            }

            if (SetException is not null)
                throw SetException;
            Mutations++;
            User[name] = value;
        }
    }
}
