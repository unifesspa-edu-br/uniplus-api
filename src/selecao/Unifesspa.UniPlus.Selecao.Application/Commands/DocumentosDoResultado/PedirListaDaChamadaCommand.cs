namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Pede a geração da lista do resultado de uma chamada.</summary>
public sealed record PedirListaDaChamadaCommand(Guid ProcessoSeletivoId, Guid FaseId, Guid ChamadaId, Guid ProdutoId) : ICommand<Result<Guid>>;
