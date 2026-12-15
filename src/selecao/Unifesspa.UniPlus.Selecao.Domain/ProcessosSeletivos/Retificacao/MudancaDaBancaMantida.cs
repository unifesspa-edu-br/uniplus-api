namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

internal sealed record MudancaDaBancaMantida(bool NaEtapa, string ChaveDoLugar, string ChaveDaBanca, string Ponteiro)
{
    internal static MudancaDaBancaMantida? De(AlteracoesDoDocumento.Alteracao alteracao)
    {
        if (alteracao.Tipo != TipoDaAlteracao.CampoAlterado || string.IsNullOrEmpty(alteracao.Chave) || alteracao.Campo is null)
            return null;

        string[] segmentos = alteracao.Campo.Split('/');
        bool naEtapa = alteracao.Bloco == "/etapas";
        bool naFase = alteracao.Bloco == "/cronograma/fases";
        if ((!naEtapa && !naFase) || segmentos is not [var lista, var chave, "regraDeDeliberacao", ..]
            || string.IsNullOrEmpty(chave) || lista != (naEtapa ? "bancas" : "bancasRequeridas"))
            return null;

        return new(naEtapa, alteracao.Chave, chave, alteracao.Ponteiro);
    }
}
