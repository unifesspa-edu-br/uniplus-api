namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

/// <summary>Inicia o envio de um PDF da lista da chamada com as assinaturas.</summary>
/// <param name="Lista">A chamada e o documento da rota.</param>
/// <param name="ArquivoId">O PDF da lista que recebe as assinaturas.</param>
public sealed record IniciarAssinadoDaListaCommand(ObterListaDaChamadaQuery Lista, Guid ArquivoId)
    : ICommand<Result<IniciarEnvioDoAssinadoDto>>;
