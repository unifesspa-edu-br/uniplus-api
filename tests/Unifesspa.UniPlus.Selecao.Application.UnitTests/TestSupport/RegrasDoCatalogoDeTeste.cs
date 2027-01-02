namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As regras que os processos de teste citam, criadas como o catálogo as cria. Quem monta um processo cita
/// <c>regra.Referencia()</c>, e o hash citado é o do catálogo por construção.
/// </summary>
internal static class RegrasDoCatalogoDeTeste
{
    public static RegraCatalogo ClassificacaoImportada { get; } =
        Criar(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), TipoRegra.RegraCalculo);

    public static RegraCatalogo MediaPonderada { get; } =
        Criar(RegraDeCalculoDaNota.MediaPonderada.Codigo(), TipoRegra.RegraCalculo);

    public static RegraCatalogo Truncar { get; } =
        Criar(RegraDeArredondamentoDaNota.Truncar.Codigo(), TipoRegra.RegraArredondamento);

    public static RegraCatalogo PrimeiraOpcaoPrioritaria { get; } =
        Criar(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), TipoRegra.RegraOrdemAlocacao);

    public static RegraCatalogo DistribuicaoInstitucional { get; } =
        Criar(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), TipoRegra.RegraDistribuicaoVagas);

    public static RegraCatalogo Ocupacao { get; } = RegrasDoPreenchimentoDeTeste.Ocupacao;

    public static RegraCatalogo Quadro { get; } = RegrasDoPreenchimentoDeTeste.Quadro;

    public static RegraCatalogo MaiorIdade { get; } =
        Criar(RegraDeDesempate.MaiorIdade.Codigo(), TipoRegra.CriterioDesempate);

    public static RegraCatalogo CondicaoSobreDado { get; } =
        Criar(RegraDeDesempate.CondicaoSobreDado.Codigo(), TipoRegra.CriterioDesempate);

    public static RegraCatalogo AvancaDataUtil { get; } =
        Criar(ConvencaoDeContagemDoPrazo.AvancaDataUtil.Codigo(), TipoRegra.ConvencaoContagemPrazo);

    public static RegraCatalogo PrazoContadoDaPublicacaoDoAto { get; } =
        Criar(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), TipoRegra.RegraPrazoRecurso);

    public static RegraCatalogo Recorrecao { get; } =
        Criar(RegraDeProcedimentoDoRecurso.Recorrecao.Codigo(), TipoRegra.RegraProcedimentoRecurso);

    public static RegraCatalogo FadaMultiplicativo { get; } =
        Criar(RegraDoFada.Multiplicativo.Codigo(), TipoRegra.RegraFada);

    public static IReadOnlyList<RegraCatalogo> Todas { get; } =
    [
        ClassificacaoImportada, MediaPonderada, Truncar, PrimeiraOpcaoPrioritaria, DistribuicaoInstitucional,
        Ocupacao, Quadro, RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraMomentoRemanejamento, 0), .. Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ProcessoSeletivoConformeBuilder.RegrasDeDuasModalidades,
        MaiorIdade, CondicaoSobreDado, AvancaDataUtil, PrazoContadoDaPublicacaoDoAto, Recorrecao, FadaMultiplicativo,
    ];

    private static RegraCatalogo Criar(string codigo, TipoRegra tipo)
    {
        using JsonDocument esquema = JsonDocument.Parse("{}");
        using JsonDocument invariantes = JsonDocument.Parse("[]");

        return RegraCatalogo.Criar(codigo, "v1", tipo, esquema.RootElement, invariantes.RootElement, "Regra de teste");
    }
}
