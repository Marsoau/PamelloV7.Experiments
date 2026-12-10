using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Logging;

namespace PamelloV7.Experiments.Game.Components;

/// <summary>
/// Queue changes made by replacing the whole queue (PlayerQueueSongsReplace): sent and forgotten, like every command.
/// What actually happens shows up as the server's own update.
/// </summary>
public static class QueueEdits
{
    /// <summary>
    /// Text dropped onto the window as PEQL queries: each line is one (like comma-separated ones), and a YouTube video
    /// dragged from the browser (a link or a thumbnail) is made into its plain URL.
    /// </summary>
    public static string[] DroppedQueries(string text) =>
        text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(q => q.Trim().Trim(','))
            .Where(q => q.Length > 0)
            .Select(YouTubeLinks.Normalize)
            .ToArray();

    /// <summary>
    /// Replaces the selected player's whole queue. <paramref name="songs"/> are PEQL queries (a song id is one),
    /// joined with commas. The server keeps playing the same entry wherever it ends up.
    /// </summary>
    public static void Replace(PamelloClientComponent pamello, IEnumerable<string> songs) {
        string peql = string.Join(",", songs);

        // Not in the wrapper's command list yet, so sent by its path.
        Send("PlayerQueueSongsReplace",
            () => pamello.Client.Commands.ExecuteCommandPathAsync("PlayerQueueSongsReplace?songs=" + Uri.EscapeDataString(peql)));
    }

    /// <summary>
    /// Puts <paramref name="queries"/> in place of the entry being played (the rest of the queue as it is on the server
    /// right now); with nothing being played, they become the queue.
    /// </summary>
    public static void ReplaceCurrent(PamelloClientComponent pamello, IReadOnlyCollection<string> queries) {
        if (queries.Count == 0) return;

        var queue = pamello.SelectedPlayer.Value?.Queue;
        if (queue == null) return;

        var songs = queue.Entries?.Select(e => e.Song.Id.ToString()).ToList() ?? [];
        int position = queue.Position;

        if (position >= 0 && position < songs.Count) {
            songs.RemoveAt(position);
            songs.InsertRange(position, queries);
        }
        else {
            songs = queries.ToList();
        }

        Replace(pamello, songs);
    }

    public static async void Send(string name, Func<Task> command) {
        try {
            await command();
        }
        catch (Exception e) {
            Logger.Error(e, $"Pamello: {name} failed");
        }
    }
}
