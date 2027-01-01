namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net.Http.Headers;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
// Só o nome da classe: importar o namespace deixa ambíguo o Codigo das permissões.
using CodigoDeContrato = Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions;

/// <summary>
/// Um processo publicado cuja fase, organizada em chamadas, tem duas bancas de análise documental que fazem a mesma análise e a banca
/// de recursos, que não recebe convocados. O teste pode pedir mais bancas de análise documental.
/// </summary>
internal sealed class CenarioDasFormasDeEncaminhamento(CascadingFixture fixture, HttpClient cliente)
{
    internal const string NomeDeQuemDefine = "Rebeca de Teste";
    private const string SegundaDeRecursos = "recursos_2";

    internal Guid ProcessoId { get; private set; }

    internal Guid FaseId { get; private set; }

    internal Guid PrimeiraDocumental { get; private set; }

    internal Guid SegundaDocumental { get; private set; }

    internal Guid BancaDeRecursos { get; private set; }

    /// <summary>A segunda banca só de recurso; nula quando o cenário declara uma só.</summary>
    internal Guid? OutraBancaDeRecursos { get; private set; }

    /// <summary>A única banca da pré-análise, que confere e pede reenvio sem decidir.</summary>
    internal Guid PreAnalise { get; private set; }

    /// <summary>A etapa da fase e a banca de heteroidentificação dela, quando o cenário as declara.</summary>
    internal (Guid EtapaId, Guid BancaId) DaEtapa { get; private set; }

    private static void ImpedirQuemAvaliou(ProcessoSeletivo processo) => processo.CronogramaFases.Single().BancasRequeridas
        .First(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos).DeclararImpedimentoDeQuemAvaliou(true);

    internal static async Task<CenarioDasFormasDeEncaminhamento> CriarAsync(CascadingFixture fixture, HttpClient cliente, bool comBancaNaEtapa = false, int documentais = 2,
        bool duasBancasDeRecurso = false, Action<BancaDaEtapa>? declararNaBancaDaEtapa = null, bool impedeQuemAvaliou = false)
    {
        CenarioDasFormasDeEncaminhamento cenario = new(fixture, cliente);
        ProcessoSeletivo processo = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme(
            $"Modo de distribuição {Guid.CreateVersion7()}", fase: FaseEmChamadas(documentais, bancasDeRecurso: duasBancasDeRecurso ? 2 : 1));
        if (impedeQuemAvaliou) { ImpedirQuemAvaliou(processo); }
        if (comBancaNaEtapa)
        {
            cenario.DaEtapa = DeclararBancaNaEtapa(processo, declararNaBancaDaEtapa);
        }

        ProcessoSeletivoPublicacaoSeeder.Resultado publicado = await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(cenario.CriarContexto, processo);
        IReadOnlyCollection<BancaRequerida> bancas = processo.CronogramaFases.Single().BancasRequeridas;
        (cenario.ProcessoId, cenario.FaseId) = (publicado.ProcessoId, processo.CronogramaFases.Single().Id);
        cenario.PrimeiraDocumental = bancas.Single(static banca => banca.Chave.Valor == "documental_1").Id;
        cenario.SegundaDocumental = bancas.Single(static banca => banca.Chave.Valor == "documental_2").Id;
        cenario.PreAnalise = bancas.Single(static banca => banca.Chave.Valor == "pre_analise").Id;
        cenario.BancaDeRecursos = bancas.First(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos).Id;
        cenario.OutraBancaDeRecursos = bancas.SingleOrDefault(static banca => banca.Chave.Valor == SegundaDeRecursos)?.Id;
        return cenario;
    }

    internal string RotaDaLista => $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{FaseId}/analises-com-bancas";

    internal string RotaDasAnalisesDoProcesso => $"/api/selecao/processos-seletivos/{ProcessoId}/analises-com-bancas";

    internal string RotaDaFormaDaEtapa =>
        $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{FaseId}/etapas/{DaEtapa.EtapaId}/bancas/{DaEtapa.BancaId}/forma-de-encaminhamento";

    internal string RotaDaForma(Guid banca) => $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{FaseId}/bancas/{banca}/forma-de-encaminhamento";

    /// <summary>Uma conta nova com as permissões dadas na unidade que conduz a fase.</summary>
    internal Task<string> ContaComAsync(params PermissaoSelecao[] permissoes) => ContaNaUnidadeAsync(UnidadesDeTeste.Ceps, permissoes);

