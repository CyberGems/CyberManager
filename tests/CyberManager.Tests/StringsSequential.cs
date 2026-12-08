using Xunit;

namespace CyberManager.Tests;

/// <summary>
/// Tests in this collection change the process-wide language through a live window, which
/// <see cref="CyberManager.Common.I18n.Strings.UseLanguage"/> cannot isolate. Disabling
/// parallelization runs them outside the parallel set, so their temporary language never
/// reaches a test that is reading <c>Strings.T</c> at the same time. Classes that only need
/// their own language scope should use <c>UseLanguage</c> instead of joining this collection.
/// </summary>
[CollectionDefinition("StringsSequential", DisableParallelization = true)]
public sealed class StringsSequential;
