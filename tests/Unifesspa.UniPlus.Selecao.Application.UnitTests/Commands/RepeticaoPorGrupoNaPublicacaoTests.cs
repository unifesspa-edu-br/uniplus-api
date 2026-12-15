namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A exigência que repete por grupo é gravada enquanto o grupo é coletado até a fase dela; se o grupo passa a ser coletado só numa
/// fase posterior, a publicação e a retificação recusam no campo da repetição e o painel deixa o item pendente.
/// </summary>
public sealed class RepeticaoPorGrupoNaPublicacaoTests
{
    private const string Item = "exigencia_repete_por_grupo_do_formulario";

    private const string Composicao = "COMPOSICAO_FAMILIAR";

    private static readonly TipoDocumentoView Tipo = CadastrosVivos.TipoDocumento("CERTIDAO_GUARDA");

    [Fact(DisplayName = "A publicação aceita a repetição por grupo coletado até a fase da exigência, e o painel a dá por cumprida")]
    public async Task GrupoNaFaseDaExigencia_PublicaECumpreOItem()
    {
        ProcessoSeletivo processo = ProcessoQueRepeteOGrupoNaInscricao();

        (Result resposta, _) = await PublicarAsync(processo);
        ConformidadeProcessoSeletivoDto? painel = await ConformidadeAsync(processo);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        painel!.Itens.Should().ContainSingle(item => item.Codigo == Item).Which.Ok.Should().BeTrue();
    }

