namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class DeclaracoesDasBancasDoDocumentoTests
{
    [Theory]
    [InlineData("QUEM_AVALIOU", "PROPRIA_BANCA", false)]
    [InlineData("SOMENTE_OUTRO_AVALIADOR", "OUTRA_BANCA_DA_ANALISE", true)]
    [InlineData("SEM_PREFERENCIA", "PROPRIA_BANCA", false)]
    public void De_DeclaracoesDaBanca_LeOsValores(string criterio, string julgamento, bool valor)
    {
        string banca = $$$"""{"chave":"b","tipoBancaCodigo":"BANCA","criterioDeAtribuicaoDoRecurso":"{{{criterio}}}","bancaQueJulgaORecurso":"{{{julgamento}}}","presidenciaPodeRedesignarAnalise":{{{valor.ToString().ToLowerInvariant()}}},"presidenciaPodeRedesignarRecurso":{{{valor.ToString().ToLowerInvariant()}}}}""";
        BancaNoDocumento lida = Ler(banca);
        (lida.CriterioDeAtribuicaoDoRecurso, lida.BancaQueJulgaORecurso).Should().Be((criterio, julgamento));
        (lida.PresidenciaPodeRedesignarAnalise, lida.PresidenciaPodeRedesignarRecurso).Should().Be((valor, valor));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"criterioDeAtribuicaoDoRecurso\":null,\"bancaQueJulgaORecurso\":null,\"presidenciaPodeRedesignarAnalise\":null,\"presidenciaPodeRedesignarRecurso\":null}")]
    public void De_DeclaracoesAusentesOuNulas_LeNulo(string banca)
    {
        BancaNoDocumento lida = Ler(banca);
        lida.CriterioDeAtribuicaoDoRecurso.Should().BeNull();
        lida.BancaQueJulgaORecurso.Should().BeNull();
        lida.PresidenciaPodeRedesignarAnalise.Should().BeNull();
        lida.PresidenciaPodeRedesignarRecurso.Should().BeNull();
    }

    private static BancaNoDocumento Ler(string banca) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(
        $$$"""{"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"FASE","bancasRequeridas":[{{{banca}}}]}]}}""")!.AsObject()).Fases.Single().Bancas.Single();
}
