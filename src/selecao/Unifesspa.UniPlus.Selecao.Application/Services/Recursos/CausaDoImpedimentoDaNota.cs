namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public static class CausaDoImpedimentoDaNota
{
    public static CausaDaDecisaoPorAplicar De(DomainError impedimento)
    {
        ArgumentNullException.ThrowIfNull(impedimento);
        return string.Equals(impedimento.Code, JulgamentoDeRecursoErrorCodes.ConflitoDoInep, StringComparison.Ordinal)
            ? CausaDaDecisaoPorAplicar.ConflitoDoInep
            : CausaDaDecisaoPorAplicar.ConfiguracaoIndisponivel;
    }
}
