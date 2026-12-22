namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

public sealed class DistribuicaoDasBancasDoDocumentoLidaTests
{
    [Fact]
    public void De_BancaDaFaseComDistribuicao_CopiaOsTresValores()
    {
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"FASE","bancasRequeridas":[{"chave":"banca","tipoBancaCodigo":"BANCA","limiteDeCadastrosPorAvaliador":12,"formaDeAtribuicaoAosAvaliadores":"MANUAL","criterioDeAtribuicaoDoRecurso":"SEM_PREFERENCIA"}]}]}}""")!.AsObject();

        BancaNoDocumento banca = DeclaracoesDoDocumentoLidas.De(documento).Fases.Single().Bancas.Single();

        (banca.LimiteDeCadastrosPorAvaliador, banca.FormaDeAtribuicaoAosAvaliadores).Should().Be((12m, "MANUAL"));
        banca.CriterioDeAtribuicaoDoRecurso.Should().Be("SEM_PREFERENCIA");
    }

    [Fact]
    public void De_BancaSemDistribuicao_LeAusente()
    {
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"FASE","bancasRequeridas":[{"chave":"banca","tipoBancaCodigo":"BANCA"}]}]}}""")!.AsObject();

        BancaNoDocumento banca = DeclaracoesDoDocumentoLidas.De(documento).Fases.Single().Bancas.Single();

        (banca.LimiteDeCadastrosPorAvaliador, banca.FormaDeAtribuicaoAosAvaliadores).Should().Be((null, null));
        banca.CriterioDeAtribuicaoDoRecurso.Should().BeNull();
    }

    [Fact]
    public void De_LimiteComFracaoOuForaDoInteiro_SegueComoNumeroParaODominioRecusar()
    {
        JsonObject documento = JsonNode.Parse("""{"cronograma":{"fases":[{"chave":"fase","tipoFaseCodigo":"FASE","bancasRequeridas":[{"chave":"banca","tipoBancaCodigo":"BANCA","limiteDeCadastrosPorAvaliador":1.5}]}]}}""")!.AsObject();

        DeclaracoesDoDocumentoLidas.De(documento).Fases.Single().Bancas.Single().LimiteDeCadastrosPorAvaliador.Should().Be(1.5m);
    }
}
