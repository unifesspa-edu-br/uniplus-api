namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

public sealed class OrigemNoDocumentoExigenciasDeixadasDeForaTests
{
    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(1, 0, true)]
    [InlineData(0, 0, false)]
    public void Reunir_ExigenciasDeixadasDeFora_SomaAsContagensDosBlocos(int doPrimeiro, int doSegundo, bool esperado)
    {
        OrigemNoDocumento resultado = OrigemNoDocumento.Reunir(
            [OrigemNoDocumento.DaLeituraDasExigencias(RegrasDeComprovacaoEnviadas.Nenhuma, doPrimeiro), OrigemNoDocumento.DaLeituraDasExigencias(RegrasDeComprovacaoEnviadas.Nenhuma, doSegundo)]);

        resultado.LeituraDeixouExigenciaDeFora.Should().Be(esperado);
    }

    [Fact]
    public void ComAsListasDaColeta_ExigenciaDeixadaDeFora_PreservaAContagem()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.DaLeituraDasExigencias(RegrasDeComprovacaoEnviadas.Nenhuma, 1);

        origem.ComAsListasDaColeta(new Dictionary<string, IReadOnlyList<int>>()).LeituraDeixouExigenciaDeFora.Should().BeTrue();
    }

    [Fact]
    public void ComParteRecusadaNaIdentificacao_ExigenciaDeixadaDeFora_PreservaAContagem()
    {
        OrigemNoDocumento origem = OrigemNoDocumento.DaLeituraDasExigencias(RegrasDeComprovacaoEnviadas.Nenhuma, 1);

        origem.ComParteRecusadaNaIdentificacao("identificacao.nome", new DomainError("codigo", "Mensagem fictícia"))
            .LeituraDeixouExigenciaDeFora.Should().BeTrue();
    }
}
