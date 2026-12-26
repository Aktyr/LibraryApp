using NUnit.Framework;

// Тесты изолированы по фикстурам: внутри фикстуры порядок и общее состояние
// сохраняются, разные фикстуры идут параллельно. Лимит — чтобы не перегружать
// машину и не плодить таймауты на медленном CI.
[assembly: Parallelizable(ParallelScope.Fixtures)]
[assembly: LevelOfParallelism(4)]
