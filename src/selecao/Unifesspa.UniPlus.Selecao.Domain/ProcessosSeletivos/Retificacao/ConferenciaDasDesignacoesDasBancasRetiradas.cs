namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>Impede a retirada de bancas que têm designação de pessoa.</summary>
public static class ConferenciaDasDesignacoesDasBancasRetiradas
{
    public static IReadOnlyList<FieldError> Conferir(IEnumerable<BancaRetirada> retiradas, DadosDaExecucao dados)
    {
        ArgumentNullException.ThrowIfNull(retiradas);
        ArgumentNullException.ThrowIfNull(dados);
        return Conferir(retiradas, dados.BancasComDesignacaoRegistrada, dados.BancasComDesignacaoEmMontagem);
    }

    public static IReadOnlyList<FieldError> Conferir(IEnumerable<BancaRetirada> retiradas, IReadOnlySet<Guid> registradas, IReadOnlySet<Guid> emMontagem)
    {
        ArgumentNullException.ThrowIfNull(retiradas);
        ArgumentNullException.ThrowIfNull(registradas);
        ArgumentNullException.ThrowIfNull(emMontagem);
        return [.. retiradas.Where(banca => registradas.Contains(banca.Id) || emMontagem.Contains(banca.Id))
            .Select(banca => Recusa(banca, registradas, emMontagem))];
    }

    private static FieldError Recusa(BancaRetirada banca, IReadOnlySet<Guid> registradas, IReadOnlySet<Guid> emMontagem)
    {
        bool registrada = registradas.Contains(banca.Id);
        bool montagem = emMontagem.Contains(banca.Id);
        string designacoes = registrada && montagem ? "designação registrada vigente ou futura e designação em montagem"
            : registrada ? "designação registrada vigente ou futura" : "designação em montagem";
        return new FieldError(banca.Ponteiro, new DomainError(RetificacaoErrorCodes.BancaComDesignacaoNaoSai,
            $"A {banca.Citacao} não pode ser retirada, pois possui {designacoes}."));
    }
}
