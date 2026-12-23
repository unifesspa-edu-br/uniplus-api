namespace Unifesspa.UniPlus.Ingresso.Domain.Interfaces;

using Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>Uma chamada publicada sem as convocações: só quantas são.</summary>
public sealed record ResumoDaChamada(
    Guid Id,
    int Numero,
    DateTimeOffset DataPublicacao,
    DateTimeOffset InicioDoEnvio,
    DateTimeOffset FimDoEnvio,
    int TotalDeConvocados);

/// <summary>Uma convocação como a chamada a mostra; a pessoa só aparece pelo identificador da inscrição.</summary>
public sealed record ConvocadoDaChamada : IIdentificavel
{
    public Guid Id { get; init; }
    public Guid InscricaoId { get; init; }
    public Guid OfertaCursoId { get; init; }
    public string CodigoDaOferta { get; init; } = string.Empty;
    public string NomeDoCurso { get; init; } = string.Empty;
    public string ModalidadeCodigo { get; init; } = string.Empty;
    public string ModalidadeNome { get; init; } = string.Empty;
    public int Posicao { get; init; }
    public StatusConvocacao Situacao { get; init; }
    public TipoDaConvocacao Tipo { get; init; }
}

/// <summary>Uma página de convocações, com os pontos de onde continuar para cada lado.</summary>
public sealed record PaginaDeConvocados(
    IReadOnlyList<ConvocadoDaChamada> Itens,
    (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo);

/// <summary>Leitura das chamadas de uma fase, sem carregar o agregado.</summary>
public interface IChamadasDaFaseReader
{
    /// <summary>As chamadas da fase, por número crescente.</summary>
    Task<IReadOnlyList<ResumoDaChamada>> ListarAsync(
        Guid processoSeletivoId, ChaveLocal faseChave, CancellationToken cancellationToken = default);

    /// <summary>A chamada da fase; nula quando a fase não a tem.</summary>
    Task<ResumoDaChamada?> ObterAsync(
        Guid chamadaId, Guid processoSeletivoId, ChaveLocal faseChave, CancellationToken cancellationToken = default);

    /// <summary>Os adiamentos do fim do envio, na ordem em que foram feitos.</summary>
    Task<IReadOnlyList<ProrrogacaoDaChamada>> ListarProrrogacoesAsync(Guid chamadaId, CancellationToken cancellationToken = default);

    /// <summary>Uma página das convocações, por código da oferta, modalidade, posição e identificador.</summary>
    Task<PaginaDeConvocados> ListarConvocadosAsync(
        Guid chamadaId,
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        CancellationToken cancellationToken = default);
}
