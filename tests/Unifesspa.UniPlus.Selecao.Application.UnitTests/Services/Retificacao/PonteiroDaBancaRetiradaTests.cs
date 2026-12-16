namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class PonteiroDaBancaRetiradaTests
{
    [Theory]
    [InlineData(false, "/cronograma/fases", "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas")]
    [InlineData(true, "/etapas", "bancas", "/etapas/0/bancas")]
    public void Entre_DuasBancasRetiradas_ApontaALista(bool naEtapa, string bloco, string campo, string ponteiro)
    {
        string anterior = Documento(naEtapa, """[{"chave":"primeira"},{"chave":"segunda"},{"chave":"mantida"}]""");
        string enviado = Documento(naEtapa, """[{"chave":"mantida"}]""");
        AlteracoesDoDocumento alteracoes = DiferencasDoDocumento.Entre(JsonNode.Parse(anterior)!.AsObject(),
            JsonNode.Parse(enviado)!.AsObject(), new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        alteracoes.Itens.Should().Equal(Enumerable.Repeat(new AlteracoesDoDocumento.Alteracao(bloco, "lugar", campo, ponteiro, TipoDaAlteracao.ParteRetirada), 2));
    }

    private static string Documento(bool naEtapa, string bancas) => naEtapa
        ? $$$"""{"etapas":[{"chave":"lugar","bancas":{{{bancas}}}}]}"""
        : $$$"""{"cronograma":{"fases":[{"chave":"lugar","bancasRequeridas":{{{bancas}}}}]}}""";
}
