namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;

/// <summary>Uma inscrição e o número dela, sem nenhum outro dado.</summary>
public sealed record InscricaoComNumero : IIdentificavel
{
    public Guid Id { get; init; }

    public string Numero { get; init; } = string.Empty;

    // O número da inscrição não vai para log pela representação em texto do registro.
    public override string ToString() => nameof(InscricaoComNumero);
}

/// <summary>De onde a página continua, para que lado e com quantos itens.</summary>
public sealed record PontoDaPagina(string? AfterSortKey, Guid? AfterId, int Limit, PaginationDirection Direction);

public sealed record PaginaDeInscricoesPorNumero(
    IReadOnlyList<InscricaoComNumero> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);

/// <summary>Leitura de inscrições já escolhidas, na ordem do número. Não confere acesso nem registra: quem chama faz as duas coisas.</summary>
public interface IInscricoesPorNumeroReader
{
    /// <summary>Uma página das inscrições informadas que são do processo.</summary>
    Task<PaginaDeInscricoesPorNumero> PaginarAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> inscricaoIds, PontoDaPagina ponto, CancellationToken cancellationToken);
}
