namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class ValorGravadoDaRespostaTests
{
    [Fact]
    public async Task Gravar_ValorLidoNaMesmaPessoa_ReaproveitaCifraSemCifrarNovamente()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(Encoding.UTF8.GetBytes("\"valor ficticio\""));
        ValorGravadoDaResposta valores = new(cifra, new RespostasCifradasLidas());
        RespostaDaInscricaoRecord lida = Linha();
        JsonElement valor = await valores.LerAsync(lida, CancellationToken.None, ("FAMILIA", "pessoa-1"));
        RespostaDaInscricaoRecord gravada = Linha(lida.InscricaoId);
        await valores.GravarAsync(gravada, valor, new(TipoDoValorDeResposta.Texto, false, true), null, CancellationToken.None, ("FAMILIA", "pessoa-1"));
        gravada.ValorCifrado.Should().Equal(lida.ValorCifrado!);
        await cifra.DidNotReceive().EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Gravar_ValorDeOutraPessoa_CifraNovamente()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(Encoding.UTF8.GetBytes("\"valor ficticio\""));
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(new byte[] { 9 });
        ValorGravadoDaResposta valores = new(cifra, new RespostasCifradasLidas());
        RespostaDaInscricaoRecord lida = Linha();
        JsonElement valor = await valores.LerAsync(lida, CancellationToken.None, ("FAMILIA", "pessoa-1"));
        RespostaDaInscricaoRecord gravada = Linha(lida.InscricaoId);
        await valores.GravarAsync(gravada, valor, new(TipoDoValorDeResposta.Texto, false, true), null, CancellationToken.None, ("FAMILIA", "pessoa-2"));
        gravada.ValorCifrado.Should().Equal(9);
        await cifra.Received(1).EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A decifragem antecipada decifra as respostas ao mesmo tempo, e a leitura de cada uma não decifra de novo")]
    public async Task DecifrarAntecipadamente_VariasRespostas_DecifraEmParaleloUmaVezCada()
    {
        IUniPlusEncryptionService cifra = CifraQueSoRespondeComDuasDecifragensAbertas();
        ValorGravadoDaResposta valores = new(cifra, new RespostasCifradasLidas());
        RespostaDaInscricaoRecord[] linhas = [Linha(), Linha()];

        await valores.DecifrarAntecipadamenteAsync(linhas, CancellationToken.None);
        JsonElement primeira = await valores.LerAsync(linhas[0], CancellationToken.None);
        await valores.LerAsync(linhas[1], CancellationToken.None);

        primeira.GetString().Should().Be("valor ficticio");
        await cifra.Received(2).DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    private static IUniPlusEncryptionService CifraQueSoRespondeComDuasDecifragensAbertas()
    {
        TaskCompletionSource asDuasComecaram = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int comecadas = 0;
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            if (Interlocked.Increment(ref comecadas) == 2) asDuasComecaram.SetResult();
            await asDuasComecaram.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            return Encoding.UTF8.GetBytes("\"valor ficticio\"");
        });
        return cifra;
    }

    private static RespostaDaInscricaoRecord Linha(Guid? inscricao = null) => new()
    {
        InscricaoId = inscricao ?? Guid.NewGuid(),
        DadoCodigo = "RG_NUMERO",
        ValorCifrado = [1, 2, 3],
    };
}
