namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;

public sealed class RetificacaoNoDocumentoCongeladoTests
{
    private static readonly Guid AtoRetificado = new("3333aaaa-0000-4000-8000-000000000001");

    private static EntradaCanonicalizacao Entrada(params IdentidadeDoItemDoEdital[]? ciclosNovos) =>
        ExemploDeConfiguracao.Entrada() with
        {
            Retificacao = ciclosNovos is null ? null : new RetificacaoDoEdital(AtoRetificado, "Correção do prazo de recurso", ciclosNovos),
        };

    private static (JsonObject Documento, string Resumo) Congelar(EntradaCanonicalizacao entrada)
    {
        SnapshotCanonico snapshot = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada);
        return (JsonNode.Parse(snapshot.Bytes)!.AsObject(), PerfilCanonicoV1.Instancia.HashHex(snapshot.Bytes));
    }

    [Fact(DisplayName = "A primeira publicação não traz o bloco da retificação, e portanto nenhum ciclo novo")]
    public void Canonicalizar_PrimeiraPublicacao_SemBlocoDeRetificacao()
    {
        (JsonObject documento, _) = Congelar(Entrada(ciclosNovos: null));

        documento.ContainsKey("retificacao").Should().BeFalse();
    }

    [Fact(DisplayName = "A retificação sem ciclo novo grava a lista vazia dentro do bloco")]
    public void Canonicalizar_RetificacaoSemCiclo_GravaListaVazia()
    {
        (JsonObject documento, _) = Congelar(Entrada());

        documento["retificacao"]!["ciclosNovos"]!.AsArray().Should().BeEmpty();
    }

    [Fact(DisplayName = "O mesmo documento com ciclos novos diferentes tem resumo diferente")]
    public void Canonicalizar_CiclosDiferentes_ResumoDiferente()
    {
        IdentidadeDoItemDoEdital daFase = CronogramaComPreliminaresDeTeste.PreliminarDaFase(CronogramaComPreliminaresDeTeste.Fase());
        EntradaCanonicalizacao semCiclo = Entrada();
        EntradaCanonicalizacao comCiclo = semCiclo with { Retificacao = semCiclo.Retificacao! with { CiclosNovos = [daFase] } };

        (JsonObject documentoSem, string resumoSem) = Congelar(semCiclo);
        (JsonObject documentoCom, string resumoCom) = Congelar(comCiclo);

        resumoCom.Should().NotBe(resumoSem);
        documentoCom["retificacao"]!["ciclosNovos"]!.AsArray().Should().ContainSingle();
        documentoCom["retificacao"]!["ciclosNovos"]![0]!["lugar"]!["tipo"]!.GetValue<string>().Should().Be("FASE");
        documentoSem.ToJsonString().Should().NotBe(documentoCom.ToJsonString());
    }
}