    [Fact(DisplayName = "O grupo que passa a ser coletado só em fase posterior é recusado na publicação, no campo da repetição, e o item do painel fica pendente")]
    public async Task GrupoQuePassouParaFasePosterior_RecusaNoCampoDaRepeticaoEDeixaOItemPendente()
    {
        ProcessoSeletivo processo = ProcessoQueRepeteOGrupoNaInscricao();
        MoverOGrupoParaAHabilitacao(processo);

        (Result resposta, IEnumerable<object> eventos) = await PublicarAsync(processo);
        ConformidadeProcessoSeletivoDto? painel = await ConformidadeAsync(processo);

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior));
        eventos.Should().BeEmpty();
        painel!.Itens.Should().ContainSingle(item => item.Codigo == Item).Which.Ok.Should().BeFalse();
    }

    [Fact(DisplayName = "A retificação recusa o grupo que passa a ser coletado só em fase posterior")]
    public async Task GrupoQuePassouParaFasePosterior_RecusaARetificacaoNoCampoDaRepeticao()
    {
        CenarioDeRetificacaoPublicada cenario = await PublicarParaRetificacaoAsync();
        cenario.Servicos.ComCatalogoDeDados(Catalogo("HABILITACAO")).ComTiposDocumento(Tipos());

        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(
            cenario.Processo.Id, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção da coleta",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto()));

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior));
        eventos.Should().BeEmpty();
    }

    private static async Task<CenarioDeRetificacaoPublicada> PublicarParaRetificacaoAsync()
    {
        ProcessoSeletivo processo = ProcessoQueRepeteOGrupoNaInscricao();
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, FaseDaHabilitacao()], [], new([])).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo()).ComTiposDocumento(Tipos());
        VersaoConfiguracao? versao = null;
        servicos.Repositorio.AdicionarVersaoConfiguracaoAsync(Arg.Do<VersaoConfiguracao>(v => versao = v), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        (Result resposta, _) = await servicos.PublicarAsync(new PublicarProcessoSeletivoCommand(
            processo.Id, "001/2026", null, null, DocumentoEditalId: Guid.CreateVersion7(), Ato: PublicacaoDeTeste.NovoAto()));
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        versao.Should().NotBeNull();
        return CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao!);
    }

    private static ProcessoSeletivo ProcessoQueRepeteOGrupoNaInscricao()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS repetição por grupo", out Guid faseId);
        DadoColetado[] itens = ItensDaInscricao(processo);
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, itens, [GrupoDaComposicao(FormularioDeTeste.Secao)]).IsSuccess.Should().BeTrue();
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo()
            .NaFase(faseId)
            .ComTipoDeOrigem(Tipo.Id)
            .ComTipo(Tipo.Codigo, Tipo.Nome, Tipo.Categoria)
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Edital, Anexo III", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!])
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;
        Result definida = processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0, grupoDoFormularioParaRepeticao: Composicao).Value!]);
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);

        return processo;
    }

    private static void MoverOGrupoParaAHabilitacao(ProcessoSeletivo processo)
    {
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, FaseDaHabilitacao()], [], new([])).IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, ItensDaInscricao(processo), []).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [], [GrupoDaComposicao()]).IsSuccess.Should().BeTrue();
    }

    private static FaseCronograma FaseDaHabilitacao() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false,
            coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 2, 28, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    private static GrupoColetado GrupoDaComposicao() => GrupoColetadoDeTeste.Agrupando(Composicao, 0)
        .ComOcorrencias(1, 10)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComCampos(DadoColetadoDeTeste.Coletando("SOB_GUARDA_MEMBRO_FAMILIA", 0).ComRotulo("Sob guarda").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir())
        .Construir();

    private static DadoColetado[] ItensDaInscricao(ProcessoSeletivo processo) =>
        [.. processo.DadosColetados.Where(f => f.FormularioId == processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.Id)];

    private static GrupoColetado GrupoDaComposicao(string paginaCodigo) => GrupoColetadoDeTeste.Agrupando(Composicao, 99)
        .NaSecao(paginaCodigo)
        .ComOcorrencias(1, 10)
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComCampos(DadoColetadoDeTeste.Coletando("SOB_GUARDA_MEMBRO_FAMILIA", 0).ComRotulo("Sob guarda").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir())
        .Construir();

    private static IDadoCandidatoReader Catalogo(string pontoResolucao = "INSCRICAO")
    {
        DadoCandidatoView sobGuarda = CatalogoDoConjuntoBasico.Dados.Single(static dado => dado.Codigo == "DESEJA_NOME_SOCIAL") with
        {
            Codigo = "SOB_GUARDA_MEMBRO_FAMILIA",
            PontoResolucao = pontoResolucao,
            Nome = "Sob guarda",
            Binding = "CAMPO_FORMULARIO:SOB_GUARDA_MEMBRO_FAMILIA",
            Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")),
        };
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([sobGuarda]));
        return leitor;
    }

    private static ITipoDocumentoReader Tipos()
    {
        ITipoDocumentoReader tipos = Substitute.For<ITipoDocumentoReader>();
        tipos.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([Tipo]);
        return tipos;
    }

    private static Task<(Result, IEnumerable<object>)> PublicarAsync(ProcessoSeletivo processo) =>
        ServicosDoCongelamentoDeTeste.Para(processo)
            .ComCatalogoDeDados(Catalogo())
            .ComTiposDocumento(Tipos())
            .PublicarAsync(new PublicarProcessoSeletivoCommand(
                processo.Id, "001/2026", null, null, DocumentoEditalId: Guid.CreateVersion7(), Ato: PublicacaoDeTeste.NovoAto()));

    private static async Task<ConformidadeProcessoSeletivoDto?> ConformidadeAsync(ProcessoSeletivo processo)
    {
        return (await new ServicosDoCongelamentoDeTeste()
            .ComRepositorio(ProcessosDoPainelDeConformidade.RepositorioDo(processo))
            .ComTiposDeAto(Substitute.For<ITipoAtoPublicadoReader>())
            .ComCodecs(Substitute.For<IRegistroCodecsEnvelope>())
            .ComRelogio(TimeProvider.System)
            .ComMotivosDeDecisaoDoProcesso(processo)
            .ComCatalogoDeDados(Catalogo())
            .ComTiposDocumento(Tipos())
            .ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;
    }
}
