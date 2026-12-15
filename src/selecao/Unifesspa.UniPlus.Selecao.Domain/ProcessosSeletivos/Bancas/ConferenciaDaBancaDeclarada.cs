namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As modalidades e os itens de conferência declarados para uma banca identificada pela chave local.</summary>
public sealed record ConferenciaDaBancaDeclarada(
    ChaveLocal Chave, IReadOnlyList<ModalidadeDaConvocacaoCopiada>? Modalidades, IReadOnlyList<ItemDeConferencia> Itens)
{
    internal FiltroDeModalidades Filtro => FiltroDeModalidades.De(Modalidades is not null, Modalidades ?? []);
}
