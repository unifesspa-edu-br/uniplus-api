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
        return [.. retiradas.Where(banca => dados.BancasComDesignacaoRegistrada.Contains(banca.Id)
                || dados.BancasComDesignacaoEmMontagem.Contains(banca.Id))
            .Select(banca => Recusa(banca, dados))];
    }

    private static FieldError Recusa(BancaRetirada banca, DadosDaExecucao dados)
    {
        bool registrada = dados.BancasComDesignacaoRegistrada.Contains(banca.Id);
        bool montagem = dados.BancasComDesignacaoEmMontagem.Contains(banca.Id);
        string designacoes = registrada && montagem ? "designação registrada vigente ou futura e designação em montagem"
            : registrada ? "designação registrada vigente ou futura" : "designação em montagem";
        return new FieldError(banca.Ponteiro, new DomainError(RetificacaoErrorCodes.BancaComDesignacaoNaoSai,
            $"A banca de nome-chave '{ValorCitadoNaRecusa.De(banca.Banca.Valor)}' não pode ser retirada, pois possui {designacoes}."));
    }
}
