namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Domain.ValueObjects;

using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>Salva parte das marcações da lista de conferência de um cadastro, sem registrar nada.</summary>
public sealed record GravarRascunhoDaConferenciaCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao, string? VersaoDasMarcacoes, IReadOnlyList<MarcacaoInformada> Marcacoes,
    AlteracoesDaPreAnalise? DaPreAnalise = null)
    : ICommand<Result<RascunhoGravadoDto>>
{
    // As marcações e os pedidos são dado protegido: a impressão padrão do comando as levaria aos logs.
    public override string ToString() => nameof(GravarRascunhoDaConferenciaCommand);
}
