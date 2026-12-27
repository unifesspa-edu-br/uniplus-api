namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A homologação das inscrições que o processo publicável de teste declara na fase que publica o resultado: o tipo de
/// decisão, e a regra que aponta o resultado da fase e confirma o retorno do INEP, com o motivo desfavorável da condição.
/// </summary>
internal static class HomologacaoDasInscricoesDeTeste
{
    internal const string ResultadoDaFase = "RESULTADO_CLASSIFICACAO";
    internal const string FormularioDoRecurso = "RECURSO_RESULTADO";
    internal const string MotivoSemResultadoNoInep = "SEM_RESULTADO_INEP";
    internal const string CodigoDaConfirmacaoDoInep = "RESULTADO_NO_RETORNO_DO_INEP";

    /// <summary>O tipo de decisão que a fase que homologa declara produzir.</summary>
    internal static IReadOnlyList<string?> TiposDeDecisao { get; } = [TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo()];

    /// <summary>A regra que aponta o resultado e homologa a inscrição que tem resultado no retorno do INEP: só vale em processo com etapa de nota do ENEM.</summary>
    internal static RegraDeHomologacaoDasInscricoes Regra(string resultadoAtoCodigo = ResultadoDaFase, int edicaoDoExame = 2026) =>
        RegraDeHomologacaoDasInscricoes.Declarar(resultadoAtoCodigo, [Alternativa(ConfirmacaoDoInep(edicaoDoExame: edicaoDoExame))]);

    /// <summary>A regra que aponta o resultado e homologa toda inscrição enviada, sem condição: a que vale em processo sem etapa de nota do ENEM.</summary>
    internal static RegraDeHomologacaoDasInscricoes RegraSemCondicao(string resultadoAtoCodigo = ResultadoDaFase) =>
        RegraDeHomologacaoDasInscricoes.Declarar(resultadoAtoCodigo, []);

    /// <summary>
    /// As publicações da fase que publica o resultado definitivo e homologa as inscrições: o tipo de decisão e a regra que aponta
    /// o resultado dela.
    /// </summary>
    internal static PublicacoesDaFase PublicacoesDaFaseQueHomologa(
        IReadOnlyList<ProdutoDaFase>? produtos = null, RegraRecursoFase? regraRecurso = null, string resultado = ResultadoDaFase, int edicaoDoExame = 2026, bool comConfirmacaoDoInep = false, ReferenciaRegra? prazoDoCatalogo = null, ReferenciaRegra? procedimentoDoCatalogo = null)
    {
        if (produtos is null && regraRecurso is null)
        {
            return PublicacoesDaFaseQueHomologaComRecurso(resultado, prazoDoCatalogo, procedimentoDoCatalogo,
                FormularioDoRecurso, comConfirmacaoDoInep, edicaoDoExame);
        }

        return CriarPublicacoes(produtos, regraRecurso, resultado, edicaoDoExame, comConfirmacaoDoInep);
    }

    private static PublicacoesDaFase CriarPublicacoes(
        IReadOnlyList<ProdutoDaFase>? produtos, RegraRecursoFase? regraRecurso, string resultado, int edicaoDoExame, bool comConfirmacaoDoInep) =>
        new(
            produtos ?? [ProdutoDaFase.Criar(resultado, PapelDaPublicacaoPrevista.Definitivo)],
            regraRecurso,
            TiposDeDecisao,
            comConfirmacaoDoInep ? Regra(resultado, edicaoDoExame) : RegraSemCondicao(resultado));

    /// <summary>
    /// As publicações da fase que homologa as inscrições de quem importa os candidatos: o resultado preliminar e o definitivo, com a
    /// janela de recurso ancorada no preliminar e o procedimento da decisão de homologação.
    /// </summary>
    internal static PublicacoesDaFase PublicacoesDaFaseQueHomologaComRecurso(
        string resultado = ResultadoDaFase, ReferenciaRegra? prazoDoCatalogo = null, ReferenciaRegra? procedimentoDoCatalogo = null, string? formularioCodigo = null,
        bool comConfirmacaoDoInep = false, int edicaoDoExame = 2026, (IReadOnlyList<ProdutoDaFase>? Produtos, RegraRecursoFase? Regra) informados = default)
    {
        List<ProdutoDaFase> completos = [.. informados.Produtos ?? []];
        ProdutoDaFase preliminar = CompletarProdutos(completos, resultado);

        return CriarPublicacoes(
            completos,
            informados.Regra ?? RegraDeRecurso(preliminar.Id, prazoDoCatalogo, procedimentoDoCatalogo, formularioCodigo),
            resultado,
            edicaoDoExame,
            comConfirmacaoDoInep: comConfirmacaoDoInep);
    }

