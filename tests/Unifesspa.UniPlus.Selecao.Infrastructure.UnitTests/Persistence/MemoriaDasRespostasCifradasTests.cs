namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class MemoriaDasRespostasCifradasTests
{
    [Theory]
    [InlineData("mesma")]
    [InlineData("memoria")]
    [InlineData("valor")]
    [InlineData("inscricao")]
    [InlineData("grupo")]
    [InlineData("membro")]
    [InlineData("posicao")]
    [InlineData("dado")]
    public async Task Gravar_IdentidadeOuValorDistinto_CifraApenasQuandoNecessario(string alteracao)
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(Encoding.UTF8.GetBytes("\"valor\""));
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(new byte[] { 9 });
        RespostasCifradasLidas memoria = new();
        RespostaDaInscricaoRecord original = Linha(Guid.NewGuid(), "RG_NUMERO", 0);
        JsonElement valor = await new ValorGravadoDaResposta(cifra, memoria).LerAsync(original, default, ("FAMILIA", "pessoa-1"));
        RespostaDaInscricaoRecord destino = Linha(alteracao == "inscricao" ? Guid.NewGuid() : original.InscricaoId,
            alteracao == "dado" ? "CPF" : original.DadoCodigo, alteracao == "posicao" ? 1 : 0);
        ValorGravadoDaResposta gravador = new(cifra, alteracao == "memoria" ? new() : memoria);
        await gravador.GravarAsync(destino, alteracao == "valor" ? JsonSerializer.SerializeToElement("outro") : valor,
            new(TipoDoValorDeResposta.Texto, false, true), null, default,
            (alteracao == "grupo" ? "OUTRO" : "FAMILIA", alteracao == "membro" ? "pessoa-2" : "pessoa-1"));
        destino.ValorCifrado.Should().Equal(alteracao == "mesma" ? [1, 2, 3] : [9]);
        await cifra.Received(alteracao == "mesma" ? 0 : 1).EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void AddSelecaoInfrastructure_MemoriaCompartilhada_RespeitaEscopo()
    {
        ServiceCollection servicos = new();
        servicos.AddSelecaoInfrastructure();
        servicos.Single(d => d.ServiceType == typeof(RespostasCifradasLidas)).Lifetime.Should().Be(ServiceLifetime.Scoped);
        using ServiceProvider provider = servicos.BuildServiceProvider();
        using IServiceScope primeiro = provider.CreateScope();
        using IServiceScope segundo = provider.CreateScope();
        RespostasCifradasLidas memoria = primeiro.ServiceProvider.GetRequiredService<RespostasCifradasLidas>();
        primeiro.ServiceProvider.GetRequiredService<RespostasCifradasLidas>().Should().BeSameAs(memoria);
        segundo.ServiceProvider.GetRequiredService<RespostasCifradasLidas>().Should().NotBeSameAs(memoria);
    }

    private static RespostaDaInscricaoRecord Linha(Guid inscricao, string dado, int posicao) => new()
    {
        InscricaoId = inscricao,
        DadoCodigo = dado,
        Posicao = posicao,
        ValorCifrado = [1, 2, 3],
    };
}
