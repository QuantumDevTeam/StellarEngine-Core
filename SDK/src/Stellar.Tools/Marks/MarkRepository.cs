using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Stellar.Tools.Diagnostics;

namespace Stellar.Tools.Marks;

/// <summary>
/// The marks of a git repository, and the hooks that check them.
/// </summary>
public sealed class MarkRepository
{
    private const string HookMark = "# stellar marks";
    private static readonly string[] HookNames = ["pre-commit", "pre-merge-commit", "pre-push"];

    private MarkRepository(string root)
    {
        Root = root;
    }

    /// <summary>
    /// Gets the folder of the repository.
    /// </summary>
    public string Root { get; }

    private static bool IsRepository(string directory)
    {
        string git = Path.Combine(directory, ".git");
        return Directory.Exists(git) || File.Exists(git);
    }

    /// <summary>
    /// Opens the repository a directory lies in.
    /// </summary>
    /// <param name="directory">The directory.</param>
    /// <returns>The repository.</returns>
    /// <exception cref="ToolException">Thrown if there is none.</exception>
    public static MarkRepository Open(string directory)
    {
        return new MarkRepository(Path.GetFullPath(Git(directory, "rev-parse", "--show-toplevel").Trim()));
    }

    /// <summary>
    /// Opens the core of an installation and the repositories its marks name.
    /// </summary>
    /// <param name="root">The root of the installation.</param>
    /// <param name="paths">The repositories: <see cref="MarkCatalog.Repositories"/>.</param>
    /// <returns>The repositories, the core first, each once.</returns>
    /// <exception cref="ToolException">Thrown if a repository named without <c>*</c> is not there.</exception>
    public static IReadOnlyList<MarkRepository> OpenAll(string root, IReadOnlyList<string> paths)
    {
        List<string> directories = [root];
        foreach (string path in paths)
        {
            if (Path.GetFileName(path) != "*")
            {
                if (!IsRepository(path))
                {
                    throw new ToolException($"{path} is not a repository");
                }

                directories.Add(path);
                continue;
            }

            string area = Path.GetDirectoryName(path)!;
            if (Directory.Exists(area))
            {
                directories.AddRange(Directory
                    .GetDirectories(area)
                    .Where(IsRepository)
                    .OrderBy(directory => directory, StringComparer.Ordinal));
            }
        }

        return
        [
            .. directories
                .Select(Open)
                .GroupBy(repository => repository.Root, StringComparer.OrdinalIgnoreCase)
                .Select(same => same.First())
        ];
    }

    /// <summary>
    /// Finds the marks of the files in the folder, the ignored ones left out.
    /// </summary>
    /// <param name="scanner">The scanner.</param>
    /// <returns>The marks.</returns>
    public IReadOnlyList<Mark> ScanFiles(MarkScanner scanner)
    {
        return
        [
            .. Split(Git(Root, "ls-files", "-z", "--cached", "--others", "--exclude-standard"))
                .Where(scanner.Knows)
                .Distinct()
                .Where(file => File.Exists(Path.Combine(Root, file)))
                .SelectMany(file => scanner.Scan(file, File.ReadAllText(Path.Combine(Root, file))))
        ];
    }

    /// <summary>
    /// Finds the marks of what the next commit changes, as it will be committed.
    /// </summary>
    /// <param name="scanner">The scanner.</param>
    /// <returns>The marks, the old ones of the changed files too.</returns>
    public IReadOnlyList<Mark> ScanStaged(MarkScanner scanner)
    {
        return
        [
            .. Split(Git(Root, "diff", "--cached", "--name-only", "-z", "--diff-filter=ACMRT", "--no-ext-diff"))
                .Where(scanner.Knows)
                .SelectMany(file => scanner.Scan(file, Git(Root, "show", ":" + file)))
        ];
    }

