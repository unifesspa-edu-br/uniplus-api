namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using JasperFx.CodeGeneration;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

/// <summary>
/// A API sobre o banco da fixture, em que só a configuração lida do processo publicado muda: ganha a fase do resultado preliminar da
/// classificação, e a retificação passa a declarar o ciclo novo desse resultado.
/// </summary>
internal static class HostComResultadoDaClassificacaoDeTeste
{
    internal static readonly ProdutoDaFase Resultado = ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);

    private static readonly FaseCronograma Fase = FaseCronograma.Reidratar(ChaveLocal.Criar("resultado").Value!, Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO", OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(99, DateTimeOffset.UtcNow.AddDays(30), DateTimeOffset.UtcNow.AddDays(31), UnidadesDeTeste.Cga),
        new PublicacoesDaFase([Resultado], null, ["CLASSIFICACAO"], null), [], null);

    internal static IdentidadeDoItemDoEdital Item => IdentidadeDoItemDoEdital.Dos([Fase], [])[Resultado.Id];

    // O código que o Wolverine compila antes, com o Host, já cria os serviços originais: aqui ele é gerado de novo, com os trocados.
    internal static WebApplicationFactory<HostAssemblyMarker> Criar(CascadingFixture fixture) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IRegistroCodecsEnvelope>(static _ => new CodecComResultado()));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IUnidadeDaFaseNaVersaoVigente>(
                static escopo => new UnidadesComADoResultado(ActivatorUtilities.CreateInstance<UnidadeDaFaseNaVersaoVigente>(escopo))));
            servicos.ConfigureWolverine(static opcoes =>
            {
                opcoes.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic;
                opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroCodecsEnvelope>();
            });
        }));

    // A unidade da fase é lida do texto gravado da versão, que não tem a fase acrescentada aqui: sem isto, ninguém poderia publicar o resultado.
    private sealed class UnidadesComADoResultado(IUnidadeDaFaseNaVersaoVigente gravadas) : IUnidadeDaFaseNaVersaoVigente
    {
        public Task<UnidadeDaFase?> DoItemPrevistoAsync(Guid processoId, Guid itemPrevistoId, CancellationToken cancellationToken = default) =>
            itemPrevistoId == Resultado.Id
                ? Task.FromResult<UnidadeDaFase?>(new(Fase.Id, UnidadesDeTeste.Cga.OrigemId))
                : gravadas.DoItemPrevistoAsync(processoId, itemPrevistoId, cancellationToken);

        public Task<UnidadeDaFase?> DaFaseAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken = default) =>
            gravadas.DaFaseAsync(processoId, faseId, cancellationToken);

        public Task<UnidadeDaFase?> DaEtapaAsync(Guid processoId, Guid etapaId, CancellationToken cancellationToken = default) =>
            gravadas.DaEtapaAsync(processoId, etapaId, cancellationToken);

        public Task<IReadOnlyList<FaseDaVersaoPublicada>> DoProcessoAsync(Guid processoId, CancellationToken cancellationToken = default) =>
            gravadas.DoProcessoAsync(processoId, cancellationToken);
    }

    private sealed class CodecComResultado : IRegistroCodecsEnvelope
    {
        private readonly EnvelopeCodec _publicado = new();

        public bool LeAVersao(string schemaVersion) => _publicado.LeAVersao(schemaVersion);

        public Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao)
        {
            Result<EnvelopeReidratado> lido = _publicado.Reidratar(versao);
            return lido.Value is { } registro
                ? Result<EnvelopeReidratado>.Success(new(ComOResultado(registro.Configuracao), registro.Dados, registro.HashDocumento,
                    registro.FusoHorario, ComOCicloNovo(registro.Retificacao), registro.Conformidade, ComOTipoDoResultado(registro.DadosDeCatalogo)))
                : lido;
        }

        // A retificação de teste não declara ciclo novo; a que existir passa a declarar o do resultado acrescentado.
        private static RetificacaoDoEdital? ComOCicloNovo(RetificacaoDoEdital? retificacao) =>
            retificacao is null ? null : retificacao with { CiclosNovos = [Item] };

        private static ConfiguracaoPublicada ComOResultado(ConfiguracaoPublicada publicada) => new(
            new CronogramaDeclarado(publicada.Cronograma.Localidade, publicada.Cronograma.AlgoritmoContagemPrazo,
                [.. publicada.Cronograma.CronogramaFases, Fase]),
            publicada.Avaliacao, publicada.Vagas, publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel);

        // Sem o tipo do ato congelado, o resultado acrescentado ao cronograma não poderia ser publicado.
        private static DadosDeCatalogoDaConfiguracaoPublicada ComOTipoDoResultado(DadosDeCatalogoDaConfiguracaoPublicada dados) => dados with
        {
            TiposDeAtoCongelados = new Dictionary<string, TipoDeAtoCongelado>(
                dados.TiposDeAtoCongelados ?? new Dictionary<string, TipoDeAtoCongelado>(), StringComparer.Ordinal)
            {
                [Resultado.AtoCodigo] = new(Resultado.AtoCodigo, "Resultado da classificação", UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false),
            },
        };
    }
}
