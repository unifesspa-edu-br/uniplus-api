namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O dado que decide quem recebe o acréscimo é conhecido até a fase da inscrição (ADR-0142). O
/// checklist confere a fase pelo formulário; o ponto de resolução que o catálogo dá ao dado só os
/// três handlers que congelam leem, e é o que cada um destes testes prova.
/// </summary>
public sealed class DadoDeElegibilidadeGateTests
{
    private const string Dado = "PEDE_O_ACRESCIMO";
    private static readonly string HashFixo = ProcessoSeletivoConformeBuilder.HashFixo;
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Publicar recusa, antes de canonicalizar, o dado de elegibilidade que o catálogo só resolve na habilitação")]
    public async Task Publicar_DadoResolvidoNaHabilitacao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoQueAplicaOAcrescimo();
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();

        (Result resposta, IEnumerable<object> eventos) = await ServicosDoCongelamentoDeTeste.Para(processo)
            .ComCanonicalizer(canonicalizer)
            .ComCatalogoDeDados(CatalogoQueResolveNaHabilitacao())
            .PublicarAsync(new PublicarProcessoSeletivoCommand(
                processo.Id, "001/2026", null, null,
                DocumentoEditalId: Guid.CreateVersion7(), Ato: NovoAto()));

        resposta.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeConhecidoDepoisDaInscricao);
        _ = canonicalizer.DidNotReceive().Canonicalizar(Arg.Any<EntradaCanonicalizacao>());
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Retificar recusa, antes de canonicalizar, o dado de elegibilidade que o catálogo só resolve na habilitação")]
    public async Task Retificar_DadoResolvidoNaHabilitacao_Recusa()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versaoAtual) = ProcessoPublicado();
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();

        (Result resposta, IEnumerable<object> eventos) = await ServicosDoCatalogoQueResolveNaHabilitacao(processo, versaoAtual, canonicalizer)
            .RetificarAsync(processo.Id);

        AfirmarRecusaDoDadoConhecidoDepoisDaInscricao(resposta, eventos, canonicalizer);
    }

    private static ServicosDoCongelamentoDeTeste ServicosDoCatalogoQueResolveNaHabilitacao(
        ProcessoSeletivo processo, VersaoConfiguracao versaoAtual, ISnapshotPublicacaoCanonicalizer canonicalizer) =>
        ServicosDoCongelamentoDeTeste.Para(processo)
            .ComVersaoVigente(processo, versaoAtual)
            .ComCanonicalizer(canonicalizer)
            .ComCatalogoDeDados(CatalogoQueResolveNaHabilitacao());

    private static void AfirmarRecusaDoDadoConhecidoDepoisDaInscricao(
        Result resposta, IEnumerable<object> eventos, ISnapshotPublicacaoCanonicalizer canonicalizer)
    {
        resposta.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeConhecidoDepoisDaInscricao);
        _ = canonicalizer.DidNotReceive().Canonicalizar(Arg.Any<EntradaCanonicalizacao>());
        eventos.Should().BeEmpty();
    }

    private static FaseCronograma FaseDoCronograma() => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "HABILITACAO", origemData: OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false,
            coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(false),
        new DecisoesDeCronogramaDaFase(
            Ordem: 2, Inicio: new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 2, 28, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    /// <summary>
    /// Processo conforme com a habilitação depois da inscrição e o acréscimo citando um campo booleano
    /// do formulário de inscrição: sem o catálogo, o dado é da inscrição e o checklist o aceita.
    /// </summary>
    private static ProcessoSeletivo ProcessoQueAplicaOAcrescimo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Gate Elegibilidade");
        FaseCronograma habilitacao = FaseDoCronograma();
        FormularioDeTeste.TrocarCronograma(processo, [.. processo.CronogramaFases, habilitacao])
            .IsSuccess.Should().BeTrue();

        DefinirODadoDoAcrescimo(processo);
        DefinirOFadaDoAcrescimo(processo);

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), new Dictionary<string, string>(), new Dictionary<string, string>())
            .Should().BeNull("sem o catálogo, o campo da inscrição é conhecido na inscrição");
        return processo;
    }

    private static void DefinirODadoDoAcrescimo(ProcessoSeletivo processo)
    {
        Result itens = processo.DefinirItens(
            [DadoColetadoDeTeste.Coletando(Dado, 0).ComRotulo("Deseja solicitar o acréscimo?").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir()]);
        itens.IsSuccess.Should().BeTrue(itens.Error?.Message);
    }

    private static void DefinirOFadaDoAcrescimo(ProcessoSeletivo processo)
    {
        processo.DefinirFada(
            aplica: true,
            ConfiguracaoDoFada.Criar(RegrasDoCatalogoDeTeste.FadaMultiplicativo.Referencia(), 1.20m, null, Dado, new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA_UNIFESSPA_NO_2514_2023", "EDITAL", "Edital nº 1/2026", "Fator de Atenuação das Desigualdades de Acesso", [("1504208", "Marabá", "PA")])).Value!).IsSuccess.Should().BeTrue();
    }

    private static (ProcessoSeletivo Processo, VersaoConfiguracao VersaoAtual) ProcessoPublicado()
    {
        ProcessoSeletivo processo = ProcessoQueAplicaOAcrescimo();
        DadosEdital dados = DadosEdital.Criar(
            "001/2026", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
            new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)), Guid.CreateVersion7()).Value!;
        Result<VersaoConfiguracao> versao = processo.Publicar(
            new CenarioDeCongelamento { Dados = dados, Documento = new DocumentoCongelado(EnvelopeCongeladoDeTeste.SemAnexos(), "1.1", "canonical-json/sha256@v1", HashFixo), AtorUsuarioContaId = "user-conta-1", Relogio = new RelogioFixo(Agora) });
        versao.IsSuccess.Should().BeTrue(versao.Error?.Message);
        processo.DequeueDomainEvents();
        return (processo, versao.Value!);
    }

    /// <summary>O catálogo resolve o campo citado na habilitação, depois da inscrição.</summary>
    private static IDadoCandidatoReader CatalogoQueResolveNaHabilitacao()
    {
        DadoCandidatoView pedido = new(
            Guid.CreateVersion7(), Dado, "Pede o acréscimo", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null,
            "HABILITACAO", $"CAMPO_FORMULARIO:{Dado}", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
        { Dependencias = [] };
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        reader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[pedido]));
        return reader;
    }

    private static ISnapshotPublicacaoCanonicalizer CanonicalizerSubstituto()
    {
        ISnapshotPublicacaoCanonicalizer canonicalizer = Substitute.For<ISnapshotPublicacaoCanonicalizer>();
        canonicalizer.Canonicalizar(Arg.Any<EntradaCanonicalizacao>())
            .Returns(new SnapshotCanonico(EnvelopeProjetavelDeTeste.Bytes, "1.1", "canonical-json/sha256@v1"));
        return canonicalizer;
    }

    private static IProcessoSeletivoRepository RepositorioDoProcesso(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return repositorio;
    }

    private static IDocumentoAPublicarRepository RepositorioDeDocumento(Guid processoSeletivoId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processoSeletivoId, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, HashFixo, TimeProvider.System).IsSuccess.Should().BeTrue();

        IDocumentoAPublicarRepository repositorio = Substitute.For<IDocumentoAPublicarRepository>();
        repositorio.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(documento);
        return repositorio;
    }

    private static ITipoAtoPublicadoReader TipoDeAtoReader()
    {
        ITipoAtoPublicadoReader reader = Substitute.For<ITipoAtoPublicadoReader>();
        reader.ObterVigenteAsync("EDITAL_ABERTURA", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView(
                Codigo: "EDITAL_ABERTURA", Nome: "Edital de abertura", CongelaConfiguracao: true,
                UnicoPorObjeto: false, EfeitoIrreversivel: false, EhResultado: false));
        return reader.ComQualquerTipoDeclarado();
    }

    private static IUserContext UsuarioAutenticado()
    {
        IUserContext contexto = Substitute.For<IUserContext>();
        contexto.UserId.Returns("user-conta-1");
        return contexto;
    }

    private static DadosDoAto NovoAto() => new(
        Orgao: "CEPS", Serie: "EDITAL", Ano: 2026, DataDoAto: new DateOnly(2026, 1, 1),
        Assinante: "Diretor do CEPS", TipoAtoCodigo: "EDITAL_ABERTURA");

    private sealed class RelogioFixo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