    /// <summary>
    /// Finds the marks of a commit.
    /// </summary>
    /// <param name="scanner">The scanner.</param>
    /// <param name="revision">The commit.</param>
    /// <returns>The marks.</returns>
    public IReadOnlyList<Mark> ScanRevision(MarkScanner scanner, string revision)
    {
        string commit = Git(Root, "rev-parse", "--verify", "--end-of-options", revision + "^{commit}").Trim();
        return
        [
            .. Split(Git(Root, "ls-tree", "-r", "-z", "--name-only", "--full-tree", commit))
                .Where(scanner.Knows)
                .Where(new HashSet<string>(FilesWithMarks(commit), StringComparer.Ordinal).Contains)
                .SelectMany(file => scanner.Scan(file, Git(Root, "show", commit + ":" + file)))
        ];
    }

    /// <summary>
    /// Puts in the hooks that check the marks of every commit, merge and push.
    /// </summary>
    /// <returns>The hooks written.</returns>
    /// <exception cref="ToolException">Thrown if the repository has a hook of somebody else: it is left alone.</exception>
    public IReadOnlyList<string> InstallHooks()
    {
        string hooks = HooksDirectory();
        var paths = HookNames.ToDictionary(name => name, name => Path.Combine(hooks, name));

        string? foreign = paths.Values.FirstOrDefault(path => File.Exists(path) && !IsOurs(path));
        if (foreign is not null)
        {
            throw new ToolException(
                $"{foreign} is not a hook of 'stellar marks': add 'stellar marks check' to it by hand");
        }

        Directory.CreateDirectory(hooks);
        foreach (KeyValuePair<string, string> pair in paths)
        {
            string what = pair.Key == "pre-push" ? "--revision HEAD" : "--staged";
            // A command that is missing or fails stops the commit too: nothing goes unchecked by accident
            File.WriteAllText(pair.Value,
                $"#!/bin/sh\n{HookMark}\nstellar marks check {what} || {{\n  echo \"Stopped by the marks of the code (stellar marks check {what})\" >&2\n  exit 1\n}}\n");
#if NET
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(pair.Value,
                    File.GetUnixFileMode(pair.Value)
                    | UnixFileMode.UserExecute
                    | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherExecute);
            }
#endif
        }

        return [.. paths.Values];
    }

    /// <summary>
    /// Takes the hooks out, only those <see cref="InstallHooks"/> made.
    /// </summary>
    /// <returns>The hooks removed.</returns>
    public IReadOnlyList<string> RemoveHooks()
    {
        string hooks = HooksDirectory();
        List<string> removed =
        [
            .. HookNames
                .Select(name => Path.Combine(hooks, name))
                .Where(path => File.Exists(path) && IsOurs(path))
        ];
        removed.ForEach(File.Delete);
        return removed;
    }

    private static bool IsOurs(string path)
    {
        return File.ReadAllText(path).Contains(HookMark);
    }

    private string HooksDirectory()
    {
        return Path.GetFullPath(Path.Combine(Root, Git(Root, "rev-parse", "--git-path", "hooks").Trim()));
    }

    // git grep ends with 1 when it finds nothing
    private IEnumerable<string> FilesWithMarks(string commit)
    {
        string prefix = commit + ":";
        return Split(Git(Root, [0, 1], "grep", "-l", "-z", "-I", "-F", "--full-name", "-e", "#<", commit))
            .Select(entry =>
                entry.StartsWith(prefix, StringComparison.Ordinal) ? entry.Substring(prefix.Length) : entry);
    }

    private static IEnumerable<string> Split(string output)
    {
        return output.Split(['\0'], StringSplitOptions.RemoveEmptyEntries);
    }

    private static string Git(string directory, params string[] arguments)
    {
        return Git(directory, [0], arguments);
    }

    private static string Git(string directory, int[] successes, params string[] arguments)
    {
        var start = new ProcessStartInfo("git", string.Join(" ", arguments.Select(Quote)))
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false)
        };

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new ToolException("git was not found", exception);
        }

        using (process)
        {
            var error = Task.Run(() => process.StandardError.ReadToEnd());
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            return successes.Contains(process.ExitCode)
                ? output
                : throw new ToolException(
                    $"git {string.Join(" ", arguments)} in {directory} failed: {error.Result.Trim()}");
        }
    }

    private static string Quote(string argument)
    {
        return "\"" + argument.Replace("\"", "\\\"") + "\"";
    }
}
