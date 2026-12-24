namespace Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Define quanto dura cada entrevista de uma análise.</summary>
/// <param name="Lugar">A análise.</param>
/// <param name="Minutos">A duração em minutos; nula quando não foi informada.</param>
/// <param name="Precondicao">A revisão que a unidade leu antes de mudar.</param>
public sealed record DefinirDuracaoDaEntrevistaCommand(
    LugarDaAnalise Lugar, int? Minutos, PrecondicaoIfMatch Precondicao) : ICommand<Result<RevisaoDoRegistro>>;