    /// <summary>Uma conta nova com as permissões dadas só na unidade dada.</summary>
    internal async Task<string> ContaNaUnidadeAsync(UnidadeResponsavelSnapshot unidade, params PermissaoSelecao[] permissoes)
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [.. permissoes.Select(static permissao => permissao.Codigo)]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidade.OrigemId));
        return conta;
    }

    internal Task<HttpResponseMessage> ConsultarAsync(string rota, string conta) => EnviarAsync(HttpMethod.Get, rota, conta, static _ => { });

    internal async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, string conta, Action<HttpRequestMessage> completar)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.NameHeader, NomeDeQuemDefine);
        completar(pedido);
        return await cliente.SendAsync(pedido);
    }

    /// <summary>Grava a definição diretamente no banco, como se a unidade a tivesse feito antes.</summary>
    internal async Task DefinirNoBancoAsync(FormaDeEncaminhamento forma)
    {
        await using UniPlusDbContext contexto = CriarContexto();
        FormaEmVigor emVigor = (await ApoioDasFormasDeEncaminhamento.Repositorio(contexto, ApoioDoBloqueioDaBanca.EsperaMaxima)
            .ObterEmVigorAsync(ProcessoId, [PrimeiraDocumental], default))[PrimeiraDocumental];
        contexto.Add(DefinicaoDaFormaDeEncaminhamento.Registrar(
            ProcessoId, PrimeiraDocumental, emVigor, forma, ApoioDasFormasDeEncaminhamento.Autora, ApoioDasFormasDeEncaminhamento.Instante));
        await contexto.SaveChangesAsync();
    }

    /// <summary>Publica outra versão do edital, com as mesmas bancas.</summary>
    internal async Task RetificarAsync()
    {
        await using UniPlusDbContext contexto = CriarContexto();
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(contexto);
        ProcessoSeletivo processo = (await processos.ObterComConfiguracaoAsync(ProcessoId, default))!;
        VersaoConfiguracao atual = (await processos.ObterVersaoAtualAsync(ProcessoId, default))!;
        DocumentoAPublicar documento = CenarioDeRetificacaoPersistida.DocumentoConfirmado(ProcessoId);
        await contexto.DocumentosAPublicar.AddAsync(documento);
        await processos.AdicionarVersaoConfiguracaoAsync(CenarioDeVersaoVigentePersistida.Retificar(processo, atual, documento, TimeProvider.System), default);
        await contexto.SaveChangesAsync();
    }

    internal UniPlusDbContext CriarContexto() => new MonolitoDbContext(new DbContextOptionsBuilder<MonolitoDbContext>()
        .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
        .AddInterceptors(
            new SoftDeleteInterceptor(TimeProvider.System, userContext: null), new AuditableInterceptor(TimeProvider.System, userContext: null)).Options);

    private static (Guid EtapaId, Guid BancaId) DeclararBancaNaEtapa(ProcessoSeletivo processo, Action<BancaDaEtapa>? declarar)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao)]);
        declarar?.Invoke(etapa.Bancas.Single());
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
        return (etapa.Id, etapa.Bancas.Single().Id);
    }

    internal static FaseCronograma FaseEmChamadas(int documentais, int bancasDeRecurso) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NoEdital, agrupaEtapas: true,
            permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false).ComChamadas(true),
        new DecisoesDeCronogramaDaFase(
            1, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Ceps),
        PublicacoesComAnaliseDocumental(),
        [
            .. Enumerable.Range(1, documentais).Select(static numero => Documental($"documental_{numero}")),
            BancasDeTeste.DaFase(TipoDeBanca.PreAnaliseDocumental, ChaveLocal.Criar("pre_analise").Value!, PapelDaBanca.ConfereEPedeReenvio),
            BancasDeTeste.DaHomologacaoDasInscricoesDaFase(),
            .. BancasSoDeRecurso().Take(bancasDeRecurso),
        ]).Value!;

    private static BancaRequerida[] BancasSoDeRecurso() =>
    [
        BancasDeTeste.DeRecursosDaFase(),
        BancasDeTeste.DaFase(TipoDeBanca.AnaliseDeRecursos, ChaveLocal.Criar(SegundaDeRecursos).Value!, PapelDaBanca.JulgaAPrimeiraInstancia),
    ];

    // A fase com banca documental declara o tipo de decisão da análise e o procedimento de recurso dela; sem os dois, o processo
    // não é publicado.
    private static PublicacoesDaFase PublicacoesComAnaliseDocumental()
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(HomologacaoDasInscricoesDeTeste.ResultadoDaFase, PapelDaPublicacaoPrevista.Preliminar);
        RegraRecursoFase recurso = RegraRecursoFase.Criar(
            Referencia(CodigoDeContrato.Codigo(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto), 'd'),
            ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso },
            preliminar.Id,
            ProcedimentosDeRecurso.De([.. HomologacaoDasInscricoesDeTeste.ProcedimentosDaHomologacao().Itens,
                ProcedimentoDeRecursoDeclarado.De(
                    TipoMotivoDeDecisao.AnaliseDocumental, null, Referencia(CodigoDeContrato.Codigo(RegraDeProcedimentoDoRecurso.Conferencia), '8'))])).Value!;
        PublicacoesDaFase publicacoes = HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(informados: ([preliminar], recurso));
        return publicacoes with { TiposDeDecisao = [.. publicacoes.TiposDeDecisao ?? [], CodigoDeContrato.Codigo(TipoMotivoDeDecisao.AnaliseDocumental)] };
    }

    private static ReferenciaRegra Referencia(string codigo, char semente) => ReferenciaRegra.De(codigo, "v1", new string(semente, 64));

    private static BancaRequerida Documental(string chave) => BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar(chave).Value!);
}
