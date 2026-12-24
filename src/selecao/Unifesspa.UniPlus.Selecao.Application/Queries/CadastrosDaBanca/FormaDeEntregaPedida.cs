namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>A forma de entrega do arquivo como chega no pedido.</summary>
public static class FormaDeEntregaPedida
{
    /// <summary>Sem a forma, o arquivo é entregue para baixar. O código não cadastrado é recusado como valor inválido da requisição.</summary>
    public static Result<FormaDeEntregaDoArquivo> Ler(string? forma)
    {
        Result<FormaDeEntregaDoArquivo?> lida = FiltroPorCodigoPedido.Ler<FormaDeEntregaDoArquivo>(forma,
            new DomainError(InvalidRequestErrorCodes.InvalidValue, "A requisição traz o parâmetro 'forma' com um código não publicado."));
        return lida.IsFailure
            ? Result<FormaDeEntregaDoArquivo>.Failure(lida.Error!)
            : Result<FormaDeEntregaDoArquivo>.Success(lida.Value ?? FormaDeEntregaDoArquivo.ParaBaixar);
    }
}
