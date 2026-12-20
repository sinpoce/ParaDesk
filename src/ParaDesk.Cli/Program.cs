using System;

internal static class ConsoleEntry
{
    [STAThread]
    private static int Main(string[] args)
    {
        var command = new string[args.Length + 1];
        command[0] = "--cli";
        Array.Copy(args, 0, command, 1, args.Length);
        return ParaDesk.Program.Main(command);
    }
}
