namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaEliminacaoRestrita;

public sealed class FaltaDeConsequenciaTests
{
    private const string DaExigencia =
        "A exigência \"Laudo médico\" é obrigatória, mas não declara a consequência para quem não a comprova. Confira o que o edital prevê e declare a consequência.";

    [Fact]
    public void Avisos_ObrigatoriaDepoisDaInscricaoSemConsequencia_Avisa()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        Definir(processo, Documento(Exigida(processo, consequencia: null)));

        Mensagens(processo).Should().Equal(DaExigencia);
    }

    [Theory]
    [InlineData("ELIMINA_DO_PROCESSO")]
    [InlineData("SEM_EFEITO_NO_RESULTADO")]
    public void Avisos_ConsequenciaDeclarada_NaoAvisa(string consequencia)
    {
        ProcessoSeletivo processo = ProcessoComCota();
        Definir(processo, Documento(Exigida(processo, consequencia)));

        Mensagens(processo).Should().BeEmpty();
    }

    [Fact]
    public void Avisos_DocumentoDaInscricao_NaoAvisa()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        Definir(processo, Documento(Exigida(processo, consequencia: null)));

        Mensagens(processo, faseColetaInscricao: true).Should().BeEmpty();
    }

    [Fact]
    public void Avisos_GrupoDeQuantidadeMinimaSemConsequencia_AvisaUmaVezPeloGrupo()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        DocumentoExigido primeiro = Exigida(processo, "ELIMINA_DO_PROCESSO");
        DocumentoExigido segundo = Exigida(processo, consequencia: null);
        Definir(processo, GrupoDeUm(null, primeiro, segundo));

        Mensagens(processo).Should().Equal(
            $"O grupo dos documentos \"Laudo médico\" ({primeiro.Chave}) e \"Laudo médico\" ({segundo.Chave}) tem documento obrigatório, mas não declara a consequência para quem não o comprova. Confira o que o edital prevê e declare a consequência.");
    }

    [Fact]
    public void Avisos_GrupoDeQuantidadeMinimaComConsequencia_NaoAvisaPelosItens()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        Definir(processo, GrupoDeUm("ELIMINA_DO_PROCESSO", Exigida(processo, consequencia: null), Exigida(processo, consequencia: null)));

        Mensagens(processo).Should().BeEmpty();
    }

    [Fact]
    public void Avisos_GrupoQueExigeTodos_AvisaPorCadaItemSemConsequencia()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        DocumentoExigido semConsequencia = Exigida(processo, consequencia: null);
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.TodosOsItens, null, null), 0, [],
            [Documento(semConsequencia), Documento(Exigida(processo, "ELIMINA_DO_PROCESSO"))]).Value!;
        Definir(processo, grupo);

        Mensagens(processo).Should().Equal(Citada(semConsequencia));
    }

    [Fact]
    public void Avisos_DoisDocumentosComOMesmoNome_AvisaCadaUmComAChave()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        DocumentoExigido primeiro = Exigida(processo, consequencia: null);
        DocumentoExigido segundo = Exigida(processo, consequencia: null);
        Definir(processo, Documento(primeiro), Documento(segundo));

        Mensagens(processo).Should().Equal(Citada(primeiro), Citada(segundo));
    }

    private static string Citada(DocumentoExigido exigencia) =>
        $"A exigência \"Laudo médico\" ({exigencia.Chave}) é obrigatória, mas não declara a consequência para quem não a comprova. Confira o que o edital prevê e declare a consequência.";

    private static DocumentoExigido Exigida(ProcessoSeletivo processo, string? consequencia) =>
        new DocumentoExigidoBuilder()
            .ComMomento(new MomentoDaExigencia(processo.CronogramaFases.Single().Id, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, consequencia, consequencia is null ? [] : [ApoioDaPublicacaoDoProcessoSeletivo.BaseLegalResolvidaQualquer()]))
            .Construir();

    private static RegraDeComprovacao GrupoDeUm(string? consequencia, params DocumentoExigido[] itens) => RegraDeComprovacao.CriarGrupo(
        new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, consequencia), 0,
        consequencia is null ? [] : [BaseLegalDaComprovacao.Criar("Lei 12.711/2012", TipoAbrangencia.Federal, StatusBaseLegal.Resolvido, null).Value!],
        [.. itens.Select(Documento)]).Value!;

    private static string[] Mensagens(ProcessoSeletivo processo, bool faseColetaInscricao = false)
    {
        ConfiguracaoDeclarada declaracao = processo.Declaracao();
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([FaseDaExigencia(processo, faseColetaInscricao)], declaracao.Origem);
        return [.. AvisosDaFaltaDeConsequencia.Da(declaracao, cronograma).Select(static aviso => aviso.Mensagem)];
    }

    // A fase em que as exigências são pedidas, com o mesmo identificador, coletando ou não a inscrição.
    private static FaseCronograma FaseDaExigencia(ProcessoSeletivo processo, bool coletaInscricao) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("fase").Value,
        processo.CronogramaFases.Single().Id,
        OrigensDoTipoDeFaseDeTeste.Da(
            origemId: Guid.CreateVersion7(), codigo: "HABILITACAO", origemData: OrigemDataFase.NaExecucao, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(Ordem: 1, Inicio: null, Fim: null, UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], null),
        []);
}
