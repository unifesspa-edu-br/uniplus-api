namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public enum AssuntoDaBancaMantida
{
    RegraDeDeliberacao,
    ItensDeConferencia,
    ImpedimentoDeQuemAvaliou,
    ModalidadesDaConvocacao,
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
        return assunto is null ? null : new(naEtapa, alteracao.Chave, chave, PonteiroDoAssunto(alteracao.Ponteiro, assunto.Value), assunto.Value);
    }

    private static string PonteiroDoAssunto(string ponteiro, AssuntoDaBancaMantida assunto)
    {
        if (assunto != AssuntoDaBancaMantida.ModalidadesDaConvocacao) return ponteiro;
        const string campo = "/modalidadesDaConvocacao";
        int posicao = ponteiro.LastIndexOf(campo, StringComparison.Ordinal);
        return posicao < 0 ? ponteiro : ponteiro[..(posicao + campo.Length)];
    }

    private static AssuntoDaBancaMantida? AssuntoDa(string campo, TipoDaAlteracao tipo) => (campo, tipo) switch
    {
        ("modalidadesDaConvocacao", TipoDaAlteracao.CampoAlterado) => AssuntoDaBancaMantida.ModalidadesDaConvocacao,
        ("regraDeDeliberacao", TipoDaAlteracao.CampoAlterado) => AssuntoDaBancaMantida.RegraDeDeliberacao,
        ("itensDeConferencia", TipoDaAlteracao.CampoAlterado or TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteRetirada or TipoDaAlteracao.OrdemAlterada) => AssuntoDaBancaMantida.ItensDeConferencia,
        ("impedeQuemAvaliouDeJulgarORecurso", TipoDaAlteracao.CampoAlterado) => AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou,
        _ => null,
    };
}
