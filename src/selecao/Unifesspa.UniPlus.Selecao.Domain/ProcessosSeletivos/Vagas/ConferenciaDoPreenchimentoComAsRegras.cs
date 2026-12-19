namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class ConferenciaDoPreenchimentoComAsRegras
{
    private const string CampoOcupacao = "regraDeOcupacao";
    private const string CampoQuadro = "regraDoQuadroDeRemanejamento";
    private const string CampoMomento = "regraDoMomentoDoRemanejamento";

    public static IReadOnlyList<FieldError> Conferir(PreenchimentoDeclarado declarado,
        ItensAceitosDoPreenchimento itens, bool temOfertaAberta)
    {
        ArgumentNullException.ThrowIfNull(declarado);
        ArgumentNullException.ThrowIfNull(itens);
        RegraDoCatalogoCitada? ocupacao = declarado.Ocupacao?.Encontrada;
        RegraDoCatalogoCitada? quadro = declarado.Quadro?.Encontrada;
        return [.. ConferirSemAsOfertas(declarado, itens),
            .. ConferirConjuntoAberto(ocupacao, quadro, temOfertaAberta)];
    }

    internal static IReadOnlyList<FieldError> ConferirSemAsOfertas(PreenchimentoDeclarado declarado, ItensAceitosDoPreenchimento itens) =>
        [.. ConferirRegras(declarado.Ocupacao, declarado.Quadro, declarado.Momento),
            .. ConferirConteudo(itens, declarado.Ocupacao?.Encontrada, declarado.Quadro?.Encontrada)];

    private static IEnumerable<FieldError> ConferirRegras(RegraCitada? ocupacao, RegraCitada? quadro, RegraCitada? momento) =>
        new[] { RecusaDaRegra(ocupacao, TipoRegra.RegraOcupacaoVagas, CampoOcupacao, "ocupação de vagas"),
            RecusaDaRegra(quadro, TipoRegra.RegraQuadroRemanejamento, CampoQuadro, "quadro de remanejamento"),
            RecusaDaRegra(momento, TipoRegra.RegraMomentoRemanejamento, CampoMomento, "momento do remanejamento") }.OfType<FieldError>();

    private static FieldError? RecusaDaRegra(RegraCitada? citada, TipoRegra tipo, string campo, string nome) =>
        citada is null ? null : citada.Encontrada is null ? Recusa(campo, PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, "A regra citada não existe no catálogo.")
        : citada.Encontrada.Tipo != tipo ? Recusa(campo, PreenchimentoDasVagasErrorCodes.RegraDeTipoDiferente, $"A regra citada não é de {nome}.") : null;

    private static IEnumerable<FieldError> ConferirConteudo(ItensAceitosDoPreenchimento preenchimento, RegraDoCatalogoCitada? ocupacao, RegraDoCatalogoCitada? quadro) =>
        [.. ConferirOrdem(preenchimento, ocupacao), .. ConferirLinhas(preenchimento, quadro)];

    private static IEnumerable<FieldError> ConferirOrdem(ItensAceitosDoPreenchimento preenchimento, RegraDoCatalogoCitada? regra)
    {
        IReadOnlyList<string>? ordem = regra?.Tipo == TipoRegra.RegraOcupacaoVagas
            ? DeclaracaoDoPreenchimentoNaRegra.OrdemDeOcupacao(regra.DeclaracaoDaRegra) : null;
        return preenchimento.OrdemCompleta && ordem is not null && !preenchimento.Ordem.Select(static p => p.Codigo).SequenceEqual(ordem, StringComparer.Ordinal)
            ? [Recusa("ordemDeOcupacao", PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra, "A ordem de ocupação diverge da regra escolhida.")] : [];
    }

    private static IEnumerable<FieldError> ConferirLinhas(ItensAceitosDoPreenchimento preenchimento, RegraDoCatalogoCitada? regra)
    {
        IReadOnlyList<LinhaDoQuadroDeRemanejamento>? esperadas = regra?.Tipo == TipoRegra.RegraQuadroRemanejamento
            ? DeclaracaoDoPreenchimentoNaRegra.QuadroDeRemanejamento(regra.DeclaracaoDaRegra) : null;
        if (esperadas is null) return [];
        return [.. preenchimento.Linhas.Where(linha => linha.Completa).Select(linha => RecusaDaLinha(linha, esperadas)).OfType<FieldError>(),
            .. esperadas.Where(e => preenchimento.QuadroCompleto && !preenchimento.Linhas.Any(l => l.Codigo == e.ModalidadeCodigo))
                .Select(static _ => RecusaLinha("quadroDeRemanejamento"))];
    }

    private static FieldError? RecusaDaLinha(LinhaAceita linha, IReadOnlyList<LinhaDoQuadroDeRemanejamento> esperadas)
    {
        LinhaDoQuadroDeRemanejamento? esperada = esperadas.FirstOrDefault(e => e.ModalidadeCodigo == linha.Codigo);
        return esperada is null || !linha.Destinos.Select(static d => d.Codigo).SequenceEqual(esperada.Destinos, StringComparer.Ordinal)
            ? RecusaLinha($"quadroDeRemanejamento[{linha.Indice}].destinos") : null;
    }

    internal static IEnumerable<FieldError> ConferirConjuntoAberto(PreenchimentoDeclarado declarado, bool temOfertaAberta) =>
        ConferirConjuntoAberto(declarado.Ocupacao?.Encontrada, declarado.Quadro?.Encontrada, temOfertaAberta);

    internal static IEnumerable<FieldError> ConferirConjuntoAberto(RegraDoCatalogoCitada? ocupacao, RegraDoCatalogoCitada? quadro, bool temOfertaAberta)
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
