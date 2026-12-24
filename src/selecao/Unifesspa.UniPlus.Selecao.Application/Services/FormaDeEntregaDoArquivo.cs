namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O que o navegador faz com o arquivo que o endereço temporário entrega.</summary>
public enum FormaDeEntregaDoArquivo
{
    [CodigoDeContrato("PARA_BAIXAR", "Para baixar", Descricao = "O navegador baixa o arquivo.")]
    ParaBaixar,

    [CodigoDeContrato("PARA_VER", "Para ver", Descricao = "O navegador exibe PDF, JPEG e PNG; qualquer outro tipo é baixado.")]
    ParaVer,
}
