using Revelei.Cli;

// PB97: revelei-cli. Ctrl+C cancels the run after the engine's current step and exits 4.
using CancellationTokenSource stop = new();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

return await Cli.RunAsync(args, Console.Out, Console.Error, stop.Token, Console.In).ConfigureAwait(false);
