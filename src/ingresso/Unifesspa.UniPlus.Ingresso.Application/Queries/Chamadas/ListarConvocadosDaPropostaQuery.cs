namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Quem uma chamada ainda não publicada convocaria num curso.</summary>
public sealed record ListarConvocadosDaPropostaQuery(Guid ProcessoSeletivoId, Guid FaseId, int Numero, Guid OfertaCursoId)
    : IQuery<Result<ConvocadosDaPropostaDto>>;
