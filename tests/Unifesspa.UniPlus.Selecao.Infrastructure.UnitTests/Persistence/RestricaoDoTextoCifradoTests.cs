namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class RestricaoDoTextoCifradoTests
{
    [Fact]
    public void Tamanho_ComNomeDaColuna_DevolveCondicaoCompleta()
    {
        RestricaoDoTextoCifrado.Tamanho("conteudo_cifrado").Should().Be(
            $"octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= {TextoSensivelCifrado.TamanhoMaximoEmBytes}");
    }
}
