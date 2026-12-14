namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.RegrasLegaisDeTeste;

/// <summary>A operação que congela uma versão da configuração.</summary>
public enum OperacaoQueCongela
{
    Publicar,
    Retificar,
}

/// <summary>Um defeito que o processo ou os cadastros podem ter na hora de congelar, cada um com a recusa que lhe cabe.</summary>
public enum DefeitoDoCongelamento
{
    Documento,
    TipoDeAto,
    ProtecaoPendente,
    VersoesPublicadasIlegiveis,
    UnidadeExcluida,
    Cronograma,
    TiposDeAtoCongelados,
    Anexos,
    ConformidadeLegal,
    Motivos,
}

/// <summary>
/// Uma operação que congela, sobre um processo conforme, a que os testes acrescentam defeitos. O defeito que impede
/// as conferências seguintes (as leituras e as unidades) não esconde os anexos enviados; o documento e o tipo do ato impedem a conferência da configuração, mas se
/// somam entre si; os demais se acumulam, na ordem em que a conferência os julga.
/// </summary>
internal sealed class CenarioDeRecusaNoCongelamento
{
    private static readonly Dictionary<DefeitoDoCongelamento, Action<CenarioDeRecusaNoCongelamento>> Aplicadores = new()
    {
        [DefeitoDoCongelamento.Documento] = static c => c.Servicos.ComDocumentos(Substitute.For<IDocumentoAPublicarRepository>()),
        [DefeitoDoCongelamento.TipoDeAto] = static c => c.TipoDeAtoQueNaoCongela(),
        [DefeitoDoCongelamento.ProtecaoPendente] = static c => c.Servicos.ComTiposDocumento(TiposDeDocumentoComExigenciaPendente()),
        [DefeitoDoCongelamento.VersoesPublicadasIlegiveis] = static c => c.Servicos.Codecs.LeAVersao(Arg.Any<string>()).Returns(false),
        [DefeitoDoCongelamento.UnidadeExcluida] = static c => c.Servicos.ComUnidades(ResolvedorDeUnidadeDeTeste.Com()),
        [DefeitoDoCongelamento.Cronograma] = static c => c.Processo.DefinirEtapas([], new([])).IsSuccess.Should().BeTrue(),
        [DefeitoDoCongelamento.TiposDeAtoCongelados] = static c => c.CatalogoSemOsTiposDeclarados(),
        [DefeitoDoCongelamento.Anexos] = static c => c.PedirUmAnexoQueNaoExiste(),
        [DefeitoDoCongelamento.ConformidadeLegal] = static c => c.Servicos.ComObrigatoriedadesLegais(RepositorioCom(RegraQueReprova())),
        [DefeitoDoCongelamento.Motivos] = static c => IsencaoDeTeste.HabilitarSemMotivos(c.Processo),
    };

    // Todas as causas que o defeito, sozinho, produz, na ordem: a primeira é a que o cliente vê. O processo que passa a cobrar taxa
    // fica também sem formulário de isenção, e a conferência dos formulários recusa antes da dos motivos.
    private static readonly Dictionary<DefeitoDoCongelamento, string[]> Causas = new()
    {
        [DefeitoDoCongelamento.Documento] = [ConferenciaDoDocumentoDoEdital.NaoEncontrado],
        [DefeitoDoCongelamento.TipoDeAto] = ["ProcessoSeletivo.TipoDeAtoNaoCongelaConfiguracao"],
        [DefeitoDoCongelamento.ProtecaoPendente] = ["ProcessoSeletivo.TipoDocumentoComProtecaoPendente"],
        [DefeitoDoCongelamento.VersoesPublicadasIlegiveis] = ["EnvelopeCodec.VersaoDesconhecida"],
        [DefeitoDoCongelamento.UnidadeExcluida] = ["FaseCronograma.UnidadeResponsavelNaoEncontrada"],
        [DefeitoDoCongelamento.Cronograma] = ["ProcessoSeletivo.AvaliacaoSemEtapa"],
        [DefeitoDoCongelamento.TiposDeAtoCongelados] = ["ProcessoSeletivo.TipoDeAtoSemVersaoVigente"],
        [DefeitoDoCongelamento.Anexos] = ["AnexoDoEdital.NaoEncontrado"],
        [DefeitoDoCongelamento.ConformidadeLegal] = ["ProcessoSeletivo.ConformidadeLegalInsuficiente"],
        [DefeitoDoCongelamento.Motivos] = [FormularioProcessoErrorCodes.TaxaSemFormularioDeIsencao, MotivoDeDecisaoErrorCodes.TipoDeDecisaoNaoDeclarado],
    };

