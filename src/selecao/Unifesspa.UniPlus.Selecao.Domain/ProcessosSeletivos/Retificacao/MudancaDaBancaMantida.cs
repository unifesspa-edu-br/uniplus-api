namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public enum AssuntoDaBancaMantida
{
    RegraDeDeliberacao,
    ItensDeConferencia,
    ImpedimentoDeQuemAvaliou,
    DeclaracoesDoRecurso,
    ModalidadesDaConvocacao,
}

public sealed record MudancaDaBancaMantida(LugarDaBanca Lugar, string ChaveDoLugar, string ChaveDaBanca, string Ponteiro, AssuntoDaBancaMantida Assunto)
{
    public static MudancaDaBancaMantida? De(AlteracoesDoDocumento.Alteracao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        if (string.IsNullOrEmpty(alteracao.Chave) || alteracao.Campo is null)
            return null;

        string[] segmentos = alteracao.Campo.Split('/');
        LugarDaBanca? lugar = AlteracoesDoDocumento.LugarDaBancaDaAlteracao(alteracao);
        if (lugar is null || segmentos is not [_, var chave, var campo, ..] || string.IsNullOrEmpty(chave))
            return null;

        AssuntoDaBancaMantida? assunto = AssuntoDa(campo, alteracao.Tipo);
        return assunto is null ? null : new(lugar.Value, alteracao.Chave, chave, PonteiroDoAssunto(alteracao.Ponteiro, assunto.Value), assunto.Value);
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
        _ => AssuntoDasDeclaracoesDaBanca(campo, tipo),
    };

    private static AssuntoDaBancaMantida? AssuntoDasDeclaracoesDaBanca(string campo, TipoDaAlteracao tipo) => (campo, tipo) switch
    {
        ("impedeQuemAvaliouDeJulgarORecurso", TipoDaAlteracao.CampoAlterado) => AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou,
        ("criterioDeAtribuicaoDoRecurso" or "presidenciaPodeRedesignarAnalise" or "presidenciaPodeRedesignarRecurso" or "bancaQueJulgaORecurso", TipoDaAlteracao.CampoAlterado) => AssuntoDaBancaMantida.DeclaracoesDoRecurso,
        _ => null,
    };
}