    private static ProdutoDaFase CompletarProdutos(List<ProdutoDaFase> produtos, string resultado)
    {
        ProdutoDaFase? preliminar = produtos.FirstOrDefault(p => p.AtoCodigo == resultado && p.Papel == PapelDaPublicacaoPrevista.Preliminar);
        if (preliminar is null)
        {
            preliminar = ProdutoDaFase.Criar(resultado, PapelDaPublicacaoPrevista.Preliminar);
            produtos.Add(preliminar);
        }
        if (!produtos.Any(p => p.AtoCodigo == resultado && p.Papel == PapelDaPublicacaoPrevista.Definitivo))
            produtos.Add(ProdutoDaFase.Criar(resultado, PapelDaPublicacaoPrevista.Definitivo));
        return preliminar;
    }

    /// <summary>A fase que homologa as inscrições de quem importa os candidatos, com o ciclo de recurso completo, na ordem dada.</summary>
    internal static FaseCronograma FaseQueHomologaComRecurso(int ordem, string codigo = "HOMOLOGACAO_DAS_INSCRICOES", string resultado = "RESULTADO_DA_HOMOLOGACAO", string? formularioCodigo = null, IReadOnlyList<BancaRequerida>? bancas = null) => FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(ordem, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        PublicacoesDaFaseQueHomologaComRecurso(resultado, formularioCodigo: formularioCodigo),
        bancasRequeridas: bancas ?? BancasDaFaseQueHomologaComRecurso()).Value!;

    /// <summary>
    /// As bancas da fase que homologa as inscrições de quem importa os candidatos: a de homologação das inscrições, a de importação
    /// de candidatos e a que julga o recurso.
    /// </summary>
    internal static IReadOnlyList<BancaRequerida> BancasDaFaseQueHomologaComRecurso() =>
        [BancasDeTeste.DaHomologacaoDasInscricoesDaFase(), BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDeCandidatos), BancasDeTeste.DeRecursosDaFase()];

    /// <summary>A janela de recurso ancorada no produto dado, com o procedimento da decisão de homologação.</summary>
    internal static RegraRecursoFase RegraDeRecurso(
        Guid produtoAncoraId, ReferenciaRegra? prazoDoCatalogo = null, ReferenciaRegra? procedimentoDoCatalogo = null, string? formularioCodigo = null) => RegraRecursoFase.Criar(
        prazoDoCatalogo ?? ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('d', 64)),
        ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = formularioCodigo },
        produtoAncoraId,
        ProcedimentosDaHomologacao(procedimentoDoCatalogo)).Value!;

    internal static ProcedimentosDeRecurso ProcedimentosDaHomologacao(ReferenciaRegra? procedimentoDoCatalogo = null) => ProcedimentosDeRecurso.De(
        [ProcedimentoDeRecursoDeclarado.De(
            TipoMotivoDeDecisao.HomologacaoDasInscricoes,
            alvo: null,
            procedimentoDoCatalogo ?? ReferenciaRegra.De(RegraDeProcedimentoDoRecurso.Recorrecao.Codigo(), "v1", new string('a', 64)))]);

    internal static CondicaoDeHomologacao ConfirmacaoDoInep(string motivo = MotivoSemResultadoNoInep, int edicaoDoExame = 2026) =>
        CondicaoDeHomologacao.Declarar(CodigoDaConfirmacaoDoInep, edicaoDoExame, motivo, enquadramento: null).Value!;

    internal static AlternativaDeCondicoes Alternativa(params CondicaoDeHomologacao[] condicoes) =>
        AlternativaDeCondicoes.Declarar(condicoes).Value!;
}
