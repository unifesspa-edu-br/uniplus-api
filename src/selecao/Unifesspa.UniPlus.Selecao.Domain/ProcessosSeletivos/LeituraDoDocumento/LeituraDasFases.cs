namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê as declarações de todas as fases, acumulando suas recusas, e adota as que têm tipo de fase.
/// A ordem soma a posição no documento à ordem inicial, preservando lacunas, e a origem liga as posições canônicas às posições de entrada.
/// </summary>
internal static class LeituraDasFases
{
    internal static FasesLidas Ler(IReadOnlyList<FaseNoDocumento> fases, CadastrosCitadosNoDocumento cadastros, int ordemInicial = 1,
        FasesLidas? existentes = null, IReadOnlyList<int>? posicoesExistentes = null, OrdensDasFasesDaRetificacao? ordens = null)
    {
        FaseLida[] lidas = [.. fases.Select((fase, indice) => LerFase(fase, cadastros, OrdemInicial(fase, indice, ordemInicial, posicoesExistentes, ordens)))];
        FasesLidas adotadas = NaOrdemDaConfiguracao(lidas, existentes, posicoesExistentes, ordens);
        FaseLida[] finais = [.. lidas.Select((lida, indice) => LerReferencia(lida, fases[indice], adotadas))];
        return NaOrdemDaConfiguracao(finais, existentes, posicoesExistentes, ordens) with { AssinantesDasFasesNaoAdotadas = AssinantesNaoAdotados(finais) };
    }

    private static int OrdemInicial(FaseNoDocumento fase, int indice, int inicial, IReadOnlyList<int>? posicoes, OrdensDasFasesDaRetificacao? ordens) =>
        ordens is not null && ordens.Novas.TryGetValue(fase.Chave, out int ordem)
            ? ordem - fase.PosicaoNoDocumento : posicoes is null ? inicial : inicial + indice - fase.PosicaoNoDocumento;

    private static IReadOnlyList<AssinantesDeFaseNaoAdotada> AssinantesNaoAdotados(IEnumerable<FaseLida> fases) =>
        [.. fases.Where(static fase => fase.Fase is null && fase.AssinantesNoDocumento is not null).Select(AssinantesDeFaseNaoAdotada.De)];

    private static FaseLida LerReferencia(FaseLida lida, FaseNoDocumento fase, FasesLidas adotadas)
    {
        ParteLida<ReferenciaTemporalDados> referencia = ReferenciaTemporalLida.Ler(fase.ReferenciaTemporalDosDados, adotadas, "referenciaTemporalDosDados");
        lida.Fase?.DefinirReferenciaTemporalDosDados(referencia.Valor);
        return lida with
        {
            Recusas = [.. lida.Recusas, .. referencia.Recusas.Select(e => new RecusaDaParte(
                "referenciaTemporalDosDados", e.Field ?? "referenciaTemporalDosDados", null, null, e.Error))],
        };
    }

    private static FaseLida LerFase(FaseNoDocumento fase, CadastrosCitadosNoDocumento cadastros, int ordemInicial)
    {
        DeclaracaoDaFaseLida declaracao = LerDeclaracao(fase, cadastros, ordemInicial);
        if (cadastros.TipoFase(fase.Referencias.TipoFaseCodigo) is not { } tipoDeFase)
        {
            return new(null, fase.PosicaoNoDocumento, fase.Chave, [TipoFaseNaoEncontrado(fase), .. declaracao.Recusas], ItensAdotadosDaFase.Nenhum) { AssinantesNoDocumento = fase.Assinantes };
        }

        FaseCronograma adotada = FaseCronograma.Adotar(ChaveLocal.Criar(fase.Chave).Value, tipoDeFase, declaracao.Cronograma, declaracao.Publicacoes, declaracao.Bancas, fase.Assinantes);
        return new(adotada, fase.PosicaoNoDocumento, fase.Chave, declaracao.Recusas, declaracao.Itens);
    }

    private static DeclaracaoDaFaseLida LerDeclaracao(FaseNoDocumento fase, CadastrosCitadosNoDocumento cadastros, int ordemInicial)
    {
        ValorLido<UnidadeResponsavelSnapshot?> unidade = LeituraDaUnidadeResponsavel.Ler(fase, cadastros);
        ValorLido<IReadOnlyList<(ProdutoDaFase Item, int PosicaoNoDocumento)>> produtos = LeituraDosProdutosDaFase.Ler(fase, cadastros);
        ValorLido<IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> bancas = LeituraDasBancasDaFase.Ler(fase.Bancas, cadastros);
        ValorLido<RegraDeRecursoLida> regra = LeituraDaRegraDeRecursoDaFase.Ler(fase, produtos, cadastros);
        ValorLido<RegraDeHomologacaoDasInscricoes?> homologacao = LeituraDaRegraDeHomologacaoDaFase.Ler(fase);

        return new(
            new(fase.PosicaoNoDocumento + ordemInicial, fase.Janela.Inicio, fase.Janela.Fim, unidade.Valor) { NoMesmoMomentoDaAnterior = fase.NoMesmoMomentoDaAnterior, EtapaDePreAnaliseChave = fase.EtapaDePreAnaliseChave },
            new([.. produtos.Valor.Select(static par => par.Item)], regra.Valor.Regra, fase.Publicacoes.TiposDeDecisao, homologacao.Valor),
            [.. bancas.Valor.Select(static par => par.Item)],
            new(produtos.Valor, bancas.Valor, regra.Valor.Procedimentos, regra.Valor.Informados),
            [.. unidade.Recusas, .. produtos.Recusas, .. bancas.Recusas, .. regra.Recusas, .. homologacao.Recusas]);
    }

