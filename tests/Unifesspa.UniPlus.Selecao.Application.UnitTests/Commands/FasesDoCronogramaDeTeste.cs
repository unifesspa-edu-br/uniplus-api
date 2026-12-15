namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que os testes do cronograma de fases declaram: os tipos de fase do cadastro, as entradas de fase
/// do payload, os tipos de ato do catálogo de Publicações e as regras do catálogo de regras.
/// </summary>
internal static class FasesDoCronogramaDeTeste
{
    public const string AtoDaClassificacao = "RESULTADO_CLASSIFICACAO";

    // A cópia sai sem bancas: criar a fase vincula cada banca a ela, e reaproveitar as da original mudaria a fase em edição.
    public static FaseCronograma CopiaDaFase(FaseCronograma fase) => FaseCronograma.Criar(
        ChaveLocal.Criar(fase.Chave.Valor).Value!,
        OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel),
        new PublicacoesDaFase(Produtos: [.. fase.Produtos], RegraRecurso: null), bancasRequeridas: []).Value!;

    public static TipoFaseView TipoFaseDoResultadoFinal() =>
        TipoFase("RESULTADO_FINAL", "Resultado Final");

    public static TipoFaseView TipoFaseRecorrivel() =>
        TipoFase("RESULTADO_PRELIMINAR", "Resultado preliminar");

    public static FaseCronogramaInput EntradaDaFase(Guid tipoFaseId) => new(
        Ordem: 1,
        TipoFaseId: tipoFaseId,
        Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        Fim: new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero),
        Produtos: [ProdutoDaClassificacao("DEFINITIVO")],
        BancasRequeridas: [],
        RegraRecurso: null)
    {
        NoMesmoMomentoDaAnterior = false,
    };

    public static FaseCronogramaInput PublicadaPelasBancas(this FaseCronogramaInput fase, IReadOnlyList<string>? chaves) =>
        fase with { Produtos = [ProdutoDaClassificacao("DEFINITIVO") with { BancasQuePublicamChaves = chaves is null ? null : [.. chaves] }] };

    public static ProdutoDaFaseInput ProdutoDaClassificacao(string? papel) => new(AtoDaClassificacao, papel);

    public static ProdutoDaFaseInput ProdutoDoComunicado(string? papel) => new("COMUNICADO", papel);

    public static ProdutoDaFaseInput[] ProdutosPreliminarEDefinitivo() =>
    [
        ProdutoDaClassificacao("PRELIMINAR"),
        ProdutoDaClassificacao("DEFINITIVO"),
    ];

    public static RegraRecursoFaseInput RecursoAncoradoNaClassificacao() => new(
        RegraCodigo: RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(),
        RegraVersao: "v1",
        PrazoValor: 48m,
        PrazoUnidade: "HORAS",
        AtoAncoraCodigo: AtoDaClassificacao,
        AdmiteInstanciaSuperior: false,
        PrazoSegundaInstanciaValor: null,
        PrazoSegundaInstanciaUnidade: null,
        EfeitoSuspensivo: "SEM_EFEITO_SUSPENSIVO",
        QuemPodeRecorrer: "TODOS_OS_PARTICIPANTES_DO_ATO",
        GuardaDaVaga: null);

    public static TipoAtoPublicadoView TipoAtoDaClassificacao() => new(
        AtoDaClassificacao, "Resultado da classificação",
        CongelaConfiguracao: false, UnicoPorObjeto: false, EfeitoIrreversivel: false, EhResultado: true);

    public static TipoAtoPublicadoView TipoAtoDoComunicado() => new(
        "COMUNICADO", "Comunicado",
        CongelaConfiguracao: false, UnicoPorObjeto: false, EfeitoIrreversivel: false, EhResultado: false);

    public static RegraCatalogo RegraDePrazoDeRecurso() =>
        RegraDoCatalogo(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), TipoRegra.RegraPrazoRecurso, "Lei 9.784/1999 art. 56");

    public static RegraCatalogo RegraDoProcedimentoDeRecalculo() =>
        RegraDoCatalogo(RegraDeProcedimentoDoRecurso.Recalculo.Codigo(), TipoRegra.RegraProcedimentoRecurso, "base legal");

    public static RegraCatalogo RegraDoFadaDeTeste() =>
        RegraDoCatalogo("FADA_MULTIPLICATIVO", TipoRegra.RegraFada, "base legal");

    private static TipoFaseView TipoFase(string codigo, string nome) => new(
        Guid.CreateVersion7(), codigo, nome, null,
        AgrupaEtapas: false, PermitePedidoDeReenvio: false, BaseLegal: null,
        ColetaInscricao: false, ColetaSolicitacaoIsencao: false, OrganizadaEmChamadas: false, OrigemData: "NO_EDITAL");

    private static RegraCatalogo RegraDoCatalogo(string codigo, TipoRegra tipo, string baseLegal) =>
        RegraCatalogo.Criar(
            codigo, "v1", tipo,
            JsonDocument.Parse("{}").RootElement, JsonDocument.Parse("[]").RootElement, baseLegal);
}
