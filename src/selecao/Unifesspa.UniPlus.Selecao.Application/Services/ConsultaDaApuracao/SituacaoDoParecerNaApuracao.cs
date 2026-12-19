namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDoParecerNaApuracao
{
    [CodigoDeContrato("SEM_PARECER", "Sem parecer")]
    SemParecer,
    [CodigoDeContrato("COM_PARECER", "Com parecer")]
    ComParecer,
}
