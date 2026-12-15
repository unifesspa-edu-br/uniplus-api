namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// O que a declaração de uma banca diz sobre as modalidades da convocação, já resolvido no cadastro: as que a própria banca
/// atende, nulas quando ela não declara o filtro, e os itens de conferência, vazios quando a banca os omite.
/// </summary>
internal sealed record CompetenciaDaBancaDeclarada(
    IReadOnlyList<ModalidadeDaConvocacaoCopiada>? Modalidades, IReadOnlyList<ItemDeConferencia> Itens)
{
    internal ConferenciaDaBancaDeclarada ComChave(ChaveLocal chave) => new(chave, Modalidades, Itens);

}
