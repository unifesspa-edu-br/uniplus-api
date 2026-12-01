namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O corte da retificação: hoje ela aceita mudar só o início e o fim de fases e etapas que já existem, e as regras de prazo
/// julgam o que passa. Qualquer outra diferença é recusada, uma causa por ponteiro, no ponto do documento que a traz. A
/// justificativa de um motivo mantido conta como diferença: ela entra no resumo e é recusada aqui. O corte sai quando a
/// retificação passar a aplicar o documento inteiro.
/// </summary>
public static class AlteracoesAceitasNaRetificacao
{
    private const string BlocoDasFases = "/cronograma/fases";
    private const string BlocoDasEtapas = "/etapas";
    private const string Inicio = "inicio";
    private const string Fim = "fim";

    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);

        return
        [
            .. alteracoes.Itens
                .Where(static alteracao => !Aceita(alteracao))
                .DistinctBy(static alteracao => alteracao.Ponteiro, StringComparer.Ordinal)
                .Select(static alteracao => new FieldError(alteracao.Ponteiro, Recusa(alteracao))),
        ];
    }

    private static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Chave is not null
        && alteracao.Bloco is BlocoDasFases or BlocoDasEtapas
        && alteracao.Campo is Inicio or Fim;

    private static DomainError Recusa(AlteracoesDoDocumento.Alteracao alteracao) => new(
        RetificacaoErrorCodes.AlteracaoAindaNaoAceita,
        alteracao.Campo is null
            ? "A retificação ainda não aceita incluir, retirar nem reordenar partes da configuração: por enquanto, só o início e o fim das fases e das etapas podem mudar. "
              + "Mantenha neste ponto do documento o que a versão atual do processo traz e envie de novo."
            : "A retificação ainda não aceita mudar este valor: por enquanto, só o início e o fim das fases e das etapas podem mudar. "
              + "Mantenha neste ponto do documento o que a versão atual do processo traz e envie de novo.");
}
