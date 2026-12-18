namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

public sealed class AtendimentoSemItemNoRegistroPublicadoTests
{
    [Fact]
    public void Gravar_ProcessoSemAtendimento_GravaOBlocoComAsTresListasVazias()
    {
        JsonObject atendimento = BlocoDoAtendimento(ExemploDeConfiguracao.EntradaSemAtendimento());

        atendimento["condicoes"]!.AsArray().Should().BeEmpty();
        atendimento["recursos"]!.AsArray().Should().BeEmpty();
        atendimento["tiposDeficiencia"]!.AsArray().Should().BeEmpty();
    }

    [Fact]
    public void Gravar_ProcessoSemAtendimento_GravaOMesmoBlocoDoAtendimentoSemItem()
    {
        JsonObject semAtendimento = BlocoDoAtendimento(ExemploDeConfiguracao.EntradaSemAtendimento());
        JsonObject semItem = BlocoDoAtendimento(ExemploDeConfiguracao.Entrada());

        JsonNode.DeepEquals(semAtendimento, semItem).Should().BeTrue();
    }

    [Fact]
    public void Ler_BlocoDoAtendimentoSemItem_ContinuaLegivel()
    {
        JsonObject conteudo = Conteudo(ExemploDeConfiguracao.EntradaSemAtendimento());
        LeitorEnvelope leitor = new();

        AtendimentoEspecializado? lido = LeituraDoAtendimento.LerAtendimento(leitor, conteudo);

        leitor.Falhou.Should().BeFalse();
        lido!.TemItemOfertado().Should().BeFalse();
    }

    private static JsonObject BlocoDoAtendimento(EntradaCanonicalizacao entrada) => Conteudo(entrada)["atendimento"]!.AsObject();

    private static JsonObject Conteudo(EntradaCanonicalizacao entrada) =>
        JsonNode.Parse(new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada).Bytes)!.AsObject();
}
