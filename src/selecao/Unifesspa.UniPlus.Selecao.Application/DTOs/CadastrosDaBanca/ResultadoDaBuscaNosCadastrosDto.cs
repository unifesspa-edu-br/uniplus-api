namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

/// <summary>Os cadastros da banca que a busca achou.</summary>
/// <param name="Itens">Até 100 cadastros, na mesma ordem da lista.</param>
/// <param name="HaMais">Se há outros além dos devolvidos; um texto mais específico os alcança.</param>
public sealed record ResultadoDaBuscaNosCadastrosDto(IReadOnlyList<CadastroDaBancaDto> Itens, bool HaMais);
