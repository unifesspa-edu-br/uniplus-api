namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está o prazo de envio de um formulário no instante em que se pergunta.</summary>
public enum SituacaoDoPrazoDeEnvio
{
    [CodigoDeContrato("NAO_ABERTO", "Não aberto")]
    NaoAberto = 1,

    [CodigoDeContrato("ABERTO", "Aberto")]
    Aberto = 2,

    [CodigoDeContrato("ENCERRADO", "Encerrado")]
    Encerrado = 3,
}
