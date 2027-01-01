namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

/// <summary>Confirma que o PDF assinado da lista chegou ao armazenamento e pede a verificação dele.</summary>
/// <param name="Lista">A chamada e o documento da rota.</param>
/// <param name="ArquivoId">O PDF da lista que recebe as assinaturas.</param>
/// <param name="AssinadoId">O envio do PDF assinado a confirmar.</param>
/// <param name="ETag">O identificador de versão devolvido pelo armazenamento ao receber o arquivo.</param>
public sealed record ConfirmarAssinadoDaListaCommand(
    ObterListaDaChamadaQuery Lista, Guid ArquivoId, Guid AssinadoId, string? ETag)
    : ICommand<Result<AssinadoDoResultadoDto>>;
