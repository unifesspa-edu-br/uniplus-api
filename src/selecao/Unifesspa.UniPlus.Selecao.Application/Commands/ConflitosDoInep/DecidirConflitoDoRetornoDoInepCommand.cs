namespace Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

public sealed record DecidirConflitoDoRetornoDoInepCommand(Guid ProcessoSeletivoId, Guid EtapaProcessoId,
    string Edicao, AtoAutorizadoDaBanca AtoAutorizado, Guid OcorrenciaId, Guid OfertaCursoId,
    int NumeroDaLinha, string? Justificativa) : ICommand<Result<DecisaoVigenteDoConflitoDto>>
{
    // A justificativa é dado protegido: a impressão padrão do registro a levaria aos logs.
    public override string ToString() => nameof(DecidirConflitoDoRetornoDoInepCommand);
}
