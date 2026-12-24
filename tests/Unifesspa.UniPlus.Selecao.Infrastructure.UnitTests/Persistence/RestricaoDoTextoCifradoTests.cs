namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class RestricaoDoTextoCifradoTests
{
    [Fact]
    public void Tamanho_SemLimiteInformado_UsaODasColunasDeQuinhentosCaracteres()
    {
        RestricaoDoTextoCifrado.Tamanho("conteudo_cifrado").Should().Be(
            "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 2800");
    }

    [Fact]
    public void Tamanho_ComLimiteInformado_UsaOInformado()
    {
        RestricaoDoTextoCifrado.Tamanho("conteudo_cifrado", TextoSensivelCifrado.TamanhoMaximoEmBytes).Should().Be(
            "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 10800");
    }

    [Fact]
    public void TamanhoDoLink_ExigeConteudoAteOMaximoDoLinkCifrado() =>
        RestricaoDoTextoCifrado.TamanhoDoLink("link_cifrado").Should()
            .Be($"octet_length(link_cifrado) > 0 AND octet_length(link_cifrado) <= {LinkDaSalaCifrado.TamanhoMaximoEmBytes}");
}
