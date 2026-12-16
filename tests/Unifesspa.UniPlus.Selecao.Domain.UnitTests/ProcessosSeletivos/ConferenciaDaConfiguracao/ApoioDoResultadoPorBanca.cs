namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDoResultadoPorBanca
{
    internal const string Ato = "RESULTADO_DA_ANALISE_DOCUMENTAL";
    internal const string PorBanca = "RESULTADO_POR_BANCA";
    internal static readonly string[] Bancas = ["cga_documental", "cga_documental_suplementar"];

    internal static ProdutoDaFase ProdutoDaFase(PapelDaPublicacaoPrevista papel, params string[] bancas)
    {
        ProdutoDaFase produto = global::Unifesspa.UniPlus.Selecao.Domain.Entities.ProdutoDaFase.Criar(Ato, papel);
        produto.DefinirBancasQuePublicam([.. bancas.Select(static b => ChaveLocal.Criar(b).Value)]);
        return produto;
    }

    internal static ProdutoDaEtapa ProdutoDaEtapa(string ato, PapelDaPublicacaoPrevista papel, params string[] bancas)
    {
        ProdutoDaEtapa produto = global::Unifesspa.UniPlus.Selecao.Domain.Entities.ProdutoDaEtapa.Criar(ato, papel);
        produto.DefinirBancasQuePublicam([.. bancas.Select(static b => ChaveLocal.Criar(b).Value)]);
        return produto;
    }

    internal static RegraRecursoFase Regra(Guid id, string? forma) => RegraRecursoFase.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormaDeAberturaDoRecurso = forma }, id).Value!;

    internal static RecursoDaEtapa Recurso(Guid id, string? forma) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormaDeAberturaDoRecurso = forma }, id).Value!;

    internal static FaseCronograma Fase(string codigo, string? forma, params ProdutoDaFase[] produtos) =>
        new ModeloDeFase(codigo, 1) { Produtos = produtos, RegraRecurso = Regra(produtos[0].Id, forma), Bancas = BancasDeclaradas() }.Criar();

    private static BancaRequerida[] BancasDeclaradas() =>
        [.. Bancas.Append("cga_outra").Select(static chave => BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar(chave).Value))];

    internal static EtapaProcesso Etapa(params ProdutoDaEtapa[] produtos) =>
        new ModeloDeEtapa("Análise documental") { Produtos = produtos, Recursos = [Recurso(produtos[0].Id, PorBanca)] }.Criar();

    internal static ConfiguracaoDeclarada Configuracao(FaseCronograma[] fases, EtapaProcesso[] etapas)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        CronogramaDeclarado cronograma = new(null, null, fases);
        AvaliacaoDeclarada avaliacao = new(etapas, original.Avaliacao.CriteriosDesempate, original.Avaliacao.Classificacao);
        return new(original.Identidade, cronograma, avaliacao, original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
    }
}
