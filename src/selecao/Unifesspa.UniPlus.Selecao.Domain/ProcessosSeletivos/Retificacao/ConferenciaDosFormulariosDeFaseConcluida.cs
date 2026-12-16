namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

internal static class ConferenciaDosFormulariosDeFaseConcluida
{
    internal static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes,
        IReadOnlyList<FormularioNoDocumento> enviados, IReadOnlyList<FormularioDeclarado> daBase, AndamentoDasFases andamento) =>
        [.. alteracoes.Itens.Where(Protegida).Where(a => FaseConcluida(a, enviados, daBase, andamento))
            .Select(static a => new FieldError(a.Ponteiro, new DomainError(RetificacaoErrorCodes.FaseConcluidaAlterada,
                $"O formulário '{a.Chave}' de fase concluída não pode ser incluído, retirado nem ter obrigatoriedade, fase ou opção de envio alterados."),
                Identificadores: AlteracoesAceitasNaRetificacao.IdentificadoresDoFormulario(a)))];

    private static bool Protegida(AlteracoesDoDocumento.Alteracao a) =>
        (a.Bloco == "/formularios" && a.Tipo is TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteIncluidaForaDoFim or TipoDaAlteracao.ParteRetirada)
        || FormulariosAceitosNaRetificacao.CampoDoFormulario(a, "obrigatorio")
        || FormulariosAceitosNaRetificacao.CampoDoFormulario(a, "faseChave")
        || FormulariosAceitosNaRetificacao.CampoDoFormulario(a, "permiteEnviarComOCadastroEmAnalise");

    private static bool FaseConcluida(AlteracoesDoDocumento.Alteracao a, IReadOnlyList<FormularioNoDocumento> enviados,
        IReadOnlyList<FormularioDeclarado> daBase, AndamentoDasFases andamento)
    {
        Guid? origem = a.Tipo is TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteIncluidaForaDoFim
            ? null : daBase.FirstOrDefault(f => f.Codigo.Valor == a.Chave)?.FaseId;
        IReadOnlyList<string> segmentos = PonteiroNoDocumento.SegmentosDoPonteiro(a.Ponteiro);
        string? destino = a.Tipo != TipoDaAlteracao.ParteRetirada && segmentos.Count > 1
            && int.TryParse(segmentos[1], NumberStyles.None, CultureInfo.InvariantCulture, out int posicao)
            ? enviados.FirstOrDefault(f => f.PosicaoNoDocumento == posicao)?.FaseChave : null;
        return andamento.FaseConcluida(origem, destino);
    }
}
