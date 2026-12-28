namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo com a etapa de nota do ENEM e a edição 2025 declarada, publicado e divulgado pela
/// API de verdade: o escopo do envio e da importação é o da versão divulgada, então só um certame
/// que passou pela publicação o exercita.
/// </summary>
internal static partial class ProcessoDoEnemPublicadoDeTeste
{
    public const string Edicao = "2025";
    private const string EdicaoDaRegraDeHomologacao = "2026";

    /// <summary>A pessoa que as requisições sem conta própria autenticam: presidente da banca que consulta o INEP no processo semeado.</summary>
    public static PessoaDaBanca PresidenteDeTeste { get; } = new(TestAuthHandler.DefaultIssuer, "test-user-id");

    private static readonly PessoaDaBanca AutoraDaPortaria = new(TestAuthHandler.DefaultIssuer, "autora-da-portaria");

    /// <summary>
    /// O processo publicado: a etapa de nota do ENEM e as duas ofertas do edital, uma no grupo
    /// Tecnológica e outra no grupo Humanística I, que as inscrições de teste concorrem como 1ª e 2ª opção.
    /// </summary>
    public sealed record Publicado(Guid ProcessoId, Guid EtapaDoEnemId, Guid OfertaTecnologicaId, Guid OfertaHumanisticaId);

    /// <summary>
    /// O processo publicado e divulgado, com a pessoa de teste na presidência da banca que consulta o INEP, como as requisições
    /// sem conta própria autenticam.
    /// </summary>
    /// <param name="fimDasInscricoes">O fim das inscrições; sem ele, o período já terminou.</param>
    public static async Task<Publicado> SemearEPublicarAsync(CascadingFixture fixture, DateTimeOffset? fimDasInscricoes = null, bool importacaoDoInepJaEncerrada = false, bool comEliminacao = false, bool eliminacaoPorNota = false, Guid? unidadeDona = null, bool desempataPorIdoso = false)
    {
        Publicado publicado = await SemearEPublicarSemDesignacaoAsync(fixture, fimDasInscricoes, importacaoDoInepJaEncerrada, comEliminacao, eliminacaoPorNota, unidadeDona, desempataPorIdoso);
        await DesignarAsync(fixture, publicado.ProcessoId, PresidenteDeTeste, FuncaoNaBanca.Presidencia);
        return publicado;
    }

    /// <summary>
    /// O processo publicado e divulgado, com a pessoa de teste na presidência da banca até o instante dado: o teste que move o
    /// relógio para depois do mês que a designação padrão cobre precisa que a presidência ainda valha no instante que ele escolhe.
    /// </summary>
    /// <param name="fimDasInscricoes">O fim das inscrições.</param>
    /// <param name="presidenciaAte">O último instante em que a presidência vale.</param>
    public static async Task<Publicado> SemearEPublicarComPresidenciaAteAsync(
        CascadingFixture fixture, DateTimeOffset fimDasInscricoes, DateTimeOffset presidenciaAte)
    {
        Publicado publicado = await SemearEPublicarSemDesignacaoAsync(fixture, fimDasInscricoes);
        await DesignarAsync(fixture, publicado.ProcessoId, PresidenteDeTeste, FuncaoNaBanca.Presidencia, ate: presidenciaAte);
        return publicado;
    }

