namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class DeclaracoesDoRecursoNosDocumentosPublicadosTests
{
    [Theory]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Comparar_CincoDeclaracoesAcrescentadas_AceitaAlteracoes(string processo)
    {
        string caminho = Path.Join(AppContext.BaseDirectory, "historicos-prd", $"{processo}-publicado-em-producao.exportacao.json");
        JsonObject anterior = JsonNode.Parse(File.ReadAllBytes(caminho))!.AsObject();
        JsonObject enviado = anterior.DeepClone().AsObject();
        AcrescentarDeclaracoes(enviado);
        AlteracoesDoDocumento alteracoes = DiferencasDoDocumento.Entre(anterior, enviado,
            new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        alteracoes.Itens.Should().HaveCount(5);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes).Should().BeEmpty();
    }

    private static void AcrescentarDeclaracoes(JsonObject documento)
    {
        documento["identificacao"]!["tipoDeAtoDeReferenciaDaAnalise"] = "RESULTADO";
        JsonObject banca = documento["cronograma"]!["fases"]!.AsArray()
            .SelectMany(fase => fase!["bancasRequeridas"]?.AsArray() ?? []).First()!.AsObject();
        banca["criterioDeAtribuicaoDoRecurso"] = "QUEM_AVALIOU";
        banca["presidenciaPodeRedesignarAnalise"] = true;
        banca["presidenciaPodeRedesignarRecurso"] = false;
        banca["bancaQueJulgaORecurso"] = "OUTRA_BANCA_DA_ANALISE";
    }
}
