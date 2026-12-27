namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Pedido de publicação do resultado definitivo de uma chamada.</summary>
public sealed record PublicarResultadoDefinitivoDaChamadaCommand(
    Guid ProcessoSeletivoId,
    Guid ChamadaId,
    Guid ProdutoId,
    string? Numero,
    DateOnly? DataDoAto,
    string? Assinante,
    Guid? DocumentoPrincipalId,
    bool PoliticaDeDivulgacaoConfirmada = false) : ICommand<Result<AtoPublicadoDto>>, IDadosDoResultadoDaChamada
{
    /// <summary>O resultado sai sem anexos.</summary>
    public IReadOnlyList<AnexoSolicitadoDoAto>? Anexos => [];

    /// <summary>O pedido não corrige outro ato.</summary>
    public Guid? AtoCorrigidoId => null;

    /// <summary>O pedido não tem motivo de correção.</summary>
    public string? MotivoDaCorrecao => null;
}
