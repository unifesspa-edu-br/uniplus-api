namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como as mensagens citam uma banca ainda não numerada: o rótulo do tipo e a posição entre as do mesmo tipo na lista enviada.</summary>
public static class CitacaoDaBancaNaLista
{
    /// <param name="tiposDaLista">O tipo de cada banca da lista, na ordem enviada.</param>
    /// <param name="indice">A posição da banca citada na lista, a partir de 0.</param>
    /// <param name="tipo">A cópia do tipo da banca; nula quando o cadastro não o tem, e então a citação usa a posição na lista.</param>
    public static string De<TTipo>(IReadOnlyList<TTipo> tiposDaLista, int indice, TipoDeBancaCopiado? tipo)
    {
        ArgumentNullException.ThrowIfNull(tiposDaLista);

        int posicaoNoTipo = tiposDaLista.Take(indice + 1).Count(candidato => EqualityComparer<TTipo>.Default.Equals(candidato, tiposDaLista[indice]));

        return tipo is null ? $"posição {indice + 1}" : $"{tipo.Codigo.Rotulo()} {posicaoNoTipo}";
    }
}
