namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Recusa transitória, na publicação e na retificação, das duas formas de julgar recurso que o sistema ainda não aplica:
/// decisão por unanimidade e voto por questão do gabarito. Vale só para quem julga recurso, pelo
/// papel da banca ou por ter avaliado o item; a mesma forma em banca que só avalia é aceita. É o único lugar da recusa: cada
/// uma sai quando o julgamento passar a aplicar a forma correspondente.
/// </summary>
internal static class VotacaoDoRecursoAindaNaoAceita
{
    internal static IReadOnlyList<FieldError> Causas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        IReadOnlyList<QuemJulgaORecurso.ItemJulgado> itens = QuemJulgaORecurso.Itens(cronograma, etapas);
        IReadOnlySet<BancaDeclarada> avaliadorasQueJulgam = QuemJulgaORecurso.AvaliadorasQueJulgam(itens);

        return
        [
            .. DasFases(cronograma, avaliadorasQueJulgam),
            .. DasEtapas(etapas, avaliadorasQueJulgam),
            .. DoGabarito(itens),
        ];
    }

    private static IEnumerable<FieldError> DasFases(CronogramaDoProcesso cronograma, IReadOnlySet<BancaDeclarada> avaliadorasQueJulgam) =>
        cronograma.Fases.SelectMany((fase, posicao) => fase.Bancas.Declaradas
            .SelectMany(banca => DaBanca(banca, $"fase {fase.Citacao}", avaliadorasQueJulgam)
                .Select(erro => CronogramaDoProcesso.NaFase(posicao, $"{FaseDeclarada.ListaDasBancasRequeridas}[{banca.Posicao}]", erro))));

    private static IEnumerable<FieldError> DasEtapas(EtapasDoProcesso etapas, IReadOnlySet<BancaDeclarada> avaliadorasQueJulgam) =>
        etapas.Etapas.SelectMany((etapa, posicao) => etapa.Bancas.Declaradas
            .SelectMany(banca => DaBanca(banca, ConferenciaDasBancas.EtapaNaPosicao(posicao), avaliadorasQueJulgam)
                .Select(erro => EtapasDoProcesso.NaEtapa(posicao, $"{EtapaDeclarada.ListaDasBancas}[{banca.Posicao}]", erro))));

    private static IEnumerable<DomainError> DaBanca(BancaDeclarada banca, string onde, IReadOnlySet<BancaDeclarada> avaliadorasQueJulgam)
    {
        if (banca.Regra is not { } regra || !(banca.Tipo.JulgaRecurso || avaliadorasQueJulgam.Contains(banca))) { yield break; }
        if (regra.Criterio == CriterioDeVotacao.Unanimidade)
        {
            yield return Recusa($"A banca '{banca.Citacao}' da {onde} julga recurso e declara decisão por unanimidade, que o julgamento do recurso ainda não aplica. Declare maioria simples ou maioria absoluta.");
        }
    }

    private static IEnumerable<FieldError> DoGabarito(IEnumerable<QuemJulgaORecurso.ItemJulgado> itens) =>
        itens.Where(static item => item.Procedimento?.TipoDeDecisao == TipoMotivoDeDecisao.GabaritoDaProva)
            .Select(static item => item.Recurso.NasBancas(Recusa(
                $"O recurso contra o gabarito da prova, na {item.Recurso.Onde}, ainda não é aceito: o julgamento não vota questão por questão. Retire o gabarito da prova dos tipos de decisão que o recurso contesta.")))
            .Distinct();

    private static DomainError Recusa(string mensagem) => new(BancaErrorCodes.VotacaoDoRecursoAindaNaoAceita, mensagem);
}
