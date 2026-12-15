namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A fase em que um dado citado por gatilho de exigência fica conhecido no processo (UNI-REQ-0144,
/// UNI-REQ-0077): a mais tardia entre a fase do catálogo e a do formulário que o produz, e a do
/// derivado não antes das suas dependências, nem o agregado antes do grupo que tem o dado de membro;
/// dado só da isenção é citado só por documento do formulário de isenção. O grupo que alimenta agregado citado é obrigatório
/// sempre, ele e o campo (UNI-REQ-0074).
/// </summary>
public sealed class FaseEfetivaDosDadosTests
{
    private static readonly Dictionary<string, string> TudoNaInscricao = new(StringComparer.Ordinal)
    {
        ["TEM_RENDA"] = "INSCRICAO",
        ["COMPROVANTE_RENDA"] = "INSCRICAO",
        ["BOLSISTA"] = "INSCRICAO",
        ["RURAL_NA_FAMILIA"] = "INSCRICAO",
        ["BOLSISTA_NA_FAMILIA"] = "INSCRICAO",
    };

    private static readonly Dictionary<string, string> SemAgregados = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, string> Agregados = new(StringComparer.Ordinal)
    {
        ["RURAL_NA_FAMILIA"] = "MEMBRO_RURAL",
        ["BOLSISTA_NA_FAMILIA"] = "MEMBRO_BOLSISTA",
    };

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

    private static GrupoColetado Grupo(string membro) =>
        GrupoColetadoDeTeste.Agrupando($"GRUPO_{membro}", 1)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(DadoColetadoDeTeste.Coletando(membro, 0).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir())
            .Construir();

    private static void DefinirDerivado(ProcessoSeletivo processo, string derivado, string dependencia) =>
        processo.DefinirRegrasDerivacao(
        [
            ConfiguracaoDerivacaoDado.Criar(derivado,
                [RegraDerivacaoConfigurada.Criar(0, "SIM", [CondicaoRegraDerivacao.Criar(0, dependencia, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!])
                .Value!,
        ]).IsSuccess.Should().BeTrue();

    private static (ProcessoSeletivo Processo, FaseCronograma Inscricao, FaseCronograma Isencao, FaseCronograma Habilitacao) Processo()
    {
        FaseCronograma inscricao = Fase(1, "INSCRICAO", coletaInscricao: true);
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        FaseCronograma isencao = Fase(2, "SOLICITACAO_ISENCAO", coletaIsencao: true);
        FaseCronograma habilitacao = Fase(3, "HABILITACAO");
        Result cronograma = processo.DefinirCronogramaFases([inscricao, isencao, habilitacao], [], new([]));
        cronograma.IsSuccess.Should().BeTrue(cronograma.Error?.Message);
        DefinirFormularioComUmDado(processo, PapelDoFormularioDeTeste.Inscricao, inscricao, "TEM_RENDA", []);
        DefinirFormularioComUmDado(processo, PapelDoFormularioDeTeste.IsencaoTaxa, isencao, "BOLSISTA", [Grupo("MEMBRO_BOLSISTA")]);
        DefinirFormularioComUmDado(processo, PapelDoFormularioDeTeste.Habilitacao, habilitacao, "COMPROVANTE_RENDA", [Grupo("MEMBRO_RURAL")]);

        return (processo, inscricao, isencao, habilitacao);
    }

    private static void DefinirFormularioComUmDado(
        ProcessoSeletivo processo, PapelDoFormularioDeTeste papel, FaseCronograma fase, string dado, GrupoColetado[] grupos)
    {
        processo.DefinirFormulario(papel, fase.Id, null, FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
        Result itens = processo.DefinirDadosColetados(papel, [Item(dado)], grupos);
        itens.IsSuccess.Should().BeTrue(itens.Error?.Message);
    }

    /// <summary>Inscrição e isenção respondidas na mesma fase, cada uma com o dado que só ela coleta.</summary>
    private static (ProcessoSeletivo Processo, FaseCronograma Compartilhada) ProcessoComInscricaoEIsencaoNaMesmaFase()
    {
        FaseCronograma compartilhada = Fase(1, "INSCRICAO", coletaInscricao: true, coletaIsencao: true);
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: compartilhada);
        processo.DefinirCronogramaFases([compartilhada], [], new([])).IsSuccess.Should().BeTrue();
        foreach ((PapelDoFormularioDeTeste papel, string dado) in new[]
        {
            (PapelDoFormularioDeTeste.Inscricao, "TEM_RENDA"),
            (PapelDoFormularioDeTeste.IsencaoTaxa, "BOLSISTA"),
        })
        {
            processo.DefinirFormulario(papel, compartilhada.Id, null, FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
            processo.DefinirDadosColetados(papel, [Item(dado)]).IsSuccess.Should().BeTrue();
        }

        return (processo, compartilhada);
    }

    [Fact(DisplayName = "Dado coletado só na habilitação não é citado por exigência da inscrição, mesmo que o catálogo o dê na inscrição")]
    public void DadoDaHabilitacao_EmExigenciaDaInscricao_Recusa()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _, FaseCronograma habilitacao) = Processo();

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "COMPROVANTE_RENDA", inscricao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), TudoNaInscricao, SemAgregados)!.Code
            .Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "COMPROVANTE_RENDA", habilitacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), TudoNaInscricao, SemAgregados).Should().BeNull();
    }

    [Fact(DisplayName = "O derivado fica conhecido na fase da sua dependência mais tardia")]
    public void Derivado_HerdaAFaseDaDependencia()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _, _) = Processo();
        DefinirDerivado(processo, "RENDA_COMPROVADA", "COMPROVANTE_RENDA");

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "RENDA_COMPROVADA", inscricao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), TudoNaInscricao, SemAgregados)!.Code
            .Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
    }

    [Fact(DisplayName = "O derivado do sistema fica conhecido na fase do formulário que coleta a dependência declarada")]
    public void DerivadoDoSistema_HerdaAFaseDaDependencia()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _, FaseCronograma habilitacao) = Processo();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [Item("DATA_NASCIMENTO")]).IsSuccess.Should().BeTrue();
        Dictionary<string, string> catalogo = new(TudoNaInscricao, StringComparer.Ordinal) { ["FAIXA_ETARIA"] = "INSCRICAO" };

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "FAIXA_ETARIA", inscricao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), catalogo, SemAgregados)!.Code
            .Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "FAIXA_ETARIA", habilitacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), catalogo, SemAgregados).Should().BeNull();
    }

    [Fact(DisplayName = "O agregado fica conhecido na fase do formulário do grupo que tem o dado de membro")]
    public void Agregado_HerdaAFaseDoGrupoDoDadoDeMembro()
    {
        (ProcessoSeletivo processo, FaseCronograma inscricao, _, FaseCronograma habilitacao) = Processo();

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "RURAL_NA_FAMILIA", inscricao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao), TudoNaInscricao, Agregados)!.Code
            .Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "RURAL_NA_FAMILIA", habilitacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), TudoNaInscricao, Agregados).Should().BeNull();
    }

    [Fact(DisplayName = "O agregado sobre grupo do formulário de isenção só é citado por documento do formulário de isenção")]
    public void AgregadoDeGrupoDaIsencao_EmOutroFormulario_Recusa()
    {
        (ProcessoSeletivo processo, _, _, FaseCronograma habilitacao) = Processo();

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "BOLSISTA_NA_FAMILIA", habilitacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), TudoNaInscricao, Agregados)!.Code
            .Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    private static GrupoColetado GrupoDeMembroRural(bool grupoObrigatorio, bool campoObrigatorio)
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando("MEMBRO_RURAL", 0)
            .ComObrigatoriedade(campoObrigatorio ? Obrigatoriedade.Sempre : Obrigatoriedade.Nunca)
            .Construir();

        return GrupoColetadoDeTeste.Agrupando("GRUPO_MEMBRO_RURAL", 1)
            .ComObrigatoriedade(grupoObrigatorio ? Obrigatoriedade.Sempre : Obrigatoriedade.Nunca)
            .ComCampos(campo)
            .Construir();
    }

    [Theory(DisplayName = "Agregado citado por regra viva exige o grupo e o campo de membro obrigatórios sempre")]
    [InlineData(false, true, "grupo 'GRUPO_MEMBRO_RURAL'")]
    [InlineData(true, false, "campo 'MEMBRO_RURAL'")]
    public void PendenciaDeGrupoQueAlimentaAgregado_GrupoOuCampoOpcional_Recusa(bool grupoObrigatorio, bool campoObrigatorio, string recusado)
    {
        (ProcessoSeletivo processo, _, _, _) = Processo();
        GrupoColetado grupo = GrupoDeMembroRural(grupoObrigatorio, campoObrigatorio);
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [Item("COMPROVANTE_RENDA")], [grupo])
            .IsSuccess.Should().BeTrue();
        PendenciasDosDados.PendenciasDeGrupoQueAlimentaAgregado(processo.Declaracao(), Agregados).Should().BeEmpty("nenhuma regra cita o agregado");

        DefinirDerivado(processo, "RENDA_RURAL", "RURAL_NA_FAMILIA");

        DomainError pendencia = PendenciasDosDados.PendenciasDeGrupoQueAlimentaAgregado(processo.Declaracao(), Agregados).Should().ContainSingle().Which;
        pendencia.Code.Should().Be(ItemFormularioErrorCodes.OpcionalQueAlimentaRegra);
        pendencia.Message.Should().Contain(recusado);
    }

    [Fact(DisplayName = "Dado só da isenção é citado só por documento do formulário de isenção, nem mesmo na habilitação, que vem depois")]
    public void DadoDaIsencao_SoNoFormularioDeIsencao()
    {
        (ProcessoSeletivo processo, _, FaseCronograma isencao, FaseCronograma habilitacao) = Processo();

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "BOLSISTA", habilitacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), TudoNaInscricao, SemAgregados)!.Code
            .Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "BOLSISTA", isencao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.IsencaoTaxa), TudoNaInscricao, SemAgregados).Should().BeNull();
    }

    /// <summary>
    /// Inscrição e isenção na mesma fase: a fase é a mesma, e só o formulário da exigência separa o
    /// documento da isenção, que cita o dado que só ela coleta, do documento da inscrição, que não cita.
    /// </summary>
    [Theory(DisplayName = "Na fase que divide inscrição e isenção, o dado só da isenção é citado pelo documento da isenção e recusado no da inscrição")]
    [InlineData(PapelDoFormularioDeTeste.IsencaoTaxa, true)]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, false)]
    public void DadoDaIsencao_NaFaseCompartilhada_SegueOFormulario(PapelDoFormularioDeTeste papel, bool aceito)
    {
        (ProcessoSeletivo processo, FaseCronograma compartilhada) = ProcessoComInscricaoEIsencaoNaMesmaFase();

        DomainError? recusa = FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "BOLSISTA", compartilhada.Id, FormularioDeTeste.CodigoDoPapel(papel), TudoNaInscricao, SemAgregados);

        (recusa is null).Should().Be(aceito);
        if (!aceito)
        {
            recusa!.Code.Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
        }
    }

    [Fact(DisplayName = "A exigência sem formulário declarado não cita dado de formulário facultativo, que não é fonte de ninguém")]
    public void ExigenciaSemFormulario_DadoDeFormularioFacultativo_Recusa()
    {
        (ProcessoSeletivo processo, FaseCronograma compartilhada) = ProcessoComInscricaoEIsencaoNaMesmaFase();

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "BOLSISTA", compartilhada.Id, formularioDaExigencia: null, TudoNaInscricao, SemAgregados)!.Code
            .Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    [Fact(DisplayName = "A exigência sem formulário declarado cita dado de formulário obrigatório da mesma fase")]
    public void ExigenciaSemFormulario_DadoDeFormularioObrigatorioDaMesmaFase_Aceita()
    {
        (ProcessoSeletivo processo, FaseCronograma compartilhada) = ProcessoComInscricaoEIsencaoNaMesmaFase();

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "TEM_RENDA", compartilhada.Id, formularioDaExigencia: null, TudoNaInscricao, SemAgregados).Should().BeNull();
    }

    [Fact(DisplayName = "O formulário que o processo não tem na fase da exigência não é recusado pelo gatilho: a recusa é a da conferência das exigências do formulário")]
    public void FormularioQueOProcessoNaoTemNaFaseDaExigencia_NaoRecusaOGatilho()
    {
        (ProcessoSeletivo processo, _, _, FaseCronograma habilitacao) = Processo();
        CodigoDoFormulario formularioDeOutraFase = FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.IsencaoTaxa);

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "BOLSISTA", habilitacao.Id, formularioDeOutraFase, TudoNaInscricao, SemAgregados).Should().BeNull();
    }

    [Fact(DisplayName = "O derivado de dado da isenção também só é citado por documento do formulário de isenção")]
    public void DerivadoDeDadoDaIsencao_EmOutroFormulario_Recusa()
    {
        (ProcessoSeletivo processo, _, _, FaseCronograma habilitacao) = Processo();
        DefinirDerivado(processo, "ISENTO_POR_BOLSA", "BOLSISTA");

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(), "ISENTO_POR_BOLSA", habilitacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), TudoNaInscricao, SemAgregados)!.Code
            .Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    [Fact(DisplayName = "Dado que o catálogo situa em fase fora do cronograma é recusado")]
    public void PontoDoCatalogoForaDoCronograma_Recusa()
    {
        (ProcessoSeletivo processo, _, _, FaseCronograma habilitacao) = Processo();

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(processo.Declaracao(),
                "MODALIDADE_CONVOCACAO", habilitacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), new Dictionary<string, string>(StringComparer.Ordinal) { ["MODALIDADE_CONVOCACAO"] = "RESULTADO_FINAL" }, SemAgregados)!
            .Code.Should().Be(ProcessoSeletivoErrorCodes.FaseDoDadoForaDoCronograma);
    }
}
