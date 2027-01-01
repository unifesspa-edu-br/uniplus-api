namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As exigências que a fase da inscrição ainda não decide: a exigência cujo gatilho cita um dado perguntado por um
/// formulário de fase posterior à da inscrição fica bloqueada, e a de dado perguntado até a fase da inscrição, não.
/// Cada formulário pergunta um dado próprio e tem uma exigência citando esse dado.
/// </summary>
public sealed class ExigenciasDeFasePosteriorTests
{
    private const string Secao = "DADOS";

    private static readonly PapelDoFormularioDeTeste[] Papeis =
        [PapelDoFormularioDeTeste.Inscricao, PapelDoFormularioDeTeste.IsencaoTaxa, PapelDoFormularioDeTeste.Habilitacao];

    [Fact(DisplayName = "O formulário da fase de isenção anterior à inscrição é conhecido, e o da habilitação posterior fica bloqueado")]
    public void FormularioDeFaseAnterior_Conhecido_FormularioDeFasePosterior_Bloqueado()
    {
        FaseCronograma isencao = FaseDeTeste.Criar(1, "ISENCAO", coletaSolicitacaoIsencao: true);
        FaseCronograma inscricao = FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO");

        PapeisBloqueadosNa(
            [isencao, inscricao, habilitacao],
            (PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            (PapelDoFormularioDeTeste.IsencaoTaxa, isencao.Id),
            (PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id))
            .Should().Equal(PapelDoFormularioDeTeste.Habilitacao);
    }

    [Fact(DisplayName = "O formulário posto numa fase que só abre a isenção não é da inscrição: a fase da inscrição é a que coleta inscrição")]
    public void FormularioEmFaseQueSoAbreAIsencao_NaoDefineAFaseDaInscricao()
    {
        FaseCronograma abreAIsencao = FaseDeTeste.Criar(1, "ABERTURA_DA_ISENCAO", coletaSolicitacaoIsencao: true);
        FaseCronograma primeiraInscricao = FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true);

        PapeisBloqueadosNa(
            [abreAIsencao, primeiraInscricao],
            (PapelDoFormularioDeTeste.Inscricao, abreAIsencao.Id),
            (PapelDoFormularioDeTeste.Habilitacao, primeiraInscricao.Id))
            .Should().Equal(PapelDoFormularioDeTeste.IsencaoTaxa);
    }

    [Fact(DisplayName = "Havendo várias fases de inscrição, vale a fase do formulário de inscrição")]
    public void VariasFasesDeInscricao_ValeAFaseDoFormulario()
    {
        FaseCronograma primeiraInscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma isencao = FaseDeTeste.Criar(2, "ISENCAO", coletaSolicitacaoIsencao: true);
        FaseCronograma segundaInscricao = FaseDeTeste.Criar(3, "INSCRICAO_COMPLEMENTAR", coletaInscricao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(4, "HABILITACAO");

        PapeisBloqueadosNa(
            [primeiraInscricao, isencao, segundaInscricao, habilitacao],
            (PapelDoFormularioDeTeste.Inscricao, segundaInscricao.Id),
            (PapelDoFormularioDeTeste.IsencaoTaxa, isencao.Id),
            (PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id))
            .Should().Equal(PapelDoFormularioDeTeste.Habilitacao);
    }

    [Fact(DisplayName = "Com formulários obrigatórios em duas fases que coletam inscrição, vale a mais tardia das duas")]
    public void FormulariosObrigatoriosEmDuasFasesDeInscricao_ValeAMaisTardia()
    {
        FaseCronograma primeiraInscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        FaseCronograma isencao = FaseDeTeste.Criar(2, "ISENCAO", coletaSolicitacaoIsencao: true);
        FaseCronograma segundaInscricao = FaseDeTeste.Criar(3, "INSCRICAO_COMPLEMENTAR", coletaInscricao: true);

        PapeisBloqueadosNa(
            [primeiraInscricao, isencao, segundaInscricao],
            (PapelDoFormularioDeTeste.Inscricao, primeiraInscricao.Id),
            (PapelDoFormularioDeTeste.IsencaoTaxa, isencao.Id),
            (PapelDoFormularioDeTeste.Habilitacao, segundaInscricao.Id))
            .Should().BeEmpty("o formulário da isenção, na fase 2, vem antes da fase 3 da segunda inscrição");
    }

    [Fact(DisplayName = "O formulário na própria fase da inscrição, ou em outra fase na mesma posição, é conhecido")]
    public void FormularioNaMesmaPosicaoDaInscricao_Conhecido()
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true);
        FaseCronograma naMesmaPosicao = FaseDeTeste.Criar(2, "ISENCAO", coletaSolicitacaoIsencao: true);
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO");

        PapeisBloqueadosNa(
            [inscricao, naMesmaPosicao, habilitacao],
            (PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            (PapelDoFormularioDeTeste.IsencaoTaxa, naMesmaPosicao.Id),
            (PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id))
            .Should().Equal(PapelDoFormularioDeTeste.Habilitacao);
    }

    [Fact(DisplayName = "O formulário cuja fase não está no cronograma fica fora do que se conhece")]
    public void FormularioDeFaseForaDoCronograma_FicaFora()
    {
        FaseCronograma inscricao = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);

        PapeisBloqueadosNa(
            [inscricao],
            (PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            (PapelDoFormularioDeTeste.IsencaoTaxa, Guid.CreateVersion7()))
            .Should().Equal(PapelDoFormularioDeTeste.IsencaoTaxa, PapelDoFormularioDeTeste.Habilitacao);
    }

