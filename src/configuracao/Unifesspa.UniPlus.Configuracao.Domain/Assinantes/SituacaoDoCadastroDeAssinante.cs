namespace Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDoCadastroDeAssinante
{
    [CodigoDeContrato("ATIVA", "Ativa")]
    Ativa = 1,
    [CodigoDeContrato("INATIVA", "Inativa")]
    Inativa = 2,
}