    private static readonly DefeitoDoCongelamento[] DefeitosDaPublicacao =
    [
        DefeitoDoCongelamento.Documento, DefeitoDoCongelamento.TipoDeAto, DefeitoDoCongelamento.ProtecaoPendente,
        DefeitoDoCongelamento.UnidadeExcluida, DefeitoDoCongelamento.Cronograma, DefeitoDoCongelamento.TiposDeAtoCongelados,
        DefeitoDoCongelamento.Motivos, DefeitoDoCongelamento.ConformidadeLegal,
    ];

    private static readonly DefeitoDoCongelamento[] DefeitosDaRetificacao =
    [
        DefeitoDoCongelamento.Documento, DefeitoDoCongelamento.TipoDeAto,
        DefeitoDoCongelamento.ProtecaoPendente, DefeitoDoCongelamento.VersoesPublicadasIlegiveis, DefeitoDoCongelamento.UnidadeExcluida,
        DefeitoDoCongelamento.TiposDeAtoCongelados, DefeitoDoCongelamento.ConformidadeLegal, DefeitoDoCongelamento.Anexos,
    ];

    private static readonly HashSet<DefeitoDoCongelamento> QueRecusamALeituraDosCadastros =
    [
        DefeitoDoCongelamento.VersoesPublicadasIlegiveis, DefeitoDoCongelamento.UnidadeExcluida,
    ];

    private static readonly HashSet<DefeitoDoCongelamento> QueImpedemAConfiguracao =
    [
        DefeitoDoCongelamento.Documento, DefeitoDoCongelamento.TipoDeAto,
    ];

    private readonly OperacaoQueCongela _operacao;
    private IReadOnlyList<AnexoSolicitadoDoEdital>? _anexos;

    private CenarioDeRecusaNoCongelamento(OperacaoQueCongela operacao, ProcessoSeletivo processo, ServicosDoCongelamentoDeTeste servicos)
    {
        _operacao = operacao;
        Processo = processo;
        Servicos = servicos;
    }

    public ProcessoSeletivo Processo { get; }

    public ServicosDoCongelamentoDeTeste Servicos { get; }

    public static CenarioDeRecusaNoCongelamento Para(OperacaoQueCongela operacao) =>
        operacao == OperacaoQueCongela.Publicar ? ParaPublicacao() : ParaRetificacao();

    /// <summary>Os defeitos que a operação tem como acrescentar, na ordem em que a conferência os julga.</summary>
    public static IReadOnlyList<DefeitoDoCongelamento> PorPrioridade(OperacaoQueCongela operacao) => operacao switch
    {
        OperacaoQueCongela.Publicar => DefeitosDaPublicacao,
        _ => DefeitosDaRetificacao,
    };

    private static CenarioDeRecusaNoCongelamento ParaPublicacao()
    {
        DependenciasDosHandlersQueCongelam publicacao = DependenciasDosHandlersQueCongelam.Para(ProcessoQueColetaODado(comItemNovo: false));
        publicacao.Servicos.ComCatalogoDeDados(CatalogoDoDadoColetado());

        return new(OperacaoQueCongela.Publicar, publicacao.Processo, publicacao.Servicos);
    }

