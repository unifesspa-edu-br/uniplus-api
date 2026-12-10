namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;

using System.Diagnostics.CodeAnalysis;

// Banco isolado para comprovar o total zero sem depender da ordem ou dos dados dos outros testes de endpoint.
[CollectionDefinition(Name, DisableParallelization = true)]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "xUnit ICollectionFixture<T> requires the collection definition type to be public.")]
[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Convenção de nome de coleção xUnit termina com 'Collection'.")]
public sealed class AutorizacaoTotaisVaziasEndpointCollection : ICollectionFixture<AutorizacaoEndpointFixture>
{
    public const string Name = "autorizacao-totais-vazias-endpoint";
}
