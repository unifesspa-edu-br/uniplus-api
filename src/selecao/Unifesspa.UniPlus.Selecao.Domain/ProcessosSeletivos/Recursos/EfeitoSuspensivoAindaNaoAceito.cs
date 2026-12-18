namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Recusa transitória da ADR-0177, até a api#1120: a suspensão das fases posteriores e dos atos que não podem ser desfeitos
/// ainda não existe no sistema, então a configuração que declara um recurso com efeito suspensivo não é aceita, na publicação
/// e na retificação. É o único lugar da recusa: ao chegar a suspensão, este tipo, a chamada dele na conferência dos recursos e
/// no painel de conformidade, o código de erro e a descrição pública saem juntos.
/// </summary>
internal static class EfeitoSuspensivoAindaNaoAceito
{
    internal static IReadOnlyList<FieldError> Causas(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return
        [
            .. configuracao.Origem.NaOrdemDeOrigem("etapas", configuracao.Avaliacao.Etapas.Count).SelectMany(posicao => DaEtapa(configuracao, posicao)),
            .. configuracao.Origem.NaOrdemDeOrigem("fases", configuracao.Cronograma.CronogramaFases.Count).SelectMany(posicao => DaFase(configuracao, posicao)),
        ];
    }

    private static IEnumerable<FieldError> DaEtapa(ConfiguracaoDeclarada configuracao, int posicao)
    {
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas[posicao];
        string lista = $"etapas[{posicao}].recursos";

        return configuracao.Origem.NaOrdemDeOrigem(lista, etapa.Recursos.Count)
            .Where(indice => TemEfeito(etapa.Recursos.ElementAt(indice).Parametros.EfeitoSuspensivo))
            .Select(indice => Recusa($"{lista}[{indice}].efeitoSuspensivo", "O recurso da etapa"));
    }

    private static IEnumerable<FieldError> DaFase(ConfiguracaoDeclarada configuracao, int posicao)
    {
        string campo = $"fases[{posicao}].regraRecurso";

        return configuracao.Cronograma.CronogramaFases[posicao].RegraRecurso is { } regra
            && !configuracao.Origem.TemParteRecusadaEm(campo)
            && TemEfeito(regra.Parametros.EfeitoSuspensivo)
                ? [Recusa($"{campo}.efeitoSuspensivo", "O recurso da fase")]
                : [];
    }

    // Só as opções que suspendem alguma coisa dependem da suspensão; "sem efeito suspensivo" é aceita.
    private static bool TemEfeito(EfeitoSuspensivo efeito) =>
        efeito is EfeitoSuspensivo.ParaTodosOsRecursos or EfeitoSuspensivo.UnidadeDecideEmCadaRecurso;

    private static FieldError Recusa(string campo, string quem) => new(campo, new DomainError(
        EfeitoSuspensivoErrorCodes.AindaNaoAceito,
        $"{quem} declara efeito suspensivo, que ainda não é aceito: o sistema ainda não suspende as fases seguintes nem os atos que não podem ser desfeitos. Declare \"sem efeito suspensivo\" neste recurso."));
}
