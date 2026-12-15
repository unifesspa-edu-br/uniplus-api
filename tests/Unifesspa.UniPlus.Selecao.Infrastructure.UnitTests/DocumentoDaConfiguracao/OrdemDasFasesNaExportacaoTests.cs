namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A ordem de uma fase é a posição dela na lista exportada: o documento não repete a ordem como campo, e a fase de ordem menor
/// sai primeiro mesmo quando foi declarada depois.
/// </summary>
public sealed class OrdemDasFasesNaExportacaoTests
{
    [Fact(DisplayName = "As fases saem na ordem do cronograma, e não na ordem em que foram declaradas")]
    public void Exportar_FasesDeclaradasForaDeOrdem_SaemPelaOrdemDoCronograma()
    {
        JsonArray fases = FasesExportadas();

        fases.Select(static fase => fase!["chave"]!.GetValue<string>()).Should().Equal("primeira", "segunda");
    }

    [Fact(DisplayName = "A fase exportada não traz a propriedade ordem")]
    public void Exportar_Fases_NaoTrazemAPropriedadeOrdem()
    {
        JsonArray fases = FasesExportadas();

        fases.Should().HaveCount(2).And.OnlyContain(fase => !fase!.AsObject().ContainsKey("ordem"));
    }

    private static JsonArray FasesExportadas()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        entrada.Processo.DefinirCronogramaFases([Fase("segunda", "HOMOLOGACAO_INSCRICOES", ordem: 2, inicio: 1), Fase("primeira", "RESULTADO_FINAL", ordem: 1, inicio: 2)], [], new([]));
        entrada = entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { ["RESULTADO_CLASSIFICACAO"] = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false) }) };
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        SnapshotCanonico congelado = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);

        JsonObject documento = ApoioDaProjecaoDaVersaoPublicada.CriarProjecao()
            .Projetar(new(Guid.Empty, 1, DateTimeOffset.UnixEpoch, Encoding.UTF8.GetString(congelado.Bytes))).Value!;

        return documento["cronograma"]!["fases"]!.AsArray();
    }

    private static FaseCronograma Fase(string chave, string codigo, int ordem, int inicio) =>
        FaseCronograma.Criar(
            ChaveLocal.Criar(chave).Value!,
            OrigensDoTipoDeFaseDeTeste.Da(
                origemId: Guid.NewGuid(), codigo: codigo, origemData: OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false,
                coletaInscricao: false, coletaSolicitacaoIsencao: false).ComNome(codigo),
            new DecisoesDeCronogramaDaFase(
                Ordem: ordem, Inicio: new DateTimeOffset(2026, inicio, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, inicio, 20, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null),
            bancasRequeridas: []).Value!;
}
