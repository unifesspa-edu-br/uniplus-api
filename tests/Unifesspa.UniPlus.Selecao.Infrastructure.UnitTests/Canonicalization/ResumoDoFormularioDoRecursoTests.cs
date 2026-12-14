namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResumoDoFormularioDoRecursoTests
{
    [Fact]
    public void Canonicalizar_SomenteFormularioDoRecursoAlterado_MudaResumoDaConfiguracao()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        EtapaProcesso etapa = CronogramaComPreliminaresDeTeste.Etapa();
        entrada.Processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        Guid produto = etapa.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
        etapa.DefinirRecursos([Recurso(produto, "RECURSO_A")]).IsSuccess.Should().BeTrue();
        byte[] anterior = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada).Bytes;
        etapa.DefinirRecursos([Recurso(produto, "RECURSO_B")]).IsSuccess.Should().BeTrue();
        byte[] alterado = new SnapshotPublicacaoCanonicalizer().Canonicalizar(entrada).Bytes;
        HashCanonicalComputer.ComputeSha256Hex(alterado).Should().NotBe(HashCanonicalComputer.ComputeSha256Hex(anterior));
        SemCodigo(anterior).Should().Be(SemCodigo(alterado));
    }

    private static RecursoDaEtapa Recurso(Guid produto, string codigo) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = codigo }, produto).Value!;

    private static string SemCodigo(byte[] bytes)
    {
        JsonNode documento = JsonNode.Parse(bytes)!;
        documento["etapas"]![0]!["recursos"]![0]!["parametros"]!.AsObject().Remove("formularioCodigo");
        return documento.ToJsonString();
    }
}