    [Fact(DisplayName = "Sem formulário de inscrição, nenhuma exigência é bloqueada")]
    public void SemFormularioDeInscricao_NadaBloqueado()
    {
        FaseCronograma isencao = FaseDeTeste.Criar(1, "ISENCAO", coletaSolicitacaoIsencao: true);

        (ConfiguracaoAvaliavel configuracao, Dictionary<PapelDoFormularioDeTeste, Guid> exigencias) = Configuracao([isencao], (PapelDoFormularioDeTeste.IsencaoTaxa, isencao.Id));
        ExigenciasQueAguardamDados bloqueadas = ExigenciasDeFasePosterior.Na(configuracao, SemDadosConhecidos);

        foreach (Guid exigencia in exigencias.Values)
        {
            bloqueadas.Aguarda(exigencia, null).Should().BeFalse("sem formulário de inscrição, nada é bloqueado");
        }
    }

    [Fact(DisplayName = "Com a fase do formulário de inscrição fora do cronograma, nenhuma exigência é bloqueada")]
    public void FaseDaInscricaoForaDoCronograma_NadaBloqueado()
    {
        FaseCronograma habilitacao = FaseDeTeste.Criar(3, "HABILITACAO");

        (ConfiguracaoAvaliavel configuracao, Dictionary<PapelDoFormularioDeTeste, Guid> exigencias) = Configuracao(
            [habilitacao],
            (PapelDoFormularioDeTeste.Inscricao, Guid.CreateVersion7()),
            (PapelDoFormularioDeTeste.Habilitacao, habilitacao.Id));
        ExigenciasQueAguardamDados bloqueadas = ExigenciasDeFasePosterior.Na(configuracao, SemDadosConhecidos);

        foreach (Guid exigencia in exigencias.Values)
        {
            bloqueadas.Aguarda(exigencia, null).Should().BeFalse("a fase da inscrição fora do cronograma não bloqueia nada");
        }
    }

    [Fact(DisplayName = "Fases com a mesma identidade no cronograma são recusadas com exceção")]
    public void FasesComIdentidadeRepetida_Lanca()
    {
        Guid identidade = Guid.CreateVersion7();
        FaseCronograma[] fases = [FaseReidratada(identidade, 1), FaseReidratada(identidade, 2)];
        ConfiguracaoAvaliavel configuracao = Configuracao(fases, (PapelDoFormularioDeTeste.Inscricao, identidade)).Configuracao;

        Func<ExigenciasQueAguardamDados> consultar = () => ExigenciasDeFasePosterior.Na(configuracao, SemDadosConhecidos);

        consultar.Should().Throw<ArgumentException>();
    }

    private static Dictionary<string, DadoResolvido> SemDadosConhecidos { get; } = new(StringComparer.Ordinal);

    private static List<PapelDoFormularioDeTeste> PapeisBloqueadosNa(
        FaseCronograma[] fases, params (PapelDoFormularioDeTeste Papel, Guid FaseId)[] formularios)
    {
        (ConfiguracaoAvaliavel configuracao, Dictionary<PapelDoFormularioDeTeste, Guid> exigencias) = Configuracao(fases, formularios);
        ExigenciasQueAguardamDados bloqueadas = ExigenciasDeFasePosterior.Na(configuracao, SemDadosConhecidos);

        return [.. Papeis.Where(f => bloqueadas.Aguarda(exigencias[f], null))];
    }

    private static (ConfiguracaoAvaliavel Configuracao, Dictionary<PapelDoFormularioDeTeste, Guid> ExigenciaPorPapel) Configuracao(
        FaseCronograma[] fases, params (PapelDoFormularioDeTeste Papel, Guid FaseId)[] formularios)
    {
        Dictionary<PapelDoFormularioDeTeste, DocumentoExigido> documentos = Papeis.ToDictionary(static f => f, f => ExigenciaDoDado(fases[0], DadoDe(f)));
        ConfiguracaoAvaliavel configuracao = new(
            DefinicaoComUmaPaginaPorFormulario(),
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
            RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada([.. Papeis.Select((f, indice) => RegraDeComprovacao.CriarRegraDeDocumento(documentos[f], indice).Value!)]),
            [], [], [],
            fases,
            [.. formularios.Select(static f => Formulario(f.Papel, f.FaseId))])
        {
            FormulariosDeRecurso = new HashSet<CodigoDoFormulario>(),
            FormulariosAvaliados = [],
        };

        return (configuracao, documentos.ToDictionary(static d => d.Key, static d => d.Value.Id));
    }

    private static DefinicaoFormulario DefinicaoComUmaPaginaPorFormulario() =>
        new(
            [.. Papeis.Select(static f => new DefinicaoPagina(
                DefinicaoDoProcesso.CodigoDaPagina(FormularioDeTeste.CodigoDoPapel(f), Secao), null, [new DefinicaoItem(DadoDe(f), null, Obrigatoriedade.Sempre, [])]))],
            [],
            []);

    private static string DadoDe(PapelDoFormularioDeTeste papel) => $"DADO_DA_{papel}".ToUpperInvariant();

    private static DocumentoExigido ExigenciaDoDado(FaseCronograma fase, string dado) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COMPROVANTE", "Comprovante", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(fase.Id, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static FormularioProcesso Formulario(PapelDoFormularioDeTeste papel, Guid faseId) =>
        FormularioProcesso.Criar(
            FormularioDeTeste.DeclaradoNoPapel(papel, faseId), new CronogramaDoProcesso([]), null,
            [PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 0, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!]).Value!;

    private static FaseCronograma FaseReidratada(Guid id, int ordem) =>
        FaseCronograma.Reidratar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            id,
            OrigensDoTipoDeFaseDeTeste.Da(
                Guid.CreateVersion7(), $"FASE_{ordem}", OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: ordem == 1, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([], RegraRecurso: null),
            []);
}
