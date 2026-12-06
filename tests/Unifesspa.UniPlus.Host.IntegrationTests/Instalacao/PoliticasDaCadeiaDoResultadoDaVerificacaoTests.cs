namespace Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.Runtime.Handlers;

/// <summary>
/// O mesmo tipo de mensagem tem uma cadeia por handler preso à fila. A reentrega e a transação da Autorização escolhem a
/// cadeia pelo mesmo predicado, então as regras de falha da cadeia da Seleção mostram que ela fica de fora das duas: a
/// transação o Wolverine não aplica duas vezes à mesma cadeia, e a contagem dela não distingue a origem.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class PoliticasDaCadeiaDoResultadoDaVerificacaoTests
{
    private const string FrameDaTransacao = "EnrollDbContextInTransaction";

    private readonly HandlerChain _daAutorizacao;
    private readonly HandlerChain _daSelecao;

    public PoliticasDaCadeiaDoResultadoDaVerificacaoTests(MonolitoDaInstalacaoFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        HandlerGraph grafo = fixture.Factory.Services.GetRequiredService<HandlerGraph>();
        HandlerChain[] cadeias = [.. grafo.AllChains().Where(c => c.MessageType == typeof(ResultadoDaVerificacaoDeArquivo))];
        _daAutorizacao = DoHandler(cadeias, typeof(RegistrarResultadoDaVerificacaoDoDocumentoDaAutorizacaoHandler));
        _daSelecao = DoHandler(cadeias, typeof(RegistrarResultadoDaVerificacaoDoArquivoHandler));
    }

    [Fact]
    public void Autorizacao_RecebePoliticaDeReentrega() => _daAutorizacao.Failures.Should().HaveCount(2);

    [Fact(DisplayName = "O resultado da verificação da Autorização roda enrolado numa só transação do banco do módulo")]
    public void Autorizacao_RodaEmUmaTransacao()
    {
        FramesDaTransacao(_daAutorizacao).Should().Be(1);
    }

    [Fact]
    public void Selecao_RecebePoliticaDeReentrega() => _daSelecao.Failures.Should().HaveCount(2);

    [Fact(DisplayName = "A cadeia da Seleção roda numa só transação, a ambiente que o Wolverine aplica aos handlers que gravam")]
    public void Selecao_RodaNumaSoTransacao()
    {
        FramesDaTransacao(_daSelecao).Should().Be(1);
    }

    private static HandlerChain DoHandler(HandlerChain[] cadeias, Type handler) =>
        cadeias.Single(c => c.Handlers.Any(h => h.HandlerType == handler));

    private static int FramesDaTransacao(HandlerChain cadeia) =>
        cadeia.Middleware.Count(frame => frame.GetType().Name == FrameDaTransacao);
}
