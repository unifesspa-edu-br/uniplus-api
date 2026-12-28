namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record AlterarPortariaCommand(Guid ProcessoId, Guid PortariaId, DadosDaPortaria Dados, PrecondicaoIfMatch Precondicao)
    : ICommand<Result<RevisaoDoRegistro>>;
