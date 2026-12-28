using Xunit;

// контейнеры тестов запускаются последовательно, чтобы не перегружать рабочую машину
[assembly: CollectionBehavior(DisableTestParallelization = true)]
