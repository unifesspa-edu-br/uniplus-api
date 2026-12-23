namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

public sealed class ItemDaAnaliseTests
{
    private static readonly Guid AvaliacaoId = Guid.Parse("01990000-0000-7000-8000-000000000001");
    private static readonly Guid ExigenciaId = Guid.Parse("01990000-0000-7000-8000-000000000011");

    [Fact]
    public void IdentificadorDe_MesmosDados_DevolveSempreOMesmo() =>
        ItemDaAnalise.IdentificadorDe(AvaliacaoId, ExigenciaId, "pessoa-1")
            .Should().Be(ItemDaAnalise.IdentificadorDe(AvaliacaoId, ExigenciaId, "pessoa-1"));

    // O identificador aparece na consulta do cadastro e fica nos pedidos gravados: o cálculo não pode mudar.
    [Theory]
    [InlineData("membro-1", "a8860d8f-6233-89ce-b4dd-313173f4eed9")]
    [InlineData(null, "5604cd80-9615-8b90-9730-5ecfa892dffd")]
    public void IdentificadorDe_DadosConhecidos_DevolveOValorEsperado(string? ocorrenciaId, string esperado) =>
        ItemDaAnalise.IdentificadorDe(
                Guid.Parse("0199a000-0000-7000-8000-000000000001"), Guid.Parse("0199a000-0000-7000-8000-000000000002"), ocorrenciaId)
            .Should().Be(Guid.Parse(esperado));

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("0")]
    [InlineData("pessoa-1")]
    public void IdentificadorDe_SemOcorrencia_DifereDeQualquerTexto(string ocorrenciaId) =>
        ItemDaAnalise.IdentificadorDe(AvaliacaoId, ExigenciaId, null)
            .Should().NotBe(ItemDaAnalise.IdentificadorDe(AvaliacaoId, ExigenciaId, ocorrenciaId));

    [Fact]
    public void IdentificadorDe_AvaliacaoExigenciaOuOcorrenciaDiferente_DevolveOutro()
    {
        Guid[] identificadores =
        [
            ItemDaAnalise.IdentificadorDe(AvaliacaoId, ExigenciaId, "pessoa-1"),
            ItemDaAnalise.IdentificadorDe(AvaliacaoId, ExigenciaId, "pessoa-2"),
            ItemDaAnalise.IdentificadorDe(AvaliacaoId, AvaliacaoId, "pessoa-1"),
            ItemDaAnalise.IdentificadorDe(ExigenciaId, ExigenciaId, "pessoa-1"),
            ItemDaAnalise.IdentificadorDe(ExigenciaId, AvaliacaoId, "pessoa-1"),
        ];

        identificadores.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void IdentificadorDe_QualquerItem_TemFormaDeUuidVersao8()
    {
        Guid identificador = ItemDaAnalise.IdentificadorDe(AvaliacaoId, ExigenciaId, "pessoa-1");

        identificador.Version.Should().Be(8);
        (identificador.Variant & 0xC).Should().Be(0x8);
    }
}
