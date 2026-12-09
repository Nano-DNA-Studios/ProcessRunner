# NanoDNA.ProcessRunner
A C# Library that provides a simple interface for executing Subprocesses or Shell calls through code.

This library is designed to be cross-platform, supporting Windows, MacOS, and Linux. It allows developers to run external processes, capture their output, and handle errors in a straightforward manner.

It is particularly useful for automation tasks, scripting, and integrating with other applications or services that require command-line interaction.

This library is used by Nano-DNA-Studios and MrDNAlex to create Controller/Manager libraries for applications that don't have a native API or SDK, allowing for easier integration and automation of tasks.

# Requirements
- Windows, MacOS, or Linux Operating System
- .NET 8 or Later

# Installation / Download
This Framework can be installed using NuGet, Downloading the Self-Contained DLL's or Cloning through GitHub.

## Install from NuGet
This library can be installed from the NuGet Package Manager, which is the recommended way to install it.

Alternatively, use the following command to install the Tool. Replace `<version>` with the appropriate version using `0.0.0` format.

```bash
dotnet add package NanoDNA.ProcessRunner --version <version>
```

## Download Self-Contained Builds
Visit the [``Release``](https://github.com/Nano-DNA-Studios/ProcessRunner/releases) Page and Download the Self-Contained Tars for your Target Platform and OS

## Clone and Build
Clone the latest state of the Repo and Build it locally.

```bash
git clone https://github.com/Nano-DNA-Studios/ProcessRunner
cd ProcessRunner
dotnet build
```

# Usage
The following shows examples of how to use the ProcessRunner library in your C# projects.

Ideally from these code snippets you can observe how powerful this could be when used correctly and use the library in your own projects. You can also extend functionality by creating your own custom runners.

## Different Run Commands and their use cases
There are 4 native ways to run commands using the ProcessRunner library in each Runner Class. They each have their use cases.

### Run
---
Default run commands, will return a `Result<int>`, the `Result<int>` class stores a optional `Message`, a `ResultStatus` enum which indicating the processes result and in this case a `int` result in the `Data` property which is the Processes exit code.

### RunAsync
---
This is the same as the default `Run` command, but runs the command `Asynchronously`. This is useful for long-running commands or when you want to avoid blocking the main thread.

### TryRun
---
This is a "simplified" version of the default run command. It returns a `Boolean` that automatically indicates if the process was successful or not. This can be used for quick commands that don't require detailed error handling or output processing. It is useful for simple commands where you only care about success or failure.

### TryRunAsync
---
This is the asynchronous version of the TryRun command. It returns a `Boolean` indicating if the process was successful or not, but it runs the command asynchronously. This is useful for long-running commands where you only care about success or failure without blocking the main thread.


## Run Commands as a Process (Process Runner)
The Process Runner class is used to run commands as a subprocess, it directly runs the specified applications executable. The class has QOL features making it easier to run and automate processes compared to the default .NET Process class.

The following example shows how to run the `dotnet help` command using the Process Runner class:

```csharp
//Create a Process Runner instance for the `dotnet` application
ProcessRunner processRunner = new ProcessRunner("dotnet");

//Run the command and get the result
Result<int> result = processRunner.Run("help");

//Verify that the command was successful by checking the status or exit code
if (result.IsSuccess || result.Status == ResultStatus.Success || result.Data == 0)
{
	Console.WriteLine("Successfully Ran \"dotnet help\"");

	foreach (string line in processRunner.STDOutput)
	{
		Console.WriteLine(line);
	}
}
else
{
	Console.WriteLine("Failed to run \"dotnet help\"");
	Console.WriteLine(result.Message);

	if (result.HasStackTrace)
	{
		Console.WriteLine(result.StackTrace);
	}
}
```

## Run Command through Default OS Shell Application (Command Runner)
The Command Runner class is used to run commands through the default shell application of the operating system. This is useful for commands that require shell features like piping or redirection.


The following example shows how to run the `echo Hello World` command using the Command Runner class:
```csharp
//Use the Default OS Shell Application to run a command (Picked automatically)
CommandRunner commandRunner = new CommandRunner();

//Run the command "echo Hello World"
Result<int> result = commandRunner.Run("echo Hello World");

//Verify that the command was successful by checking the status or exit code
if (result.IsSuccess || result.Status == ResultStatus.Success || result.Data == 0)
{
	Console.WriteLine("Successfully Ran \"echo Hello World\"");

	foreach (string line in commandRunner.STDOutput)
	{
		Console.WriteLine(line);
	}
}
else
{
	Console.WriteLine("Failed to run \"echo Hello World\"");
	Console.WriteLine(result.Message);

	if (result.HasStackTrace)
	{
		Console.WriteLine(result.StackTrace);
	}
}
```

## Handling Timeouts and Cancellations
---
The library includes native support for stopping hanging processes or passing cancellation tokens to asynchronous executions.

### Synchronous Execution with Timeout
If a process runs longer than the specified `TimeSpan`, `ProcessRunner` will automatically force-kill the entire process tree and return a status of `ResultStatus.Cancelled`.

```csharp
ProcessRunner runner = new ProcessRunner("ping");

// Run a command with a 5-second timeout limit
Result<int> result = runner.Run("127.0.0.1 -n 10", TimeSpan.FromSeconds(5));

if (result.IsCancelled || result.Status == ResultStatus.Cancelled || result.Data == -1)
{
    Console.WriteLine("The process hung and was safely terminated.");
}
```

### Asynchronous Execution with CancellationToken
You can pass a standard .NET `CancellationToken` to `RunAsync`. By default (`gracefulExit: false`), cancellation forcefully terminates the process tree. Passing `gracefulExit: true` attempts graceful termination first (`SIGTERM` on Linux/MacOS or Ctrl+C / stdin close on Windows) with a 5-second grace period before falling back to a forceful process tree kill. In all token-driven cancellation paths (pre-start, graceful exit, or forced kill), `RunAsync` waits for process exit and drains redirected streams before returning `ResultStatus.Cancelled`.

```csharp
using CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
CommandRunner runner = new CommandRunner();

Result<int> result = await runner.RunAsync("long-running-script.sh", cts.Token, gracefulExit: true);

if (result.IsCancelled || result.Status == ResultStatus.Cancelled || result.Data == -1)
{
	Console.WriteLine("The Process was cancelled by the user.");
}
```

### Error Diagnostics (`StackTrace`)
When `Run` or `RunAsync` returns `ResultStatus.Error`, `result.StackTrace` (checked via `result.HasStackTrace`) contains the full diagnostic output for debugging:
- **Non-zero exit code:** Full captured `STDError` output (falling back to `STDOutput` if `STDError` is empty, or `null` if neither stream produced output).
- **Null process start (`Process.Start` returns `null`):** `Environment.StackTrace`.
- **Unexpected exception in `RunAsync`:** Full exception details (`ex.ToString()`).

```csharp
CommandRunner runner = new CommandRunner();
Result<int> result = await runner.RunAsync("invalid-command");

if (result.IsError)
{
	Console.WriteLine($"Exit Code: {result.Data}");
	Console.WriteLine(result.Message);

	if (result.HasStackTrace)
	{
		Console.WriteLine(result.StackTrace);
	}
}
```

## Real-Time Data Capturing (Event Subscriptions)
Instead of waiting for a process to complete to inspect `STDOutput` or `STDError`, you can subscribe to events to process lines in real-time as they are written to the stream by the underlying application.

```csharp
ProcessRunner runner = new ProcessRunner("dotnet");

// Subscribe to real-time output line events
runner.STDOutputReceived += (sender, args) =>
{
    if (!string.IsNullOrEmpty(args.Data))
    {
        Console.WriteLine($"[LIVE OUT] {args.Data}");
    }
};

runner.STDErrorReceived += (sender, args) =>
{
    if (!string.IsNullOrEmpty(args.Data))
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"[LIVE ERR] {args.Data}");
        Console.ResetColor();
    }
};

// Execute command while events capture ongoing text chunks
await runner.RunAsync("watch test");
```

## Advanced Properties and Binary Stream Reading
When working with standard output streams that emit raw byte arrays instead of text lines (such as image rendering, media transcoding, or file streaming binaries), you can access the underlying streams directly.

### Exposed Binary Properties
* `STDOutputBytes`: Returns a thread-safe `byte[]` array snapshot of the complete stdout memory stream.
* `STDErrorBytes`: Returns a thread-safe `byte[]` array snapshot of the complete stderr memory stream.
* `StandardOutputBinaryReader`: An active `BinaryReader` mapping straight to the internal standard output stream buffer.
* `StandardErrorBinaryReader`: An active `BinaryReader` mapping straight to the internal standard error stream buffer.

### Verification Tools
You can check whether an executable is available on the system or resolve its path through `ApplicationCache`. Verified executable paths are cached in memory across runner instances so repeated checks do not re-invoke the OS lookup utility (`where` on Windows, `which` on Unix):

```csharp
bool hasFfmpeg = ApplicationCache.IsApplicationAvailable("ffmpeg");

if (hasFfmpeg && ApplicationCache.TryGetApplicationPath("ffmpeg", out string? ffmpegPath))
{
    Console.WriteLine($"FFmpeg verified at: {ffmpegPath}");
}

// Evict a single cached entry or reset the entire cache if installed tools change at runtime
ApplicationCache.Invalidate("ffmpeg");
ApplicationCache.Clear();
```

## Making your own Custom Runner
You can create your own custom runner by inheriting from the `BaseProcessRunner` class. This allows you to customize the behavior of the runner, such as adding additional features or modifying the way commands are executed. All boilerplate is taken care of, allowing you to focus on custom execution logic or extra features.

# License
This project is available under the NanoDNA Community License 1.0.

Individuals may use and modify the project for personal, hobby, educational, or research purposes outside the work or operations of a business or institution. Qualifying small businesses may use and modify it for their own project if they have no more than 20 people and no more than USD $10,000 in project revenue during the preceding rolling 12-month period.

Businesses that exceed either threshold and institutional users must obtain separate written authorization from NanoDNA Studios. Redistribution or providing the software, modified versions, or derivative works to another person or entity also requires separate written authorization for each recipient.

For licensing requests, contact: Mr.DNAlexandre@gmail.com

This is a source-available license. It is not an OSI-approved open-source license.
