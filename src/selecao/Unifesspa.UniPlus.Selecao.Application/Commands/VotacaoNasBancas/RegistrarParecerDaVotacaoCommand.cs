namespace Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>Registra o parecer sobre a votação que decidiu o cadastro.</summary>
public sealed record RegistrarParecerDaVotacaoCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao, int NumeroDaVotacao, ParecerFinalInformado Parecer)
    : ICommand<Result<ParecerDaVotacaoRegistradoDto>>
{
    // O parecer é dado protegido: a impressão padrão do comando o levaria aos logs.
    public override string ToString() => nameof(RegistrarParecerDaVotacaoCommand);
}
