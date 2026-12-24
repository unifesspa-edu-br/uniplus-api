namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using JasperFx.CodeGeneration;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

/// <summary>
/// A API sobre o banco da fixture, em que só a configuração lida do processo publicado muda: ganha a fase do resultado da classificação,
/// conduzida por unidade que não é a dona do processo, e o que o cálculo atende.
/// </summary>
internal static class HostComCalculoDeTeste
{
    internal static readonly ProdutoDaFase Resultado = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);

    internal static readonly ProdutoDaFase Definitivo = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo);

    internal static readonly FaseCronograma FaseDoResultado = FaseCronograma.Reidratar(ChaveLocal.Criar("resultado").Value!, Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(99, DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow.AddDays(31), UnidadesDeTeste.Cga),
        new PublicacoesDaFase([Resultado, Definitivo], null, ["CLASSIFICACAO"], null), [], null);

    /// <param name="umaOpcao">Se o processo passa a ter uma única opção de curso, e então o cálculo pode ser gravado.</param>
    /// <param name="antesDeGravar">O que acontece depois da leitura das inscrições e antes da gravação do cálculo.</param>
    /// <param name="antesDeAvancarAsRevisoes">O que acontece depois de salvo o cálculo, ainda sem confirmar, e antes de avançar as revisões.</param>
    // O código que o Wolverine compila antes, com o Host, já cria os serviços originais: aqui ele é gerado de novo, com os trocados.
    internal static WebApplicationFactory<HostAssemblyMarker> Criar(CascadingFixture fixture, bool umaOpcao = false,
        Func<Guid, Task>? antesDeGravar = null, Func<Task>? antesDeAvancarAsRevisoes = null) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IRegistroCodecsEnvelope>(_ => new CodecComCalculo(umaOpcao)));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IUnidadeDaFaseNaVersaoVigente>(static escopo =>
                new UnidadesComAFaseAcrescentada(ActivatorUtilities.CreateInstance<UnidadeDaFaseNaVersaoVigente>(escopo), FaseDoResultado)));
            if (antesDeGravar is not null) TrocarLeitorDoUltimoCalculo(servicos, antesDeGravar);
            if (antesDeAvancarAsRevisoes is not null) TrocarGravacaoDosDadosCalculados(servicos, antesDeAvancarAsRevisoes);
            servicos.ConfigureWolverine(static opcoes =>
            {
                opcoes.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic;
                opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroCodecsEnvelope>();
                opcoes.CodeGeneration.AlwaysUseServiceLocationFor<ILeitorDoUltimoCalculoDaClassificacao>();
            });
        }));

    private static void TrocarLeitorDoUltimoCalculo(IServiceCollection servicos, Func<Guid, Task> antesDeGravar) =>
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<ILeitorDoUltimoCalculoDaClassificacao>(provedor =>
            new LeitorQueAvisa(new LeitorDoUltimoCalculoDaClassificacao(provedor.GetRequiredService<UniPlusDbContext>()), antesDeGravar)));

    private static void TrocarGravacaoDosDadosCalculados(IServiceCollection servicos, Func<Task> antesDeAvancar) =>
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IGravacaoDosDadosCalculados>(
            escopo => new GravacaoQueAvisa(ActivatorUtilities.CreateInstance<GravacaoDosDadosCalculados>(escopo), antesDeAvancar)));

    // Sem isto, o que o teste grava entraria na transação do pedido e seria desfeito com ela.
    private static Task ForaDoPedido(Func<Task> acao)
    {
        using (ExecutionContext.SuppressFlow()) return Task.Run(acao);
    }

    // Lê como o leitor real e avisa em seguida. O cálculo o lê entre a leitura das inscrições e a gravação; a publicação também o lê.
    private sealed class LeitorQueAvisa(ILeitorDoUltimoCalculoDaClassificacao leitor, Func<Guid, Task> antesDeGravar)
        : ILeitorDoUltimoCalculoDaClassificacao
    {
        public async Task<UltimoCalculoDaClassificacao?> LerAsync(OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default)
        {
            UltimoCalculoDaClassificacao? ultimo = await leitor.LerAsync(item, cancellationToken);
            await ForaDoPedido(() => antesDeGravar(item.ProcessoSeletivoId));
            return ultimo;
        }
    }

    private sealed class GravacaoQueAvisa(IGravacaoDosDadosCalculados gravacao, Func<Task> antesDeAvancar) : IGravacaoDosDadosCalculados
    {
        public Task<IReadOnlyDictionary<Guid, int>> PrepararAsync(
            IReadOnlyList<DadoCalculadoAGravar> calculados, DateTimeOffset instante, CancellationToken cancellationToken = default) =>
            gravacao.PrepararAsync(calculados, instante, cancellationToken);

        public async Task<bool> TentarAvancarRevisoesAsync(IReadOnlyDictionary<Guid, int> revisoesLidas, CancellationToken cancellationToken = default)
        {
            await ForaDoPedido(antesDeAvancar);
            return await gravacao.TentarAvancarRevisoesAsync(revisoesLidas, cancellationToken);
        }
    }

    private sealed class CodecComCalculo(bool umaOpcao) : IRegistroCodecsEnvelope
    {
        private readonly EnvelopeCodec _publicado = new();

        public bool LeAVersao(string schemaVersion) => _publicado.LeAVersao(schemaVersion);

        public Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao)
        {
            Result<EnvelopeReidratado> lido = _publicado.Reidratar(versao);
            return lido.Value is { } registro
                ? Result<EnvelopeReidratado>.Success(new(ComCalculo(registro.Configuracao), registro.Dados,
                    registro.HashDocumento, registro.FusoHorario, registro.Retificacao, registro.Conformidade, ComOTipoDoResultado(registro.DadosDeCatalogo)))
                : lido;
        }

        // Sem o tipo do ato congelado, o resultado acrescentado ao cronograma não poderia ser publicado.
        private static DadosDeCatalogoDaConfiguracaoPublicada ComOTipoDoResultado(DadosDeCatalogoDaConfiguracaoPublicada dados) => dados with
        {
            TiposDeAtoCongelados = new Dictionary<string, TipoDeAtoCongelado>(
                dados.TiposDeAtoCongelados ?? new Dictionary<string, TipoDeAtoCongelado>(), StringComparer.Ordinal)
            {
                [Resultado.AtoCodigo] = new(Resultado.AtoCodigo, "Resultado da classificação", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false),
            },
        };

        private ConfiguracaoPublicada ComCalculo(ConfiguracaoPublicada publicada)
        {
            ConfiguracaoPublicada comCalculo = ConfiguracaoComCalculoDeTeste.De(publicada, FaseDoResultado);
            return umaOpcao ? ConfiguracaoComCalculoDeTeste.ComUmaOpcao(comCalculo) : comCalculo;
        }
    }
}
