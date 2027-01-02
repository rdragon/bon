# Benchmarks

## Did a change make Bon faster or slower?

```powershell
dotnet run -c Release -- compare
```

This compares the working copy, including uncommitted changes, with `HEAD`. Add a commit to compare with that commit instead, for example `compare HEAD~1`. It takes more than two minutes. Do not use the computer for something heavy in the meantime.

- The time only differs if 1.00 is outside the 95% range. There are about thirty benchmarks, so in most runs at least one of them is outside its range by accident. Run the command again before you believe a difference.
- The allocated bytes hardly vary, so there even a small difference is almost always real.
- Both versions run the benchmarks of the working copy ([CoreBenchmarks.cs](Comparison/CoreBenchmarks.cs)). So the benchmarks must compile with the baseline: you cannot compare with a commit from before a change of the public API that they use.

## How does Bon compare with MessagePack?

```powershell
dotnet run -c Release -- report
```

This creates [docs/performance.html](../docs/performance.html), a report with graphs of the time, the message size and the allocated memory of Bon and [MessagePack](https://github.com/Cysharp/MessagePack-CSharp). Open it in a browser. It takes almost three minutes. Add a number to use fewer or more rounds than ten, for example `report 3` for a quick look. With fewer than eight rounds the report does not show which differences in time are real.

- The report uses the working copy, including uncommitted changes. Run the command again after a change to update the report.
- To see the effect of a small change on Bon itself, use `compare`. It is more precise, because it alternates between the two versions of Bon.
- The scenarios are in [Scenarios.cs](Report/Scenarios.cs). The report explains how they are measured.

## Other benchmarks

```powershell
dotnet run -c Release -- --filter *DeserializeArrayOfPerson*
```

This uses BenchmarkDotNet. Most of these benchmarks compare Bon with other serializers, also with Protobuf and JSON. They read the same array over and over. That is fine, because the processor cannot learn the pattern of 100,000 elements. Do not compare the times of two separate runs: on a processor with both fast and slow cores the same code can take twice as long in the next run.
