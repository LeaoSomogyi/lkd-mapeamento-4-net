// Testes em série: alguns trocam a CultureInfo.CurrentCulture da thread (peça 1) e cada classe tem a sua
// WebApplicationFactory com o seu repository em memória.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
