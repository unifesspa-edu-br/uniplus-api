namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;

/// <summary>Confere os prazos das partes ausentes da versão publicada. A regra para fase em andamento está pendente com o LT.</summary>
internal static class ConferenciaDasPartesNovasNoCronograma
{
    internal static IEnumerable<FieldError> Fases(IEnumerable<FaseCronograma> fases, AndamentoDasFases andamento) =>
        OrdemDaConfiguracao.Fases(fases)
            .Select(static (fase, posicao) => (Fase: fase, Posicao: posicao))
            .Where(par => !andamento.FasesDaBase.Any(fase => fase.Chave.Valor == par.Fase.Chave.Valor)
                && par.Fase.Inicio is { } inicio && inicio <= andamento.Dados.Instante)
            .Select(par => Recusa($"fases[{par.Posicao}].inicio", RetificacaoErrorCodes.FaseNovaJaIniciada,
                "A fase nova precisa começar depois do momento da retificação."));

    internal static IEnumerable<FieldError> Etapas(IEnumerable<EtapaProcesso> etapas, AndamentoDasFases andamento) =>
        OrdemDaConfiguracao.Etapas(etapas)
            .Select(static (etapa, posicao) => (Etapa: etapa, Posicao: posicao))
            .Where(par => !andamento.EtapasDaBase.Any(etapa => etapa.Chave.Valor == par.Etapa.Chave.Valor))
            .Select(par => RecusaDaEtapa(par.Etapa, par.Posicao, andamento))
            .OfType<FieldError>();

    private static FieldError? RecusaDaEtapa(EtapaProcesso etapa, int posicao, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = andamento.FasesDaBase.FirstOrDefault(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal));
        string? mensagem = fase is null ? null : andamento.Da(fase) switch
        {
            AndamentoDaFase.Concluida => "A etapa nova não pode entrar numa fase que já terminou.",
            AndamentoDaFase.EmAndamento => "A etapa nova não pode entrar numa fase que já está em andamento.",
            _ => null,
        };
        return mensagem is null ? null : Recusa($"etapas[{posicao}].faseCodigo", RetificacaoErrorCodes.EtapaNovaEmFaseIniciada, mensagem);
    }

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
