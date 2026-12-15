namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O acréscimo cita o dado booleano que decide quem o recebe, e o motor o resolve para todo candidato
/// (ADR-0142): com inscrição própria a citação é obrigatória, e o dado é campo do formulário de
/// inscrição ou derivado por regra do processo, conhecido até a fase da inscrição.
/// </summary>
public sealed class DadoDeElegibilidadeDoAcrescimoTests
{
    private static readonly Dictionary<string, string> SemCatalogo = new(StringComparer.Ordinal);

    private static FaseCronograma Fase(int ordem, string codigo, bool coletaInscricao = false, bool coletaIsencao = false) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: coletaIsencao),
            new DecisoesDeCronogramaDaFase(
                ordem, Inicio: new DateTimeOffset(2026, 1, ordem, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, ordem + 1, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar(codigo, PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
            bancasRequeridas: []).Value!;

    private static DadoColetado Item(string codigo) =>
        DadoColetadoDeTeste.Coletando(codigo, 0).ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();

    private static DadoColetado Numero(string codigo, int ordem) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .DoTipo(TipoDeCampo.Numero)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();

    /// <summary>
    /// Inscrição, isenção e habilitação em fases sucessivas, cada uma com o dado booleano que só ela
    /// coleta; a inscrição tem também um grupo repetível com um campo booleano de membro.
    /// </summary>
    private static ProcessoSeletivo Processo(bool isencaoNaFaseDaInscricao = false)
    {
        FaseCronograma inscricao = Fase(1, "INSCRICAO", coletaInscricao: true, coletaIsencao: isencaoNaFaseDaInscricao);
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        FaseCronograma isencao = isencaoNaFaseDaInscricao ? inscricao : Fase(2, "SOLICITACAO_ISENCAO", coletaIsencao: true);
        FaseCronograma habilitacao = Fase(3, "HABILITACAO");
        FaseCronograma[] fases = isencaoNaFaseDaInscricao ? [inscricao, habilitacao] : [inscricao, isencao, habilitacao];
        processo.DefinirCronogramaFases(fases, [], new([])).IsSuccess.Should().BeTrue();
        DefinirFormulariosDoAcrescimo(processo, inscricao, isencao, habilitacao);

        return processo;
    }

    /// <summary>A isenção na posição 1, a inscrição na 2 e a habilitação na 3.</summary>
    private static ProcessoSeletivo ProcessoComIsencaoAntesDaInscricao()
    {
        FaseCronograma isencao = Fase(1, "SOLICITACAO_ISENCAO", coletaIsencao: true);
        FaseCronograma inscricao = Fase(2, "INSCRICAO", coletaInscricao: true);
        FaseCronograma habilitacao = Fase(3, "HABILITACAO");
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        processo.DefinirCronogramaFases([isencao, inscricao, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        DefinirFormulariosDoAcrescimo(processo, inscricao, isencao, habilitacao);

        return processo;
    }

    private static GrupoColetado GrupoDaInscricao() =>
        GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", 2)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(DadoColetadoDeTeste.Coletando("MEMBRO_PEDE_O_ACRESCIMO", 0)
                .ComRotulo("Membro pede o acréscimo")
                .ComObrigatoriedade(Obrigatoriedade.Sempre)
                .Construir())
            .Construir();

    private static void Aplicar(ProcessoSeletivo processo, string? dadoElegibilidade) =>
        processo.DefinirFada(
            aplica: true,
            ConfiguracaoDoFada.Criar(ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('a', 64)), 1.20m, null, dadoElegibilidade, new BaseLegalCongelada(Guid.NewGuid(), "PORTARIA_UNIFESSPA_NO_2514_2023", "EDITAL", "Edital nº 1/2026", "Fator de Atenuação das Desigualdades de Acesso", [("1504208", "Marabá", "PA")])).Value!).IsSuccess.Should().BeTrue();

    /// <summary>Derivado booleano: verdadeiro quando a dependência é verdadeira.</summary>
    private static void Derivar(ProcessoSeletivo processo, string derivado, string dependencia, string? contribui = null) =>
        processo.DefinirRegrasDerivacao(
        [
            ConfiguracaoDerivacaoDado.Criar(derivado,
                [RegraDerivacaoConfigurada.Criar(0, contribui, [CondicaoRegraDerivacao.Criar(0, dependencia, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!])
                .Value!,
        ]).IsSuccess.Should().BeTrue();

    private static bool ItemVermelho(ProcessoSeletivo processo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Single(static i => i.Codigo == "fada_dado_de_elegibilidade").Ok is false;

    [Fact(DisplayName = "Com inscrição própria, o acréscimo sem o dado de elegibilidade fica pendente no checklist")]
    public void InscricaoPropria_SemDado_Pendente()
    {
        ProcessoSeletivo processo = Processo();
        Aplicar(processo, null);

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeAusente);
        ItemVermelho(processo).Should().BeTrue();
    }

    [Fact(DisplayName = "Com resultado importado, o acréscimo dispensa o dado de elegibilidade: a classificação já vem pronta")]
    public void ResultadoImportado_DispensaODado()
    {
        ProcessoSeletivo processo = ProcessoDaImportacaoDeTeste.ImportadoConforme();
        Aplicar(processo, null);

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo).Should().BeNull();
        ItemVermelho(processo).Should().BeFalse();
    }

    [Theory(DisplayName = "O dado de elegibilidade é campo do formulário de inscrição ou derivado pelo processo")]
    [InlineData("NAO_COLETADO")]
    [InlineData("COMPROVANTE_RENDA")]
    public void DadoForaDaInscricao_Recusa(string dado)
    {
        ProcessoSeletivo processo = Processo();
        Aplicar(processo, dado);

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeForaDoProcesso);
    }

    [Theory]
    [InlineData(" PEDE_O_ACRESCIMO ")]
    [InlineData("pede_o_acrescimo")]
    public void Criar_DadoDeElegibilidadeInexato_Recusa(string codigo)
    {
        ReferenciaRegra regra = ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('a', 64));
        BaseLegalCongelada baseLegal = new(Guid.NewGuid(), "PORTARIA_UNIFESSPA_NO_2514_2023", "EDITAL", "Edital nº 1/2026", "Fator de Atenuação das Desigualdades de Acesso", [("1504208", "Marabá", "PA")]);
        Result<ConfiguracaoDoFada> resultado = ConfiguracaoDoFada.Criar(regra, 1.20m, null, codigo, baseLegal);

        resultado.IsFailure.Should().BeTrue();
        FieldError recusa = resultado.Errors.Should().ContainSingle().Which;
        recusa.Error.Code.Should().Be("ConfiguracaoDoFada.DadoElegibilidadeInvalido");
        recusa.Error.Message.Should().NotContain(codigo);
    }

    [Fact(DisplayName = "O campo de membro de grupo não decide o acréscimo, que é decidido por um dado do candidato")]
    public void CampoDeMembroDeGrupo_Recusa()
    {
        ProcessoSeletivo processo = Processo();
        Aplicar(processo, "MEMBRO_PEDE_O_ACRESCIMO");

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeDeMembroDeGrupo);
    }

    [Fact(DisplayName = "O campo da inscrição citado como dado de elegibilidade é booleano")]
    public void CampoNaoBooleano_Recusa()
    {
        ProcessoSeletivo processo = Processo();
        Aplicar(processo, "RENDA_FAMILIAR");

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeNaoBooleano);
    }

    [Fact(DisplayName = "O derivado citado como dado de elegibilidade é booleano")]
    public void DerivadoCategorico_Recusa()
    {
        ProcessoSeletivo processo = Processo();
        Derivar(processo, "ELEGIVEL_AO_ACRESCIMO", "PEDE_O_ACRESCIMO", contribui: "SIM");
        Aplicar(processo, "ELEGIVEL_AO_ACRESCIMO");

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeNaoBooleano);
    }

    [Fact(DisplayName = "O derivado de dado da habilitação só é conhecido depois da inscrição")]
    public void DerivadoDaHabilitacao_Recusa()
    {
        ProcessoSeletivo processo = Processo();
        Derivar(processo, "ELEGIVEL_AO_ACRESCIMO", "COMPROVANTE_RENDA");
        Aplicar(processo, "ELEGIVEL_AO_ACRESCIMO");

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeConhecidoDepoisDaInscricao);
    }

    [Fact(DisplayName = "O ponto de resolução que o catálogo dá ao dado conta: dado da inscrição que o catálogo resolve na habilitação é conhecido depois")]
    public void PontoDeResolucaoDoCatalogo_PosteriorAInscricao_Recusa()
    {
        ProcessoSeletivo processo = Processo();
        Aplicar(processo, "PEDE_O_ACRESCIMO");
        Dictionary<string, string> catalogo = new(StringComparer.Ordinal) { ["PEDE_O_ACRESCIMO"] = "HABILITACAO" };

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo).Should().BeNull();
        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), catalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeConhecidoDepoisDaInscricao);
    }

    [Fact(DisplayName = "O derivado de dado que só a isenção coleta não decide o acréscimo, mesmo na fase da inscrição")]
    public void DerivadoDaIsencao_Recusa()
    {
        ProcessoSeletivo processo = Processo(isencaoNaFaseDaInscricao: true);
        Derivar(processo, "ELEGIVEL_AO_ACRESCIMO", "BOLSISTA");
        Aplicar(processo, "ELEGIVEL_AO_ACRESCIMO");

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeDaIsencao);
    }

    [Fact(DisplayName = "O derivado de dado da isenção na posição 1 não é conhecido depois da inscrição na posição 2, e é recusado por vir só da isenção")]
    public void DerivadoDaIsencaoAnteriorAInscricao_RecusaPorVirSoDaIsencao()
    {
        ProcessoSeletivo processo = ProcessoComIsencaoAntesDaInscricao();
        Derivar(processo, "ELEGIVEL_AO_ACRESCIMO", "BOLSISTA");
        Aplicar(processo, "ELEGIVEL_AO_ACRESCIMO");

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo)!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoElegibilidadeDaIsencao);
    }

    [Theory(DisplayName = "Campo booleano da inscrição, ou derivado booleano dele, decide o acréscimo")]
    [InlineData("PEDE_O_ACRESCIMO", false)]
    [InlineData("ELEGIVEL_AO_ACRESCIMO", true)]
    public void DadoBooleanoDaInscricao_Aceito(string dado, bool derivado)
    {
        ProcessoSeletivo processo = Processo();
        if (derivado)
        {
            Derivar(processo, dado, "PEDE_O_ACRESCIMO");
        }

        Aplicar(processo, dado);

        RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(), SemCatalogo, SemCatalogo).Should().BeNull();
        ItemVermelho(processo).Should().BeFalse();
    }

    private static void DefinirFormularioComDados(ProcessoSeletivo processo, PapelDoFormularioDeTeste papel, Guid faseId, DadoColetado[] dados)
    {
        processo.DefinirFormulario(papel, faseId, null, FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
        Result itens = processo.DefinirDadosColetados(
            papel, dados, papel == PapelDoFormularioDeTeste.Inscricao ? [GrupoDaInscricao()] : null);
        itens.IsSuccess.Should().BeTrue(itens.Error?.Message);
    }


    private static void DefinirFormulariosDoAcrescimo(
        ProcessoSeletivo processo, FaseCronograma inscricao, FaseCronograma isencao, FaseCronograma habilitacao)
    {
        foreach ((PapelDoFormularioDeTeste papel, FaseCronograma fase, DadoColetado[] dados) in new[]
        {
            (PapelDoFormularioDeTeste.Inscricao, inscricao, new[] { Item("PEDE_O_ACRESCIMO"), Numero("RENDA_FAMILIAR", 1) }),
            (PapelDoFormularioDeTeste.IsencaoTaxa, isencao, [Item("BOLSISTA")]),
            (PapelDoFormularioDeTeste.Habilitacao, habilitacao, [Item("COMPROVANTE_RENDA")]),
        })
        {
            DefinirFormularioComDados(processo, papel, fase.Id, dados);
        }

    }

}
