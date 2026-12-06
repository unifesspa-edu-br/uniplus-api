namespace Unifesspa.UniPlus.Configuracao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SituacaoDoModeloDeDocumento
{
    [CodigoDeContrato("ATIVO", "Ativo")]
    Ativo = 1,
    [CodigoDeContrato("INATIVO", "Inativo")]
    Inativo = 2,
}