    private static CenarioDeRecusaNoCongelamento ParaRetificacao()
    {
        CenarioDeRetificacaoPublicada publicado = CenarioDeRetificacaoPublicada.Publicado();

        return new(OperacaoQueCongela.Retificar, publicado.Processo, publicado.Servicos);
    }

    public static string CodigoDa(DefeitoDoCongelamento defeito) => Causas[defeito][0];

    /// <summary>Os códigos de todas as causas do defeito isolado, na ordem em que a resposta os traz.</summary>
    public static IReadOnlyList<string> CausasDo(DefeitoDoCongelamento defeito) => Causas[defeito];

    /// <summary>
    /// O primeiro defeito impede que o segundo apareça na resposta: é recusa da leitura dos cadastros, ou é do documento ou do tipo do ato e o segundo
    /// é da configuração. Os anexos enviados nunca são impedidos.
    /// </summary>
    public static bool ImpedeOSegundo(DefeitoDoCongelamento primeiro, DefeitoDoCongelamento segundo) =>
        segundo != DefeitoDoCongelamento.Anexos
        && (QueRecusamALeituraDosCadastros.Contains(primeiro)
            || (QueImpedemAConfiguracao.Contains(primeiro) && !QueImpedemAConfiguracao.Contains(segundo)));

    public CenarioDeRecusaNoCongelamento Com(DefeitoDoCongelamento defeito)
    {
        Aplicadores[defeito](this);

        return this;
    }

    public Task<(Result Resposta, IEnumerable<object> Eventos)> ExecutarAsync() => ExecutarAsync(Guid.CreateVersion7(), NovoAto());

    /// <summary>Executa a operação com o documento e o ato que o teste escolhe: ausentes ou em branco, para provar o que não é consultado.</summary>
    public Task<(Result Resposta, IEnumerable<object> Eventos)> ExecutarAsync(Guid? documentoEditalId, DadosDoAto? ato) => _operacao switch
    {
        OperacaoQueCongela.Publicar => Servicos.PublicarAsync(
            new PublicarProcessoSeletivoCommand(Processo.Id, "001/2026", null, null, documentoEditalId, ato)),
        _ => Servicos.RetificarAsync(
            new RetificarProcessoSeletivoCommand(
                Processo.Id, PrecondicaoIfMatch.Curinga, ConfiguracaoDeTeste.SemMudancas, "Correção do prazo", new EditalDeclarado("001/2026-R1", null, null, documentoEditalId, _anexos), ato)),
    };

    /// <summary>O processo não saiu do estado em que estava: nenhum evento de publicação ficou no agregado.</summary>
    public void AfirmarQueNaoTransitou() => Processo.DequeueDomainEvents().Should().BeEmpty();

    private static IDadoCandidatoReader CatalogoDoDadoColetado()
    {
        DadoCandidatoView vivo = DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL");
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[vivo, DadoNovoDoCatalogo(vivo)]));

        return catalogo;
    }

    private static ITipoDocumentoReader TiposDeDocumentoComExigenciaPendente()
    {
        ITipoDocumentoReader tipos = Substitute.For<ITipoDocumentoReader>();
        tipos.ListarVivosAsync(Arg.Any<CancellationToken>())
            .Returns([CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { Protecao = CadastrosVivos.TipoDocumento("LAUDO_MEDICO").Protecao with { Aprovada = false } }]);

        return tipos;
    }

    private void TipoDeAtoQueNaoCongela() =>
        Servicos.TiposDeAto.ObterVigenteAsync("EDITAL_ABERTURA", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView("EDITAL_ABERTURA", "Edital de abertura", false, false, false, false));

    private void CatalogoSemOsTiposDeclarados() =>
        Servicos.TiposDeAto.ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([]);

    private void PedirUmAnexoQueNaoExiste() => _anexos = [new AnexoSolicitadoDoEdital(Guid.CreateVersion7(), "Anexo")];
}
