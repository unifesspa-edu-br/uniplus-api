namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDoRemanejamentoPublicadoTests
{
    private static ConfiguracaoCascataRemanejamento RemanejamentoAntigo() => ConfiguracaoCascataRemanejamento.Criar(
        ReferenciaRegra.De("REGRA", "v1", new string('a', 64)), "AC",
        [Destino("LB_PPI", 2, "LB_EP"), Destino("LB_PPI", 1, "LB_Q"), Destino("LI_PPI", 1, "LI_Q")]).Value!;

    private static DestinoRemanejamento Destino(string origem, int ordem, string destino) =>
        DestinoRemanejamento.Criar(origem, ordem, destino).Value!;

    private static PreenchimentoDeclarado Documento(params LinhaDeclarada?[] linhas) => new(null, null, null, null, linhas);
    private static LinhaDeclarada Linha(string origem, params string?[] destinos) => new(origem, destinos);
    private static LinhaDeclarada LinhaIgual() => Linha("LB_PPI", "LB_Q", "LB_EP", "AC");
    private static LinhaDeclarada OutraLinhaIgual() => Linha("LI_PPI", "LI_Q", "AC");

    [Fact]
    public void Conferir_LinhasIguais_NaoRecusa() =>
        ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(), Documento(LinhaIgual(), OutraLinhaIgual())).Should().BeEmpty();

    [Theory]
    [InlineData("LB_EP", "LB_Q", "AC")]
    [InlineData("LB_Q", "LB_EP", null)]
    [InlineData("LB_Q", "LB_EP", "LI_Q")]
    public void Conferir_DestinosAlterados_RecusaNaLinha(string primeiro, string segundo, string? terceiro)
    {
        string?[] destinos = terceiro is null ? [primeiro, segundo] : [primeiro, segundo, terceiro, .. terceiro == "LI_Q" ? new[] { "AC" } : Array.Empty<string>()];
        IReadOnlyList<FieldError> recusas = ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(), Documento(OutraLinhaIgual(), Linha("LB_PPI", destinos)));
        recusas.Should().ContainSingle().Which.Field.Should().Be("preenchimentoDasVagas.quadroDeRemanejamento[1].destinos");
        recusas[0].Error.Code.Should().Be(RetificacaoErrorCodes.RemanejamentoPublicadoAlterado);
    }

    [Fact]
    public void Conferir_DestinoInvalido_NaoRecusaDivergencia() =>
        ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(), Documento(Linha("LB_PPI", "!"), OutraLinhaIgual())).Should().BeEmpty();

    [Fact]
    public void Conferir_OrigemAusente_RecusaNaLista() =>
        ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(), Documento(LinhaIgual())).Should().ContainSingle()
            .Which.Field.Should().Be("preenchimentoDasVagas.quadroDeRemanejamento");

    [Fact]
    public void Conferir_OrigemNova_NaoRecusa() =>
        ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(), Documento(LinhaIgual(), OutraLinhaIgual(), Linha("AC_PCD", "AC"))).Should().BeEmpty();

    [Fact]
    public void Conferir_RemanejamentoAntigoNulo_NaoRecusa() =>
        ConferenciaDoRemanejamentoPublicado.Conferir(null, Documento(LinhaIgual())).Should().BeEmpty();

    [Fact]
    public void Conferir_DocumentoSemLinhas_NaoRecusa() =>
        ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(), Documento()).Should().BeEmpty();

    [Fact]
    public void Conferir_VariasDivergencias_OrdenaPeloDocumentoAntesDasAusencias()
    {
        IReadOnlyList<FieldError> recusas = ConferenciaDoRemanejamentoPublicado.Conferir(RemanejamentoAntigo(), Documento(
            Linha("LI_PPI", "AC"), Linha("LB_PPI", "AC")));
        recusas.Select(recusa => recusa.Field).Should().Equal("preenchimentoDasVagas.quadroDeRemanejamento[0].destinos", "preenchimentoDasVagas.quadroDeRemanejamento[1].destinos");
    }
}
