namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// O processo publicado com as bancas de entrevista e de heteroidentificação na mesma etapa, na unidade da fase, e a composição já
/// começada antes de a versão seguinte declarar a unidade que cuida das bancas da etapa.
/// </summary>
internal sealed class ProcessoComUnidadeDasBancas : IAsyncDisposable
{
    private readonly CenarioDeDesignacaoParaAutorizacao _cenario;

    private ProcessoComUnidadeDasBancas(CenarioDeDesignacaoParaAutorizacao cenario) => _cenario = cenario;

    internal Guid ProcessoId => _cenario.ProcessoId;

    internal UniPlusDbContext Contexto => _cenario.Contexto;

    internal VinculosDaBanca BancaDaFase => _cenario.Banca;

    internal VinculosDaBanca Entrevista { get; private set; } = null!;

    internal VinculosDaBanca Heteroidentificacao { get; private set; } = null!;

    internal DesignacaoNaBanca Presidencia { get; private set; } = null!;

    internal DesignacaoNaBanca VicePresidencia { get; private set; } = null!;

    internal DesignacaoNaBanca EmMontagem { get; private set; } = null!;

    internal static async Task<ProcessoComUnidadeDasBancas> CriarAsync(CascadingFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ProcessoComUnidadeDasBancas processo = new(await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650, comSegundaBancaDeEtapa: true));
        await processo.ComporAsync();

        return processo;
    }

    /// <summary>A versão seguinte do processo entra em vigor com a unidade declarada na etapa; o resto da configuração é o mesmo.</summary>
    internal Task DeclararUnidadeDasBancasAsync(UnidadeResponsavelSnapshot unidade) =>
        DeclararUnidadeDasBancasAsync(Contexto, ProcessoId, unidade);

    internal static async Task DeclararUnidadeDasBancasAsync(UniPlusDbContext contexto, Guid processoId, UnidadeResponsavelSnapshot unidade)
    {
        VersaoConfiguracao anterior = await contexto.VersoesConfiguracao
            .Where(v => v.ProcessoSeletivoId == processoId).OrderByDescending(v => v.NumeroVersao).FirstAsync();
        VersaoConfiguracao seguinte = SucederComAUnidade(anterior, unidade);
        Result<EnvelopeReidratado> lida = new EnvelopeCodec().Reidratar(seguinte);
        lida.IsSuccess.Should().BeTrue("a versão seguinte precisa ser legível: {0}", lida.Error?.Message);
        contexto.VersoesConfiguracao.Add(seguinte);
        await contexto.SaveChangesAsync();
    }

    private static VersaoConfiguracao SucederComAUnidade(VersaoConfiguracao anterior, UnidadeResponsavelSnapshot unidade)
    {
        JsonObject configuracao = JsonNode.Parse(anterior.ConfiguracaoCongeladaCanonica)!.AsObject();
        configuracao["etapas"]![0]!["unidadeDasBancas"] = new JsonObject
        {
            ["origemId"] = unidade.OrigemId,
            ["codigo"] = unidade.Codigo,
            ["sigla"] = unidade.Sigla,
            ["nome"] = unidade.Nome,
        };
        configuracao["retificacao"] = SerializacaoDaRetificacao.Serializar(new RetificacaoDoEdital(anterior.AtoCriadorId, "Unidade das bancas declarada", []));
        byte[] bytes = PerfilCanonicoV1.Instancia.Serializar(ContextoDosRotulos.SemContexto(configuracao).AsObject());
        DocumentoCongelado documento = new(bytes, anterior.SchemaVersion, anterior.AlgoritmoHash, anterior.AtoCriadorHash);

        return VersaoConfiguracao.Suceder(anterior, documento, Guid.CreateVersion7(), "integration-test-user", DateTimeOffset.UtcNow);
    }

    /// <summary>Uma substituição em curso na banca de heteroidentificação, da presidência pela vice-presidência.</summary>
    internal async Task<Guid> RegistrarSubstituicaoEmCursoAsync()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        SubstituicaoNaBanca substituicao = SubstituicaoNaBanca.Criar(Heteroidentificacao.BancaId, Presidencia.Id, VicePresidencia.Id,
            PeriodoDaSubstituicao.Criar(agora.AddHours(-1), agora.AddHours(1)), CenarioDeDesignacaoParaAutorizacao.Presidente,
            TextoSensivelCifrado.Reidratar([1, 2, 3]), agora.AddHours(-2));
        Contexto.Add(substituicao);
        await Contexto.SaveChangesAsync();

        return substituicao.Id;
    }

    /// <summary>Uma pessoa da portaria do processo, com o termo verificado; sem informar a conta, é uma pessoa nova.</summary>
    internal async Task<Guid> NovaPessoaNaPortariaAsync(PessoaDaBanca? pessoa = null) =>
        (await _cenario.IncluirNaPortariaAsync(pessoa ?? NovaPessoa())).Id;

    internal Task<DesignacaoNaBanca[]> DesignacoesAsync(VinculosDaBanca banca) => _cenario.DesignacoesDaBancaAsync(banca.BancaId);

    internal static UniPlusDbContext CriarContexto(string conexao)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(conexao).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;

        return new MonolitoDbContext(opcoes);
    }

    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    // A entrevista fica pronta para confirmar; a heteroidentificação já tem duas pessoas designadas e uma linha em montagem.
    private async Task ComporAsync()
    {
        Entrevista = await _cenario.BancaDaEtapaAsync();
        Heteroidentificacao = await _cenario.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao);
        await _cenario.IncluirEmMontagemAsync(Entrevista, NovaPessoa(), FuncaoNaBanca.Presidencia);
        Presidencia = await _cenario.DesignarAsync(Heteroidentificacao, NovaPessoa(), FuncaoNaBanca.Presidencia);
        VicePresidencia = await _cenario.DesignarAsync(Heteroidentificacao, NovaPessoa(), FuncaoNaBanca.VicePresidencia);
        EmMontagem = await _cenario.IncluirEmMontagemAsync(Heteroidentificacao, NovaPessoa(), FuncaoNaBanca.Integrante);
    }

    private static PessoaDaBanca NovaPessoa() => new("emissor", Guid.NewGuid().ToString());
}
