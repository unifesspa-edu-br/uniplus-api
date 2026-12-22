namespace Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Os documentos que o edital exige diante das respostas que o dono do token tem na tela de um formulário de convocação.</summary>
public sealed record AvaliarFormularioDaConvocacaoQuery(
    Guid ProcessoSeletivoId, Guid ConvocacaoId, string FormularioCodigo, AvaliacaoDaConvocacaoRequest Request)
    : IQuery<Result<DocumentosDaInscricaoDto>>;