    /// <summary>
    /// O processo publicado e divulgado, sem nenhuma designação à banca: a banca admite uma só presidência e um só vice vigentes
    /// ao mesmo tempo, então o teste que escolhe quem preside parte de um processo em que a presidência está livre.
    /// </summary>
    /// <param name="fimDasInscricoes">O fim das inscrições; sem ele, o período já terminou.</param>
    public static async Task<Publicado> SemearEPublicarSemDesignacaoAsync(CascadingFixture fixture, DateTimeOffset? fimDasInscricoes = null, bool importacaoDoInepJaEncerrada = false, bool comEliminacao = false, bool eliminacaoPorNota = false, Guid? unidadeDona = null, bool desempataPorIdoso = false)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);

        (Publicado publicado, Guid documentoId) = await SemearProcessoAsync(fixture, fimDasInscricoes, importacaoDoInepJaEncerrada, comEliminacao, eliminacaoPorNota, unidadeDona, desempataPorIdoso);

        await DivulgarAsync(fixture, publicado.ProcessoId, documentoId);
        return publicado;
    }

    private static async Task DivulgarAsync(CascadingFixture fixture, Guid processoId, Guid documentoId)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        await PublicarEConferirAsync(client, processoId, documentoId);

        await AguardarRegistroAsync(fixture, processoId);

        await AguardarDivulgacaoComDocumentosCopiadosAsync(client, processoId);
    }

    /// <summary>
    /// Designa a pessoa, por portaria, à banca que consulta o INEP no processo publicado: a que a versão vigente resolve para a
    /// edição do teste. Vale a partir de ontem e, sem fim dado, por um mês.
    /// </summary>
    public static async Task<DesignacaoNaBanca> DesignarAsync(
        CascadingFixture fixture, Guid processoId, PessoaDaBanca pessoa, FuncaoNaBanca funcao,
        TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular, DateTimeOffset? de = null, DateTimeOffset? ate = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(pessoa);

        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        AtoAutorizadoDaBanca ato = await AtoDaBancaAsync(scope.ServiceProvider, processoId);
        return await DesignarAsync(fixture, (processoId, ato), pessoa, funcao, titularidade, de, ate);
    }

    public static async Task<DesignacaoNaBanca> DesignarAsync(
        CascadingFixture fixture, (Guid ProcessoId, AtoAutorizadoDaBanca Ato) contexto, PessoaDaBanca pessoa, FuncaoNaBanca funcao,
        TitularidadeNaBanca titularidade = TitularidadeNaBanca.Titular, DateTimeOffset? de = null, DateTimeOffset? ate = null)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid portaria = await PortariaComAPessoaAsync(db, contexto, pessoa);
        DesignacaoNaBanca designacao = Designada(contexto.Ato, portaria, (pessoa, funcao, titularidade), de, ate);
        db.Set<DesignacaoNaBanca>().Add(designacao);
        await db.SaveChangesAsync();
        return designacao;
    }

    private static async Task<Guid> PortariaComAPessoaAsync(
        UniPlusDbContext db, (Guid ProcessoId, AtoAutorizadoDaBanca Ato) contexto, PessoaDaBanca pessoa)
    {
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            db, contexto.ProcessoId, Guid.CreateVersion7().ToString("N"), contexto.Ato.Vinculos.BancaId);
        await PortariasNoBancoDeTeste.IncluirAsync(db, portaria.Id, pessoa);
        return portaria.Id;
    }

    private static DesignacaoNaBanca Designada(
        AtoAutorizadoDaBanca ato, Guid portariaId, (PessoaDaBanca Pessoa, FuncaoNaBanca Funcao, TitularidadeNaBanca Titularidade) quem,
        DateTimeOffset? de, DateTimeOffset? ate)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(
            ato.Vinculos.BancaId, quem.Pessoa, quem.Titularidade, quem.Funcao, de ?? agora.AddDays(-1), ate ?? agora.AddDays(30));
        designacao.Designar(portariaId, ato.VersaoConfiguracaoId, AutoraDaPortaria, agora.AddDays(-2));
        return designacao;
    }

    /// <summary>O ato da banca que a API resolve para o processo e a etapa do ENEM: o mesmo que o filtro da rota autoriza.</summary>
    public static async Task<AtoAutorizadoDaBanca> AtoDaBancaAsync(IServiceProvider servicos, Guid processoId)
    {
        UniPlusDbContext db = servicos.GetRequiredService<UniPlusDbContext>();
        Guid etapaId = await db.Set<EtapaProcesso>().AsNoTracking().Where(e => e.ProcessoSeletivoId == processoId).Select(e => e.Id).SingleAsync();
        AtoAutorizadoDaBanca? ato = await servicos.GetRequiredService<ResolvedorDoAtoDaBancaDoInep>()
            .ResolverAsync(processoId, etapaId, CancellationToken.None);
        ato.Should().NotBeNull("o processo publicado declara a banca de importação das notas do ENEM na etapa do ENEM");
        return ato!;
    }

    private static async Task PublicarEConferirAsync(HttpClient client, Guid processoId, Guid documentoId)
    {
        using (HttpResponseMessage publicacao = await PublicarAsync(client, processoId, documentoId))
        {
            publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
        }

    }

    private static async Task<(Publicado Publicado, Guid DocumentoId)> SemearProcessoAsync(CascadingFixture fixture, DateTimeOffset? fimDasInscricoes, bool importacaoDoInepJaEncerrada, bool comEliminacao, bool eliminacaoPorNota, Guid? unidadeDona, bool desempataPorIdoso)
    {
        Guid etapaDoEnem = Guid.Empty;
        Guid ofertaTecnologica = Guid.CreateVersion7();
        Guid ofertaHumanistica = Guid.CreateVersion7();
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Dictionary<string, ReferenciaRegra> regras = await RegrasAsync(db);
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, OpcoesComNotaDoEnemDaBanca(p => etapaDoEnem = ConfigurarEnem(p, DistribuicaoDasDuasOfertas(ofertaTecnologica, ofertaHumanistica, regras), regras, comEliminacao, eliminacaoPorNota, desempataPorIdoso)) with { FimDasInscricoes = fimDasInscricoes, ImportacaoDoInepJaEncerrada = importacaoDoInepJaEncerrada, UnidadeAdministradoraOrigemId = unidadeDona ?? UnidadesDeTeste.Ceps.OrigemId });
        return (new Publicado(processo.Id, etapaDoEnem, ofertaTecnologica, ofertaHumanistica), documento.Id);
    }

    // A banca da importação e a confirmação do INEP, com o período das inscrições já terminado, na unidade que faz o processo.
    private static OpcoesDoProcessoSeletivoPublicavel OpcoesComNotaDoEnemDaBanca(Action<ProcessoSeletivo> complementar) => new()
    {
        Nome = $"PS Medicina notas do ENEM {Guid.CreateVersion7()}",
        Complementar = complementar,
        ComBancaDeImportacaoDasNotas = true,
        ComConfirmacaoDoInep = true,
        EdicaoDoExameDaRegraDeHomologacao = int.Parse(Edicao, CultureInfo.InvariantCulture),
        UnidadeAdministradoraOrigemId = UnidadesDeTeste.Ceps.OrigemId,
    };

    /// <summary>
    /// As opções dadas, com a etapa de nota do ENEM, a classificação pelos pesos por área, as edições do ENEM declaradas e a regra de
    /// homologação que confirma o retorno do INEP: o processo em que essa confirmação vale. A oferta é uma só, do grupo Saúde e Biológicas.
    /// </summary>
    internal static async Task<OpcoesDoProcessoSeletivoPublicavel> ComNotaDoEnemAsync(UniPlusDbContext db, OpcoesDoProcessoSeletivoPublicavel opcoes)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(opcoes);
        Dictionary<string, ReferenciaRegra> regras = await RegrasAsync(db);
        ConfiguracaoDistribuicaoVagas[] distribuicao = [DistribuicaoDaOferta(Guid.CreateVersion7(), ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas"), OfertaCursoDeTeste.Medicina, regras)];

        return opcoes with { Complementar = processo => ConfigurarEnem(processo, distribuicao, regras), ComConfirmacaoDoInep = true };
    }

    private static Task<Dictionary<string, ReferenciaRegra>> RegrasAsync(UniPlusDbContext db) =>
        db.RolDeRegras.Where(r => r.Versao == "v1").ToDictionaryAsync(r => r.Codigo, r => r.Referencia());

    private static async Task AguardarRegistroAsync(CascadingFixture fixture, Guid processoId)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid atoId = await db.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId)
            .Select(v => v.AtoCriadorId)
            .SingleAsync();
        await AtoNoRegistroCentral.LerAsync(fixture.Factory, atoId);
    }

    private static Guid ConfigurarEnem(ProcessoSeletivo processo, ConfiguracaoDistribuicaoVagas[] distribuicao, Dictionary<string, ReferenciaRegra> regras, bool comEliminacao = false, bool eliminacaoPorNota = false, bool desempataPorIdoso = false)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(Nome: "Nota do ENEM", Carater: CaraterEtapa.Classificatoria, TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, Ordem: 1, FaseCodigo: "IMPORTACAO_NOTAS_INEP"),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: 1m, NotaMinima: null, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        DefinirEtapaDoEnem(processo, etapa, regras, comEliminacao, eliminacaoPorNota);

        Exigir(processo.DefinirDistribuicaoVagas(distribuicao, DadosDeModalidadeDeTeste.DoCatalogo));
        Cenarios.PublicoDasEtapasDeTeste.Declarar(processo, etapa);
        Cenarios.PublicoDasEtapasDeTeste.DeclararBancas(processo);

        DefinirDadosDoEnem(processo);
        if (desempataPorIdoso) DefinirDesempatePorIdoso(processo, regras);

        return etapa.Id;
    }

    // O desempate cita a faixa etária: a publicação congela a data de referência dela, que o processo precisa declarar.
    private static void DefinirDesempatePorIdoso(ProcessoSeletivo processo, Dictionary<string, ReferenciaRegra> regras)
    {
        Exigir(processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.FimInscricao, null, null).Value!));
        Exigir(processo.DefinirCriteriosDesempate(
            [CriterioDesempate.Criar(1, regras[RegraDeDesempate.Idoso.Codigo()], new ParametrosDesempateIdoso(60)).Value!]));
    }

    private static void DefinirEtapaDoEnem(ProcessoSeletivo processo, EtapaProcesso etapa, Dictionary<string, ReferenciaRegra> regras, bool comEliminacao, bool eliminacaoPorNota)
    {
        DefinirClassificacao(processo, regras, comEliminacao && !eliminacaoPorNota, false, etapa.Id);
        Exigir(processo.DefinirEtapas([etapa], new([])));
        if (eliminacaoPorNota)
        {
            DefinirClassificacao(processo, regras, comEliminacao, true, etapa.Id);
        }
    }

    private static ConfiguracaoDistribuicaoVagas[] DistribuicaoDasDuasOfertas(Guid ofertaTecnologica, Guid ofertaHumanistica, Dictionary<string, ReferenciaRegra> regras) =>
    [
        DistribuicaoDaOferta(ofertaTecnologica, ("TECNOLOGICA", "Tecnológica"), OfertaCursoDeTeste.Medicina, regras),
        DistribuicaoDaOferta(ofertaHumanistica, ("HUMANISTICA_I", "Humanística I"), OfertaCursoDeTeste.Pedagogia, regras),
    ];

    private static void DefinirDadosDoEnem(ProcessoSeletivo processo)
    {
        // A regra de homologação do processo conforme confirma a edição 2026 do INEP, que o processo precisa declarar.
        Exigir(processo.DefinirOpcoesDoDado(
            Regras.Services.EdicoesDoEnem.Dado,
            [.. new[] { Edicao, EdicaoDaRegraDeHomologacao }.Select(static (edicao, ordem) =>
                new OpcaoNoDocumento(ordem, edicao, edicao))], null, 2, new(true, true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao));

        Exigir(processo.DefinirItens(ItensDoEnem()));
    }

    private static DadoColetado[] ItensDoEnem()
    {
        DadoColetado[] basicos = [.. FormularioDeTeste.DadosBasicos()];
        return [.. basicos, FormularioDeTeste.CampoDaEdicaoDoEnem(basicos.Max(static f => f.Ordem) + 1)];
    }

    private static void DefinirClassificacao(ProcessoSeletivo processo, Dictionary<string, ReferenciaRegra> regras, bool comEliminacao, bool eliminacaoPorNota, Guid etapaId)
    {
        Exigir(processo.DefinirClassificacao(
            ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
            {
                RegraCalculo = regras[RegraDeCalculoDaNota.MediaPonderada.Codigo()],
                RegraArredondamento = regras[RegraDeArredondamentoDaNota.Truncar.Codigo()],
                CasasArredondamento = 2,
                RegraOrdemAlocacao = regras[RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()],
                BaseadoEmEnem = true,
                ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
                QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
                EscalaNotaFinal = 100m,
                RegrasEliminacao = comEliminacao ? [CriarEliminacao(regras, eliminacaoPorNota, etapaId)] : [],
            }).Value!));

    }

    private static RegraEliminacao CriarEliminacao(Dictionary<string, ReferenciaRegra> regras, bool porNota, Guid etapaId)
    {
        ParametrosRegraEliminacao parametros = porNota ? new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapaId, 50) : new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400);
        return RegraEliminacao.Criar(regras[parametros.RegraCorrespondente().Codigo()], parametros).Value!;
    }

    private static ConfiguracaoDistribuicaoVagas DistribuicaoDaOferta(Guid ofertaCursoOrigemId, (string? Codigo, string? Rotulo) grupoAreaEnem, CopiaDaOfertaDeCurso ofertaCurso, Dictionary<string, ReferenciaRegra> regras)
    {
        ModalidadeSelecionada modalidade = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Descricao = "Ampla concorrência", RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;

        return ConfiguracaoDistribuicaoVagas.Criar(ofertaCursoOrigemId,
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = Copiar(regras[RegraDeDistribuicaoDeVagas.Institucional.Codigo()]), Modalidades = [modalidade] },
            new DadosDaOfertaNoCadastro { GrupoAreaEnem = grupoAreaEnem, OfertaCurso = ofertaCurso }).Value!;
    }

    private static ReferenciaRegra Copiar(ReferenciaRegra regra) => ReferenciaRegra.De(regra.Codigo, regra.Versao, regra.Hash);

    private static void Exigir(Result resultado) => resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);

    private static async Task<HttpResponseMessage> PublicarAsync(HttpClient client, Guid processoId, Guid documentoEditalId)
    {
        using HttpRequestMessage request = new(
            HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processoId}/publicacao", UriKind.Relative))
        {
            Content = JsonContent.Create(CorpoDaPublicacao(documentoEditalId)),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await client.SendAsync(request);
    }

    private static object CorpoDaPublicacao(Guid documentoEditalId)
    {
        return new
        {
            numero = "001/2027",
            documentoEditalId,
            ato = new
            {
                orgao = "CEPS",
                serie = "EDITAL",
                ano = 2027,
                dataDoAto = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                assinante = "Diretor do CEPS",
                tipoAtoCodigo = DadosDoAtoDeTeste.TipoAbertura,
            },
        };
    }

    /// <summary>
    /// Espera a divulgação com o endereço do edital. A cópia dos documentos ao acervo termina depois da publicação e grava o
    /// endereço na divulgação: o teste que retificasse antes disso disputaria a mesma linha com ela.
    /// </summary>
    private static async Task AguardarDivulgacaoComDocumentosCopiadosAsync(HttpClient client, Guid processoId)
    {
        DateTimeOffset limite = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);
        while (!await TemEnderecoDoEditalAsync(client, processoId))
        {
            DateTimeOffset.UtcNow.Should().BeBefore(limite, "a cópia dos documentos ao acervo público não terminou depois da publicação");
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }
    }

    private static async Task<bool> TemEnderecoDoEditalAsync(HttpClient client, Guid processoId)
    {
        using HttpResponseMessage resposta = await client.GetAsync(
            new Uri($"/api/selecao/certames/{processoId}", UriKind.Relative), CancellationToken.None);
        if (resposta.StatusCode != HttpStatusCode.OK)
        {
            return false;
        }

        using JsonDocument certame = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return certame.RootElement.GetProperty("documentoEdital").GetProperty("urlDownload").ValueKind == JsonValueKind.String;
    }
}
