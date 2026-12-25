namespace Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O vínculo ativo de graduação de quem uma chamada ainda não publicada convocaria num curso.</summary>
public sealed record ConsultarVinculosDaPropostaQuery(Guid ProcessoSeletivoId, Guid FaseId, int Numero, Guid OfertaCursoId)
    : IQuery<Result<VinculosDaPropostaDto>>;
