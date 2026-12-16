namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using System.Globalization;

internal sealed record MudancaDaBancaResponsavelDoProduto(bool NaEtapa, string ChaveDoLugar, int PosicaoDoProduto, string Ponteiro)
{
    internal static MudancaDaBancaResponsavelDoProduto? De(AlteracoesDoDocumento.Alteracao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        if (alteracao.Tipo != TipoDaAlteracao.CampoAlterado || string.IsNullOrEmpty(alteracao.Chave) || alteracao.Campo is null)
            return null;

        bool naEtapa = alteracao.Bloco == AlteracoesDoDocumento.BlocoDasEtapas;
        if ((!naEtapa && alteracao.Bloco != AlteracoesDoDocumento.BlocoDasFases)
            || alteracao.Campo.Split('/') is not ["publicacoesPrevistas", var posicao, "bancaResponsavelChave"]
            || !int.TryParse(posicao, NumberStyles.None, CultureInfo.InvariantCulture, out int posicaoDoProduto))
            return null;

        return new(naEtapa, alteracao.Chave, posicaoDoProduto, alteracao.Ponteiro);
    }
}
