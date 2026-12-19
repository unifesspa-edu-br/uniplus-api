namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class ConferenciaDoPreenchimentoComAsRegras
{
    private const string CampoOcupacao = "regraDeOcupacao";
    private const string CampoQuadro = "regraDoQuadroDeRemanejamento";

    public static IReadOnlyList<FieldError> Conferir(PreenchimentoDasVagas preenchimento,
        RegraCatalogo? ocupacao, RegraCatalogo? quadro, bool temOfertaAberta)
    {
        ArgumentNullException.ThrowIfNull(preenchimento);
        return [.. ConferirRegras(ocupacao, quadro), .. ConferirConteudo(preenchimento, ocupacao, quadro),
            .. ConferirConjuntoAberto(ocupacao, quadro, temOfertaAberta)];
    }

    private static IEnumerable<FieldError> ConferirRegras(RegraCatalogo? ocupacao, RegraCatalogo? quadro) =>
        new[] { RecusaDaRegra(ocupacao, TipoRegra.RegraOcupacaoVagas, CampoOcupacao, "ocupação de vagas"),
            RecusaDaRegra(quadro, TipoRegra.RegraQuadroRemanejamento, CampoQuadro, "quadro de remanejamento") }.OfType<FieldError>();

    private static FieldError? RecusaDaRegra(RegraCatalogo? regra, TipoRegra tipo, string campo, string nome) =>
        regra is null ? Recusa(campo, PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, "A regra citada não existe no catálogo.")
        : regra.Tipo != tipo ? Recusa(campo, PreenchimentoDasVagasErrorCodes.RegraDeTipoDiferente, $"A regra citada não é de {nome}.") : null;

    private static IEnumerable<FieldError> ConferirConteudo(PreenchimentoDasVagas preenchimento, RegraCatalogo? ocupacao, RegraCatalogo? quadro) =>
        [.. ConferirOrdem(preenchimento, ocupacao), .. ConferirLinhas(preenchimento, quadro)];

    private static IEnumerable<FieldError> ConferirOrdem(PreenchimentoDasVagas preenchimento, RegraCatalogo? regra)
    {
        IReadOnlyList<string>? ordem = regra?.Tipo == TipoRegra.RegraOcupacaoVagas
            ? DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(regra.DeclaracaoDaRegra) : null;
        return ordem is not null && !preenchimento.OrdemDeOcupacao.Select(static p => p.ModalidadeCodigo).SequenceEqual(ordem, StringComparer.Ordinal)
            ? [Recusa("ordemDeOcupacao", PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra, "A ordem de ocupação diverge da regra escolhida.")] : [];
    }

    private static IEnumerable<FieldError> ConferirLinhas(PreenchimentoDasVagas preenchimento, RegraCatalogo? regra)
    {
        IReadOnlyList<LinhaDoQuadroDeRemanejamento>? esperadas = regra?.Tipo == TipoRegra.RegraQuadroRemanejamento
            ? DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(regra.DeclaracaoDaRegra) : null;
        if (esperadas is null) return [];
        return [.. preenchimento.Linhas.Select((linha, indice) => RecusaDaLinha(linha, indice, esperadas)).OfType<FieldError>(),
            .. esperadas.Where(e => !preenchimento.Linhas.Any(l => l.ModalidadeCodigo == e.ModalidadeCodigo))
                .Select(static _ => RecusaLinha("quadroDeRemanejamento"))];
    }

    private static FieldError? RecusaDaLinha(LinhaDeRemanejamento linha, int indice, IReadOnlyList<LinhaDoQuadroDeRemanejamento> esperadas)
    {
        LinhaDoQuadroDeRemanejamento? esperada = esperadas.FirstOrDefault(e => e.ModalidadeCodigo == linha.ModalidadeCodigo);
        return esperada is null || !linha.Destinos.Select(static d => d.ModalidadeCodigo).SequenceEqual(esperada.Destinos, StringComparer.Ordinal)
            ? RecusaLinha($"quadroDeRemanejamento[{indice}].destinos") : null;
    }

    private static IEnumerable<FieldError> ConferirConjuntoAberto(RegraCatalogo? ocupacao, RegraCatalogo? quadro, bool temOfertaAberta)
    {
        if (temOfertaAberta) return [];
        return new[] {
            ocupacao?.Tipo == TipoRegra.RegraOcupacaoVagas && DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(ocupacao.DeclaracaoDaRegra) is null ? RecusaAberta(CampoOcupacao) : null,
            quadro?.Tipo == TipoRegra.RegraQuadroRemanejamento && DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(quadro.DeclaracaoDaRegra) is null ? RecusaAberta(CampoQuadro) : null,
        }.OfType<FieldError>();
    }

    private static FieldError RecusaLinha(string campo) => Recusa(campo, PreenchimentoDasVagasErrorCodes.LinhaDivergeDaRegra, "A linha do quadro de remanejamento diverge da regra escolhida.");
    private static FieldError RecusaAberta(string campo) => Recusa(campo, PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta, "A regra de conjunto aberto só vale em processo com oferta de distribuição sem conjunto fechado.");
    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
