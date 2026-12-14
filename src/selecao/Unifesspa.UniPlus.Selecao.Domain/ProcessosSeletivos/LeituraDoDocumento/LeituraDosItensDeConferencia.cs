namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os itens de conferência que o documento declara numa banca.
/// Sem itens, o valor é nulo; as recusas da chave, e do texto de cada item ficam na parte da banca.
/// </summary>
internal static class LeituraDosItensDeConferencia
{
    internal static ValorLido<IReadOnlyList<ItemDeConferencia>?> Ler(
        BancaNoDocumento banca, string lista)
    {
        if (banca.ItensDeConferencia is null)
        {
            return new(null, []);
        }

        Kernel.Results.Result<IReadOnlyList<ItemDeConferencia>> resolvidos = ItensDeConferenciaDaBanca.Resolver(
            banca.ItensDeConferencia, $"{lista}[{banca.PosicaoNoDocumento}]");

        return new(
            resolvidos.Value,
            [.. resolvidos.Errors.Select(erro => new RecusaDaParte(lista, erro.Field!, banca.PosicaoNoDocumento, banca.Chave, erro.Error))]);
    }
}
