namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O julgamento em que a banca vai atuar e o ato em que o acesso dela foi decidido.</summary>
/// <param name="ProcessoSeletivoId">O processo seletivo.</param>
/// <param name="Ato">A banca e a versão da configuração em que o acesso foi decidido.</param>
/// <param name="JulgamentoId">O julgamento pedido.</param>
public sealed record AlvoDoAtoNoJulgamento(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca Ato, Guid JulgamentoId)
{
    internal Guid BancaId => Ato.Vinculos.BancaId;
}
