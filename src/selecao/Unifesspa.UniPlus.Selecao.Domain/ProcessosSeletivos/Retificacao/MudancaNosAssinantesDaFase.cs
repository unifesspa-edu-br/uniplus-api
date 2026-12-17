namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

internal sealed record MudancaNosAssinantesDaFase(string ChaveDaFase, string Ponteiro)
{
    internal static MudancaNosAssinantesDaFase? De(AlteracoesDoDocumento.Alteracao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        if (alteracao.Bloco != AlteracoesDoDocumento.BlocoDasFases || string.IsNullOrEmpty(alteracao.Chave)
            || alteracao.Tipo != TipoDaAlteracao.CampoAlterado || alteracao.Campo is null)
            return null;
        if (alteracao.Campo == "assinantes") return new(alteracao.Chave, alteracao.Ponteiro);
        if (alteracao.Campo.Split('/') is not ["assinantes", var indice]
            || !int.TryParse(indice, NumberStyles.None, CultureInfo.InvariantCulture, out _)) return null;
        return new(alteracao.Chave, alteracao.Ponteiro[..alteracao.Ponteiro.LastIndexOf('/')]);
    }
}
