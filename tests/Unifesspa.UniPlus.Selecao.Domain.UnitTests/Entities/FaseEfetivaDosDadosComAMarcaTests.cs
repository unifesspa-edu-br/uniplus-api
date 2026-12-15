namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O documento exigido na isenção, que vem antes da inscrição, citando dado que a inscrição coleta: sem a marca "no mesmo momento
/// da anterior" o dado só é conhecido depois da isenção e a exigência é recusada; com a marca na inscrição as duas acontecem
/// juntas e não há recusa. Não há regra automática para a isenção: só a marca junta as duas fases.
/// </summary>
public sealed class FaseEfetivaDosDadosComAMarcaTests
{
    private static readonly Dictionary<string, string> DadoDaInscricaoNoCatalogo = new(StringComparer.Ordinal) { ["TEM_RENDA"] = "INSCRICAO" };

    private static readonly Dictionary<string, string> SemAgregados = new(StringComparer.Ordinal);

    private static FaseCronograma Fase(int ordem, string codigo, bool coletaInscricao = false, bool coletaIsencao = false, bool marcada = false) =>
        FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: coletaInscricao, coletaSolicitacaoIsencao: coletaIsencao),
            new DecisoesDeCronogramaDaFase(
                ordem, Inicio: new DateTimeOffset(2026, 1, ordem, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, ordem + 1, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps)
            { NoMesmoMomentoDaAnterior = marcada },
            new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar(codigo, PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
            bancasRequeridas: []).Value!;

    private static DadoColetado Item(string codigo) =>
        DadoColetadoDeTeste.Coletando(codigo, 0).ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir();

    private static (ProcessoSeletivo Processo, FaseCronograma Isencao) ProcessoComIsencaoAntesDaInscricao(bool inscricaoMarcada)
    {
        FaseCronograma isencao = Fase(1, "SOLICITACAO_ISENCAO", coletaIsencao: true);
        FaseCronograma inscricao = Fase(2, "INSCRICAO", coletaInscricao: true, marcada: inscricaoMarcada);
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: isencao);
        Result cronograma = processo.DefinirCronogramaFases([isencao, inscricao], [], new([]));
        cronograma.IsSuccess.Should().BeTrue(cronograma.Error?.Message);
        DefinirFormularioComUmDado(processo, PapelDoFormularioDeTeste.Inscricao, inscricao, "TEM_RENDA");
        DefinirFormularioComUmDado(processo, PapelDoFormularioDeTeste.IsencaoTaxa, isencao, "BOLSISTA");

        return (processo, isencao);
    }

    private static void DefinirFormularioComUmDado(ProcessoSeletivo processo, PapelDoFormularioDeTeste papel, FaseCronograma fase, string dado)
    {
        processo.DefinirFormulario(papel, fase.Id, null, FormularioDeTeste.Paginas()).IsSuccess.Should().BeTrue();
        Result itens = processo.DefinirDadosColetados(papel, [Item(dado)]);
        itens.IsSuccess.Should().BeTrue(itens.Error?.Message);
    }

    [Fact(DisplayName = "Sem a marca, o dado da inscrição citado pelo documento exigido na isenção anterior é recusado como resolvido em fase posterior")]
    public void DadoDaInscricao_EmExigenciaDaIsencaoAnterior_SemMarca_Recusa()
    {
        (ProcessoSeletivo processo, FaseCronograma isencao) = ProcessoComIsencaoAntesDaInscricao(inscricaoMarcada: false);

        DomainError? recusa = FaseEfetivaDoDado.RecusaDeFaseDoGatilho(
            processo.Declaracao(), "TEM_RENDA", isencao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.IsencaoTaxa), DadoDaInscricaoNoCatalogo, SemAgregados);

        recusa.Should().NotBeNull();
        recusa!.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
        recusa.Message.Should().Contain("'Inscrição'").And.NotContain("INSCRICAO").And.Contain("(ordem 2)").And.Contain("(ordem 1)");
    }

    [Fact(DisplayName = "Com a marca na inscrição, a isenção e a inscrição acontecem juntas e o documento exigido na isenção cita o dado da inscrição")]
    public void DadoDaInscricao_EmExigenciaDaIsencaoNoMesmoMomento_ComMarca_NaoRecusa()
    {
        (ProcessoSeletivo processo, FaseCronograma isencao) = ProcessoComIsencaoAntesDaInscricao(inscricaoMarcada: true);

        FaseEfetivaDoDado.RecusaDeFaseDoGatilho(
            processo.Declaracao(), "TEM_RENDA", isencao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.IsencaoTaxa), DadoDaInscricaoNoCatalogo, SemAgregados).Should().BeNull();
    }
}
