namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public enum AssuntoDaBancaMantida
{
    RegraDeDeliberacao,
    ItensDeConferencia,
    ImpedimentoDeQuemAvaliou,
}

public sealed record MudancaDaBancaMantida(bool NaEtapa, string ChaveDoLugar, string ChaveDaBanca, string Ponteiro, AssuntoDaBancaMantida Assunto)
{
    public static MudancaDaBancaMantida? De(AlteracoesDoDocumento.Alteracao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        if (string.IsNullOrEmpty(alteracao.Chave) || alteracao.Campo is null)
            return null;

        string[] segmentos = alteracao.Campo.Split('/');
        bool naEtapa = alteracao.Bloco == AlteracoesDoDocumento.BlocoDasEtapas;
        bool naFase = alteracao.Bloco == AlteracoesDoDocumento.BlocoDasFases;
        if ((!naEtapa && !naFase) || segmentos is not [var lista, var chave, var campo, ..]
            || string.IsNullOrEmpty(chave) || lista != (naEtapa ? "bancas" : "bancasRequeridas"))
            return null;

        AssuntoDaBancaMantida? assunto = AssuntoDa(campo, alteracao.Tipo);
        return assunto is null ? null : new(naEtapa, alteracao.Chave, chave, alteracao.Ponteiro, assunto.Value);
    }

    private static AssuntoDaBancaMantida? AssuntoDa(string campo, TipoDaAlteracao tipo) => (campo, tipo) switch
    {
        ("regraDeDeliberacao", TipoDaAlteracao.CampoAlterado) => AssuntoDaBancaMantida.RegraDeDeliberacao,
        ("itensDeConferencia", TipoDaAlteracao.CampoAlterado or TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteRetirada or TipoDaAlteracao.OrdemAlterada) => AssuntoDaBancaMantida.ItensDeConferencia,
        ("impedeQuemAvaliouDeJulgarORecurso", TipoDaAlteracao.CampoAlterado) => AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou,
        _ => null,
    };
}
