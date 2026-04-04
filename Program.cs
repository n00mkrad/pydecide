using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

internal static class Program
{
    private const string Placeholder = "<PYTHON_SCRIPT_PATH>";
    private const int VK_SHIFT = 0x10;
    private const int VK_F3 = 0x72;

    private static bool DoLog = false;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            DoLog = args.Contains("--log", StringComparer.OrdinalIgnoreCase);
            Log("=== PyLauncher start ===");
            Log($"Base dir: {AppContext.BaseDirectory}");
            Log($"Raw args count: {args.Length}");

            for (int i = 0; i < args.Length; i++)
                Log($"args[{i}] = {args[i]}");

            if (args.Length == 0)
            {
                Log("No arguments received.");
                return 1;
            }

            string scriptPath = Path.GetFullPath(args[0]);
            string[] extraArgs = args.Length > 1 ? args[1..] : [];

            Log($"Resolved script path: {scriptPath}");
            Log($"Script exists: {File.Exists(scriptPath)}");
            Log($"Extra args count: {extraArgs.Length}");

            bool shiftHeld = IsKeyHeld(VK_SHIFT);
            bool f3Held = IsKeyHeld(VK_F3);
            bool runWithPython = shiftHeld || f3Held;

            Log($"Shift held: {shiftHeld}");
            Log($"F3 held: {f3Held}");
            Log($"Python mode: {runWithPython}");

            if (runWithPython)
            {
                Log("Launching via python from PATH...");
                return StartPython(scriptPath, extraArgs);
            }

            string progFile = Path.Combine(AppContext.BaseDirectory, "prog.txt");
            Log($"Looking for prog.txt: {progFile}");

            if (!File.Exists(progFile))
            {
                string message = $"prog.txt was not found:\r\n{progFile}";
                Log(message);
                ShowGuiErrorIfWinExe(message);
                return 2;
            }

            string text = File.ReadAllText(progFile, Encoding.UTF8).Trim();
            Log($"prog.txt content: {text}");

            if (string.IsNullOrWhiteSpace(text))
            {
                Log("prog.txt is empty.");
                return 3;
            }

            text = Environment.ExpandEnvironmentVariables(text);
            Log($"Expanded content: {text}");

            List<string> tokens = TokenizeCommand(text);
            Log($"Token count before replacement: {tokens.Count}");

            for (int i = 0; i < tokens.Count; i++)
            {
                Log($"token[{i}] before = {tokens[i]}");
                tokens[i] = tokens[i].Replace(Placeholder, scriptPath, StringComparison.Ordinal);
                Log($"token[{i}] after  = {tokens[i]}");
            }

            if (tokens.Count == 0)
            {
                Log("No usable command tokens found in prog.txt.");
                return 4;
            }

            return StartConfigured(tokens, extraArgs);
        }
        catch (Exception ex)
        {
            Log("Unhandled exception:");
            Log(ex.ToString());
            ShowGuiErrorIfWinExe(ex.ToString());
            return 100;
        }
    }

    private static bool IsKeyHeld(int virtualKey)
    {
        return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    private static int StartPython(string scriptPath, string[] extraArgs)
    {
        ProcessStartInfo psi = new()
        {
            FileName = "python",
            UseShellExecute = false,
            CreateNoWindow = false,
            WorkingDirectory = Path.GetDirectoryName(scriptPath) ?? AppContext.BaseDirectory
        };

        psi.ArgumentList.Add(scriptPath);

        foreach (string arg in extraArgs)
            psi.ArgumentList.Add(arg);

        DumpProcessStartInfo(psi);

        using Process? process = Process.Start(psi);
        if (process == null)
        {
            Log("Process.Start returned null.");
            return 5;
        }

        Log($"Started process id: {process.Id}");
        return 0;
    }

    private static int StartConfigured(List<string> tokens, string[] extraArgs)
    {
        ProcessStartInfo psi = new()
        {
            FileName = tokens[0],
            UseShellExecute = false,
            CreateNoWindow = false,
            WorkingDirectory = AppContext.BaseDirectory
        };

        for (int i = 1; i < tokens.Count; i++)
            psi.ArgumentList.Add(tokens[i]);

        foreach (string arg in extraArgs)
            psi.ArgumentList.Add(arg);

        DumpProcessStartInfo(psi);

        using Process? process = Process.Start(psi);
        if (process == null)
        {
            Log("Process.Start returned null.");
            return 6;
        }

        Log($"Started process id: {process.Id}");
        return 0;
    }

    private static void DumpProcessStartInfo(ProcessStartInfo psi)
    {
        Log($"Start FileName: {psi.FileName}");
        Log($"Start WorkingDirectory: {psi.WorkingDirectory}");
        Log($"UseShellExecute: {psi.UseShellExecute}");
        Log($"CreateNoWindow: {psi.CreateNoWindow}");
        Log($"ArgumentList count: {psi.ArgumentList.Count}");

        for (int i = 0; i < psi.ArgumentList.Count; i++)
            Log($"ArgumentList[{i}] = {psi.ArgumentList[i]}");
    }

    private static List<string> TokenizeCommand(string command)
    {
        List<string> tokens = [];
        StringBuilder current = new();
        bool inQuotes = false;

        for (int i = 0; i < command.Length; i++)
        {
            char c = command[i];

            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (!inQuotes && char.IsWhiteSpace(c))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0) tokens.Add(current.ToString());

        return tokens;
    }

    private static void ShowGuiErrorIfWinExe(string message)
    {
        if (HasConsoleWindow()) return;

        try
        {
            MessageBoxW(IntPtr.Zero, message, "PyLauncher", 0x00000010);
        }
        catch
        {
        }
    }

    private static bool HasConsoleWindow()
    {
        return GetConsoleWindow() != IntPtr.Zero;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    private static void Log(string text)
    {
        if (!DoLog) return;
        Console.WriteLine(text);
    }
}