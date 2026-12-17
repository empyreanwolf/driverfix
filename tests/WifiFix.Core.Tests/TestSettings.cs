using Xunit;

// Tests share the Stop flag (RunCancel), so run them one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
