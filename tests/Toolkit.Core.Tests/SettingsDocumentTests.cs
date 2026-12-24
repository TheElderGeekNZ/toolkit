using Toolkit.Core;

namespace Toolkit.Core.Tests;

public class SettingsDocumentTests
{
    [Fact]
    public void Round_trip_keeps_tool_indent_cidr_and_history()
    {
        var document = new SettingsDocument
        {
            LastToolId = "subnet",
            IndentSize = 4,
            LastCidr = "192.168.1.10/24"
        };
        document.AddTextHistory("hash-text", "abc", new Dictionary<string, string>
        {
            ["SHA-256"] = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"
        });

        var loaded = SettingsDocument.FromJson(document.ToJson());

        Assert.True(loaded.Ok);
        Assert.Equal("subnet", loaded.Value!.LastToolId);
        Assert.Equal(4, loaded.Value.IndentSize);
        Assert.Equal("192.168.1.10/24", loaded.Value.LastCidr);
        Assert.Equal("hash-text", loaded.Value.History[0].Operation);
        Assert.Equal("abc", loaded.Value.History[0].InputPreview);
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            loaded.Value.History[0].Outputs["SHA-256"]);
        Assert.Equal(DateTimeOffset.UtcNow.Date, loaded.Value.History[0].At.UtcDateTime.Date);
    }

    [Fact]
    public void Broken_json_fails()
    {
        var loaded = SettingsDocument.FromJson("{");

        Assert.False(loaded.Ok);
    }

    [Fact]
    public void Indent_other_than_2_or_4_loads_as_2()
    {
        var loaded = SettingsDocument.FromJson("""{"indentSize":3}""");

        Assert.True(loaded.Ok);
        Assert.Equal(2, loaded.Value!.IndentSize);
        Assert.Equal("hash-encoding", loaded.Value.LastToolId);
        Assert.Equal("", loaded.Value.LastCidr);
        Assert.Empty(loaded.Value.History);
    }

    [Fact]
    public void Text_history_truncates_preview_and_outputs_and_caps_at_20()
    {
        var document = new SettingsDocument();
        var longText = new string('a', 90);
        var longOutput = new string('b', 2005);

        for (var i = 0; i < 21; i++)
        {
            document.AddTextHistory("base64-encode", longText, new Dictionary<string, string>
            {
                ["result"] = longOutput
            });
        }

        Assert.Equal(20, document.History.Count);
        Assert.Equal(80, document.History[0].InputPreview.Length);
        Assert.True(document.History[0].InputTruncated);
        Assert.Equal(2000, document.History[0].Outputs["result"].Length);
        Assert.True(document.History[0].OutputTruncated);
        Assert.Equal("base64-encode", document.History[0].Operation);
        Assert.Equal("base64-encode", document.History[19].Operation);
    }

    [Fact]
    public void File_history_stores_the_path_and_no_extra_text()
    {
        var document = new SettingsDocument();
        var path = "C:\\temp\\" + new string('p', 1100) + ".bin";

        document.AddFileHistory("hash-file", path, new Dictionary<string, string>
        {
            ["MD5"] = "abc"
        });

        Assert.Equal(1024, document.History[0].InputPreview.Length);
        Assert.True(document.History[0].InputTruncated);
        Assert.Equal("hash-file", document.History[0].Operation);
        Assert.Equal("abc", document.History[0].Outputs["MD5"]);
    }

    [Fact]
    public void Null_history_entries_are_dropped()
    {
        var loaded = SettingsDocument.FromJson("""{"history":[null,{"operation":"hash-text","inputPreview":"abc","outputs":{"SHA-256":"ba78"}}]}""");

        Assert.True(loaded.Ok);
        Assert.Single(loaded.Value!.History);
        Assert.Equal("hash-text", loaded.Value.History[0].Operation);
    }

    [Fact]
    public void Last_timestamp_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastTimestamp = "1700000000" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastTimestamp":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("1700000000", loaded.Value!.LastTimestamp);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastTimestamp);
    }

    [Fact]
    public void Regex_settings_round_trip_and_null_pattern_loads_empty()
    {
        var document = new SettingsDocument
        {
            LastRegexPattern = @"(\w+)",
            RegexIgnoreCase = true,
            RegexMultiline = true,
            RegexSingleline = false
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastRegexPattern":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal(@"(\w+)", loaded.Value!.LastRegexPattern);
        Assert.True(loaded.Value.RegexIgnoreCase);
        Assert.True(loaded.Value.RegexMultiline);
        Assert.False(loaded.Value.RegexSingleline);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastRegexPattern);
        Assert.False(missing.Value.RegexIgnoreCase);
    }

    [Fact]
    public void Last_dns_name_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastDnsName = "example.com" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastDnsName":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("example.com", loaded.Value!.LastDnsName);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastDnsName);
    }

    [Fact]
    public void Rename_settings_round_trip_and_nulls_load_empty()
    {
        var document = new SettingsDocument
        {
            LastRenameFolder = @"C:\photos",
            LastRenamePrefix = "trip-",
            LastRenameSuffix = "-final",
            LastRenameNumber = "01"
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson(
            """{"lastRenameFolder":null,"lastRenamePrefix":null,"lastRenameSuffix":null,"lastRenameNumber":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal(@"C:\photos", loaded.Value!.LastRenameFolder);
        Assert.Equal("trip-", loaded.Value.LastRenamePrefix);
        Assert.Equal("-final", loaded.Value.LastRenameSuffix);
        Assert.Equal("01", loaded.Value.LastRenameNumber);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastRenameFolder);
        Assert.Equal("", missing.Value.LastRenamePrefix);
        Assert.Equal("", missing.Value.LastRenameSuffix);
        Assert.Equal("", missing.Value.LastRenameNumber);
    }

    [Fact]
    public void Snippets_round_trip_and_nulls_load_empty()
    {
        var document = new SettingsDocument
        {
            Snippets =
            [
                new Snippet { Shortcut = "sig", Expansion = "hello\nthere" },
                new Snippet { Shortcut = "Sig", Expansion = "" }
            ]
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"snippets":null}""");
        var nullEntry = SettingsDocument.FromJson("""{"snippets":[null,{"shortcut":null,"expansion":null}]}""");

        Assert.True(loaded.Ok);
        Assert.Equal(["sig", "Sig"], loaded.Value!.Snippets.Select(snippet => snippet.Shortcut));
        Assert.Equal("hello\nthere", loaded.Value.Snippets[0].Expansion);
        Assert.Equal("", loaded.Value.Snippets[1].Expansion);
        Assert.True(missing.Ok);
        Assert.Empty(missing.Value!.Snippets);
        Assert.True(nullEntry.Ok);
        Assert.Single(nullEntry.Value!.Snippets);
        Assert.Equal("", nullEntry.Value.Snippets[0].Shortcut);
        Assert.Equal("", nullEntry.Value.Snippets[0].Expansion);
    }

    [Fact]
    public void Notes_round_trip_and_nulls_load_empty()
    {
        var document = new SettingsDocument
        {
            Notes =
            [
                new Note { Title = "Work", Body = "hello\nthere" },
                new Note { Title = "work", Body = "" }
            ]
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"notes":null}""");
        var nullEntry = SettingsDocument.FromJson("""{"notes":[null,{"title":null,"body":null}]}""");

        Assert.True(loaded.Ok);
        Assert.Equal(["Work", "work"], loaded.Value!.Notes.Select(note => note.Title));
        Assert.Equal("hello\nthere", loaded.Value!.Notes[0].Body);
        Assert.Equal("", loaded.Value!.Notes[1].Body);
        Assert.True(missing.Ok);
        Assert.Empty(missing.Value!.Notes);
        Assert.True(nullEntry.Ok);
        Assert.Single(nullEntry.Value!.Notes);
        Assert.Equal("", nullEntry.Value!.Notes[0].Title);
        Assert.Equal("", nullEntry.Value!.Notes[0].Body);
    }

    [Fact]
    public void Code_snippets_round_trip_and_nulls_load_empty()
    {
        var document = new SettingsDocument
        {
            CodeSnippets =
            [
                new CodeSnippet { Title = "Work", Language = "C#", Body = "hello\nthere" },
                new CodeSnippet { Title = "work", Language = "", Body = "" }
            ]
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"codeSnippets":null}""");
        var nullEntry = SettingsDocument.FromJson("""{"codeSnippets":[null,{"title":null,"language":null,"body":null}]}""");

        Assert.True(loaded.Ok);
        Assert.Equal(["Work", "work"], loaded.Value!.CodeSnippets.Select(snippet => snippet.Title));
        Assert.Equal("C#", loaded.Value!.CodeSnippets[0].Language);
        Assert.Equal("hello\nthere", loaded.Value!.CodeSnippets[0].Body);
        Assert.Equal("", loaded.Value!.CodeSnippets[1].Language);
        Assert.Equal("", loaded.Value!.CodeSnippets[1].Body);
        Assert.True(missing.Ok);
        Assert.Empty(missing.Value!.CodeSnippets);
        Assert.True(nullEntry.Ok);
        Assert.Single(nullEntry.Value!.CodeSnippets);
        Assert.Equal("", nullEntry.Value!.CodeSnippets[0].Title);
        Assert.Equal("", nullEntry.Value!.CodeSnippets[0].Language);
        Assert.Equal("", nullEntry.Value!.CodeSnippets[0].Body);
    }

    [Fact]
    public void Duplicate_folders_round_trip_and_nulls_load_empty()
    {
        var document = new SettingsDocument
        {
            DuplicateFolders = ["C:\\a", "C:\\b"]
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"duplicateFolders":null}""");
        var nullEntry = SettingsDocument.FromJson("""{"duplicateFolders":[null,"   ","C:\\a","\t"]}""");

        Assert.True(loaded.Ok);
        Assert.Equal(["C:\\a", "C:\\b"], loaded.Value!.DuplicateFolders);
        Assert.True(missing.Ok);
        Assert.Empty(missing.Value!.DuplicateFolders);
        Assert.True(nullEntry.Ok);
        Assert.Equal(["C:\\a", "\t"], nullEntry.Value!.DuplicateFolders);
    }

    [Fact]
    public void Last_disk_folder_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastDiskFolder = @"C:\data" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastDiskFolder":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal(@"C:\data", loaded.Value!.LastDiskFolder);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastDiskFolder);
    }

    [Fact]
    public void Last_http_url_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastHttpUrl = "https://example.com" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastHttpUrl":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("https://example.com", loaded.Value!.LastHttpUrl);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastHttpUrl);
    }

    [Fact]
    public void Last_scan_host_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastScanHost = "127.0.0.1" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastScanHost":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("127.0.0.1", loaded.Value!.LastScanHost);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastScanHost);
    }

    [Fact]
    public void Last_ping_host_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastPingHost = "127.0.0.1" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastPingHost":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("127.0.0.1", loaded.Value!.LastPingHost);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastPingHost);
    }

    [Fact]
    public void Last_process_filter_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastProcessFilter = "Toolkit" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastProcessFilter":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("Toolkit", loaded.Value!.LastProcessFilter);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastProcessFilter);
    }

    [Fact]
    public void Last_startup_filter_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastStartupFilter = "Toolkit" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastStartupFilter":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("Toolkit", loaded.Value!.LastStartupFilter);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastStartupFilter);
    }

    [Fact]
    public void Last_connection_filter_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastConnectionFilter = "443" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastConnectionFilter":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("443", loaded.Value!.LastConnectionFilter);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastConnectionFilter);
    }

    [Fact]
    public void Color_history_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { ColorHistory = ["#3366CC", "#000000"] };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"colorHistory":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal(["#3366CC", "#000000"], loaded.Value!.ColorHistory);
        Assert.True(missing.Ok);
        Assert.Empty(missing.Value!.ColorHistory);
    }

    [Fact]
    public void Window_layouts_round_trip_and_null_loads_empty()
    {
        var document = new SettingsDocument
        {
            WindowLayouts =
            [
                new WindowLayout
                {
                    Name = "Desk",
                    Windows =
                    [
                        new SavedWindow
                        {
                            ProcessName = "notepad",
                            Title = "Untitled - Notepad",
                            Left = 10,
                            Top = 20,
                            Width = 300,
                            Height = 200
                        }
                    ]
                }
            ]
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"windowLayouts":null}""");

        Assert.True(loaded.Ok);
        Assert.Single(loaded.Value!.WindowLayouts);
        Assert.Equal("Desk", loaded.Value.WindowLayouts[0].Name);
        Assert.Equal("notepad", loaded.Value.WindowLayouts[0].Windows[0].ProcessName);
        Assert.Equal("Untitled - Notepad", loaded.Value.WindowLayouts[0].Windows[0].Title);
        Assert.Equal(10, loaded.Value.WindowLayouts[0].Windows[0].Left);
        Assert.Equal(20, loaded.Value.WindowLayouts[0].Windows[0].Top);
        Assert.Equal(300, loaded.Value.WindowLayouts[0].Windows[0].Width);
        Assert.Equal(200, loaded.Value.WindowLayouts[0].Windows[0].Height);
        Assert.True(missing.Ok);
        Assert.Empty(missing.Value!.WindowLayouts);
    }

    [Fact]
    public void Last_registry_path_round_trips_and_null_loads_empty()
    {
        var document = new SettingsDocument { LastRegistryPath = @"HKEY_CURRENT_USER\Environment" };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"lastRegistryPath":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal(@"HKEY_CURRENT_USER\Environment", loaded.Value!.LastRegistryPath);
        Assert.True(missing.Ok);
        Assert.Equal("", missing.Value!.LastRegistryPath);
    }

    [Fact]
    public void Screenshot_style_round_trips_and_invalid_values_load_defaults()
    {
        var document = new SettingsDocument { ScreenshotColor = "Blue", ScreenshotThickness = 8 };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"screenshotColor":null,"screenshotThickness":0}""");
        var invalid = SettingsDocument.FromJson("""{"screenshotColor":"Purple","screenshotThickness":3}""");

        Assert.True(loaded.Ok);
        Assert.Equal("Blue", loaded.Value!.ScreenshotColor);
        Assert.Equal(8, loaded.Value.ScreenshotThickness);
        Assert.True(missing.Ok);
        Assert.Equal("Red", missing.Value!.ScreenshotColor);
        Assert.Equal(4, missing.Value.ScreenshotThickness);
        Assert.True(invalid.Ok);
        Assert.Equal("Red", invalid.Value!.ScreenshotColor);
        Assert.Equal(4, invalid.Value.ScreenshotThickness);
    }

    [Fact]
    public void Pinned_clipboard_items_round_trip_and_null_loads_empty()
    {
        var document = new SettingsDocument
        {
            PinnedClipboardItems =
            [
                new ClipboardItem { Text = "alpha", Pinned = true, CopiedAt = DateTimeOffset.UnixEpoch }
            ]
        };

        var loaded = SettingsDocument.FromJson(document.ToJson());
        var missing = SettingsDocument.FromJson("""{"pinnedClipboardItems":null}""");

        Assert.True(loaded.Ok);
        Assert.Equal("alpha", loaded.Value!.PinnedClipboardItems[0].Text);
        Assert.True(missing.Ok);
        Assert.Empty(missing.Value!.PinnedClipboardItems);
    }
}
