namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine;

using static EncerramentoDaConvocacaoDeTeste;
using static ProcessoComHabilitacaoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class LeituraIsoladaDasConvocacoesNoBancoTests(CascadingFixture fixture, HostDoFimDoPrazoNasConvocacoes ambiente)
    : IClassFixture<HostDoFimDoPrazoNasConvocacoes>
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Encerrar_FalhaEmUmProcesso_EncerraOsDemaisERetomaDepois(int posicao)
    {
        await using CandidataInscritaDeTeste primeira = await CriarAsync("primeira");
        await using CandidataInscritaDeTeste segunda = await CriarAsync("segunda");
        await using CandidataInscritaDeTeste terceira = await CriarAsync("terceira");
        Guid[] convocacoes = [ (await ConvocarEEnviarAsync(primeira)).Convocacao, (await ConvocarEEnviarAsync(segunda)).Convocacao,
            (await ConvocarEEnviarAsync(terceira)).Convocacao ];
        CandidataInscritaDeTeste[] candidatas = [primeira, segunda, terceira];
        foreach (CandidataInscritaDeTeste candidata in candidatas) candidata.IrPara(FimDoEnvio.AddMinutes(1));
        (await ExecutarAsync(candidatas, candidatas[posicao].Processo.Id)).Should().Be(2);
        await ConferirAsync(candidatas, convocacoes, [.. candidatas.Select((_, indice) => indice == posicao ? (DateTimeOffset?)null : FimDoEnvio)]);
        (await ExecutarAsync(candidatas, null)).Should().Be(1);
        await ConferirAsync(candidatas, convocacoes, [FimDoEnvio, FimDoEnvio, FimDoEnvio]);
    }

    private Task<CandidataInscritaDeTeste> CriarAsync(string nome) =>
        CandidataInscritaDeTeste.CriarAsync(fixture, Montar(nome), host: ambiente.Host);

    private static async Task ConferirAsync(CandidataInscritaDeTeste[] candidatas, Guid[] convocacoes, DateTimeOffset?[] esperados)
    {
        for (int indice = 0; indice < candidatas.Length; indice++)
            (await EncerradoEmAsync(candidatas[indice], convocacoes[indice])).Should().Be(esperados[indice]);
    }

    private static async Task<int> ExecutarAsync(CandidataInscritaDeTeste[] candidatas, Guid? processoComFalha)
    {
        using ServiceProvider servicos = CriarServicos(candidatas[0].Servicos, processoComFalha);
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, NullLogger<LeituraIsoladaDosPrazos>.Instance);
        IEncerramentoDoPrazoRepository repositorio = Substitute.For<IEncerramentoDoPrazoRepository>();
        repositorio.ListarProcessosDasConvocacoesAsync(Arg.Any<CancellationToken>()).Returns(candidatas.Select(c => c.Processo.Id).ToArray());
        (Result<int> resposta, IEnumerable<object> mensagens) = await EncerrarPrazosDasConvocacoesCommandHandler.Handle(new(), repositorio, leitura,
            Options.Create(new EncerramentoDoPrazoOptions()), new FakeTimeProvider(FimDoEnvio.AddMinutes(1)), CancellationToken.None);
        await using AsyncServiceScope escopo = candidatas[0].Servicos.CreateAsyncScope();
        foreach (EncerrarPrazoDoPreenchimentoCommand comando in mensagens.OfType<EncerrarPrazoDoPreenchimentoCommand>())
            await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(comando);
        return resposta.Value;
    }

    private static ServiceProvider CriarServicos(IServiceProvider origem, Guid? processoComFalha)
    {
        ServiceCollection servicos = new();
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Scoped(_ => origem.CreateScope()));
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Scoped(sp => CriarPrazos(sp.GetRequiredService<IServiceScope>().ServiceProvider, processoComFalha)));
        return servicos.BuildServiceProvider();
    }

    private static PrazosAEncerrarDasConvocacoes CriarPrazos(IServiceProvider servicos, Guid? processoComFalha)
    {
        IChamadasPublicadasReader original = servicos.GetRequiredService<IChamadasPublicadasReader>();
        IChamadasPublicadasReader chamadas = Substitute.For<IChamadasPublicadasReader>();
        chamadas.DoProcessoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            chamada.ArgAt<Guid>(0) == processoComFalha ? throw new InvalidOperationException() :
            original.DoProcessoAsync(chamada.ArgAt<Guid>(0), chamada.ArgAt<CancellationToken>(1)));
        return new PrazosAEncerrarDasConvocacoes(new ChamadasDoProcesso(chamadas,
            servicos.GetRequiredService<IProcessoSeletivoRepository>(), servicos.GetRequiredService<Unifesspa.UniPlus.Selecao.Application.Abstractions.IRegistroCodecsEnvelope>()),
            servicos.GetRequiredService<IConvocacaoReader>(), servicos.GetRequiredService<IEncerramentoDoPrazoRepository>(),
            NullLogger<PrazosAEncerrarDasConvocacoes>.Instance);
    }
}
