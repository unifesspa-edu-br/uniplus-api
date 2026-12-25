namespace Unifesspa.UniPlus.Selecao.Application.Commands.ListaDeConferenciaDaAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Escolhe, no cadastro, a lista de conferência de uma análise.</summary>
/// <param name="Lugar">A análise.</param>
/// <param name="ListaDeConferenciaId">A lista escolhida; nula quando não foi informada.</param>
/// <param name="Precondicao">A revisão que a unidade leu antes de escolher.</param>
public sealed record EscolherListaDeConferenciaCommand(
    LugarDaAnalise Lugar, Guid? ListaDeConferenciaId, PrecondicaoIfMatch Precondicao) : ICommand<Result<RevisaoDoRegistro>>;
