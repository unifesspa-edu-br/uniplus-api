namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

internal static class FormulariosAceitosNaRetificacao
{
    internal static bool Aceita(AlteracoesDoDocumento.Alteracao a, IReadOnlyList<FormularioDeclarado>? daBase, IReadOnlySet<Guid>? fasesRetiradas) =>
        a.Bloco == "/formularios" && a.Chave is not null
        && ((a.Campo is null && a.Tipo == TipoDaAlteracao.ParteIncluida)
            || ((a.Tipo == TipoDaAlteracao.ParteRetirada || CampoDoFormulario(a, "obrigatorio"))
                && daBase?.Any(f => f.Codigo.Valor == a.Chave && (!f.Obrigatorio || RetiradoComAFase(a, f, fasesRetiradas))) == true));

    private static bool RetiradoComAFase(AlteracoesDoDocumento.Alteracao alteracao, FormularioDeclarado formulario, IReadOnlySet<Guid>? fasesRetiradas) =>
        alteracao.Tipo == TipoDaAlteracao.ParteRetirada && formulario.FaseId is Guid fase && fasesRetiradas?.Contains(fase) == true;

    internal static bool CampoDoFormulario(AlteracoesDoDocumento.Alteracao a, string campo) =>
        a.Tipo == TipoDaAlteracao.CampoAlterado
        && PonteiroNoDocumento.SegmentosDoPonteiro(a.Ponteiro) is ["formularios", var posicao, var nome]
        && nome == campo && int.TryParse(posicao, NumberStyles.None, CultureInfo.InvariantCulture, out _);

    internal static string? Orientacao(AlteracoesDoDocumento.Alteracao a) => a switch
    {
        { Bloco: "/formularios", Tipo: TipoDaAlteracao.ParteRetirada } => $"O formulário '{a.Chave}' é obrigatório e não pode ser retirado; só o facultativo pode.",
        { Bloco: "/formularios", Tipo: TipoDaAlteracao.ParteIncluidaForaDoFim } => "O formulário novo só pode ser incluído depois dos que continuam.",
        { Bloco: "/formularios", Tipo: TipoDaAlteracao.OrdemAlterada } => "A ordem dos formulários que continuam não pode mudar.",
        _ when CampoDoFormulario(a, "obrigatorio") => $"O formulário '{a.Chave}' é obrigatório e não passa a facultativo.",
        _ when CampoDoFormulario(a, "faseChave") => "O formulário não muda de fase: retire-o e inclua outro com outro código.",
        _ => null,
    };
}
