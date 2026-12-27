namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Registra o reexame dos documentos que um recurso reenviou para a banca.</summary>
/// <param name="ProcessoSeletivoId">O processo do recurso.</param>
/// <param name="AtoAutorizado">A banca, na versão da configuração em que o acesso foi decidido.</param>
/// <param name="RecursoId">O recurso.</param>
/// <param name="Decisoes">A conclusão de cada documento, identificado como no cadastro.</param>
public sealed record ConcluirReexameDoRecursoCommand(
    Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid RecursoId, IReadOnlyList<DecisaoInformada> Decisoes)
    : ICommand<Result<ReexameConcluidoDto>>
{
    // A conclusão é dado protegido: a impressão padrão do comando a levaria aos logs.
    public override string ToString() => nameof(ConcluirReexameDoRecursoCommand);
}
