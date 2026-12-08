namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Identifica os grupos na lista que reúne itens e grupos.</summary>
public static class PosicaoDoGrupoNaEstrutura
{
    public static FieldError Traduzir(FieldError erro, int quantidadeDeItens)
    {
        ArgumentNullException.ThrowIfNull(erro);
        string? campo = erro.Field;
        if (campo is null || !campo.StartsWith("itens[", StringComparison.Ordinal))
        {
            return erro;
        }

        int fim = campo.IndexOf(']');
        if (fim < 6 || !int.TryParse(campo.AsSpan(6, fim - 6), NumberStyles.None, CultureInfo.InvariantCulture, out int indice) || indice < quantidadeDeItens)
        {
            return erro;
        }

        return erro with { Field = $"grupos[{indice - quantidadeDeItens}]{campo[(fim + 1)..]}" };
    }
}