    private static RecusaDaParte TipoFaseNaoEncontrado(FaseNoDocumento fase) => new(
        null,
        "tipoFaseId",
        fase.PosicaoNoDocumento,
        null,
        new DomainError(
            FaseCronogramaErrorCodes.TipoFaseNaoEncontrado,
            "O tipo de fase citado pela fase não existe no catálogo ou foi removido."));

    private static FasesLidas NaOrdemDaConfiguracao(FaseLida[] lidas, FasesLidas? existentes, IReadOnlyList<int>? posicoesExistentes, OrdensDasFasesDaRetificacao? ordens)
    {
        (FaseCronograma Fase, int Posicao)[] adotadas = [.. lidas.Where(static lida => lida.Fase is not null).Select(static lida => (lida.Fase!, lida.PosicaoNoDocumento))];
        IReadOnlyList<FaseCronograma> mantidas = existentes is null ? [] : existentes.Fases;
        (IReadOnlyList<FaseCronograma> Fases, IReadOnlyList<int> Posicoes)? alinhadas = ordens?.Alinhar(mantidas, adotadas);
        OrigemNoDocumento posicoes = alinhadas is null ? PosicoesDasInclusoes.Montar(CronogramaDoProcesso.ListaDasFases, adotadas, OrdemDaConfiguracao.Fases, posicoesExistentes)
            : OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal) { [CronogramaDoProcesso.ListaDasFases] = alinhadas.Value.Posicoes });

        return ReunirFases(lidas, existentes, adotadas, mantidas, alinhadas, posicoes);
    }

    private static FasesLidas ReunirFases(FaseLida[] lidas, FasesLidas? existentes, (FaseCronograma Fase, int Posicao)[] adotadas,
        IReadOnlyList<FaseCronograma> mantidas, (IReadOnlyList<FaseCronograma> Fases, IReadOnlyList<int> Posicoes)? alinhadas, OrigemNoDocumento posicoes)
    {
        Dictionary<string, string> codigoPelaChave = CodigoPelaChave(adotadas, existentes);
        return new(
            alinhadas?.Fases ?? [.. mantidas, .. OrdemDaConfiguracao.Fases(adotadas.Select(static par => par.Fase))],
            codigoPelaChave,
            ChavesDasPartesLidas.IdPelaChave(mantidas.Select(static fase => (fase.Chave.Valor, fase.Id)).Concat(adotadas.Select(static par => (par.Fase.Chave.Valor, par.Fase.Id)))),
            ChavesRecusadas(lidas, codigoPelaChave),
            OrigemDasFases(lidas, posicoes, alinhadas is null
                ? PartesRecusadasDasFases.PosicoesCanonicas(lidas, posicoes, mantidas.Count) : PosicoesPorOrigem(alinhadas.Value.Posicoes)))
        {
            ConferenciasDasBancas = new([.. lidas.Where(static lida => lida.Fase is not null).SelectMany(static lida => lida.Itens.Bancas.Select(static banca => banca.Conferencia))]),
        };
    }

    private static Dictionary<int, int> PosicoesPorOrigem(IReadOnlyList<int> finais) =>
        finais.Select(static (posicao, indice) => (posicao, indice)).ToDictionary(static par => par.posicao, static par => par.indice);

    private static OrigemNoDocumento OrigemDasFases(IReadOnlyList<FaseLida> lidas, OrigemNoDocumento posicoes, IReadOnlyDictionary<int, int> posicoesPorOrigem) =>
        OrigemNoDocumento.Reunir([posicoes, OrigemNoDocumento.SoComPartesRecusadas(PartesRecusadasDasFases.De(lidas, posicoes, posicoesPorOrigem)),
            .. ListasDasFases.Origens(lidas, posicoesPorOrigem)]);

    private static Dictionary<string, string> CodigoPelaChave(IEnumerable<(FaseCronograma Fase, int Posicao)> adotadas, FasesLidas? existentes)
    {
        Dictionary<string, string> codigoPelaChave = new(StringComparer.Ordinal);
        foreach ((FaseCronograma fase, _) in adotadas)
        {
            codigoPelaChave.TryAdd(fase.Chave.Valor, fase.Codigo);
        }

        if (existentes is not null)
        {
            foreach ((string chave, string codigo) in existentes.CodigoPelaChave)
            {
                codigoPelaChave.TryAdd(chave, codigo);
            }
        }
        return codigoPelaChave;
    }

    private static HashSet<string> ChavesRecusadas(IReadOnlyList<FaseLida> lidas, Dictionary<string, string> codigoPelaChave) => lidas
        .Where(static lida => lida.Fase is null)
        .Select(static lida => lida.Chave)
        .Where(chave => !codigoPelaChave.ContainsKey(chave))
        .ToHashSet(StringComparer.Ordinal);
}
