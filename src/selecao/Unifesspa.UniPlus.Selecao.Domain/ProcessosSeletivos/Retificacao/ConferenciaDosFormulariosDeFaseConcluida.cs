namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using FormularioLidoNoDocumento = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento.FormularioNoDocumento;

internal static class ConferenciaDosFormulariosDeFaseConcluida
{
    internal static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes,
        IReadOnlyList<FormularioLidoNoDocumento> formularios, AndamentoDasFases andamento) =>
        [.. alteracoes.Itens.Where(AlteracoesAceitasNaRetificacao.EnvioComOCadastroEmAnalise)
            .Where(alteracao => FaseConcluida(alteracao, formularios, andamento))
            .Select(static alteracao => new FieldError(alteracao.Ponteiro, new DomainError(
                RetificacaoErrorCodes.FaseConcluidaAlterada, "A opção de envio do formulário de fase concluída não pode ser alterada.")))];

    private static bool FaseConcluida(AlteracoesDoDocumento.Alteracao alteracao,
        IReadOnlyList<FormularioLidoNoDocumento> formularios, AndamentoDasFases andamento)
    {
        int posicao = int.Parse(PonteiroNoDocumento.SegmentosDoPonteiro(alteracao.Ponteiro)[1], CultureInfo.InvariantCulture);
        string? fase = formularios.FirstOrDefault(formulario => formulario.PosicaoNoDocumento == posicao)?.FaseChave;
        return andamento.FaseConcluida(null, fase);
    }
}
