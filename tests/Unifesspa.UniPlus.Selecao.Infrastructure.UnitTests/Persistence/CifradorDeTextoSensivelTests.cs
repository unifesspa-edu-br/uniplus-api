namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

public sealed class CifradorDeTextoSensivelTests
{
    [Fact]
    public async Task CifrarEDecifrar_ComTextoValido_RestauraTexto()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddUniPlusEncryption(configure: opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32]));
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        CifradorDeTextoSensivel cifrador = new(provedor.GetRequiredService<IUniPlusEncryptionService>());
        TextoSensivel original = TextoSensivel.Criar("razão reservada");
        TextoSensivelCifrado cifrado = await cifrador.CifrarAsync(original, CancellationToken.None);
        (await cifrador.DecifrarAsync(cifrado, CancellationToken.None)).ParaBytes().Should().Equal(original.ParaBytes());
        cifrado.ParaBytes().Should().NotEqual(original.ParaBytes());
    }

    [Fact]
    public async Task CifrarEDecifrar_ComTextoValido_UsaChaveDosSensiveis()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(default!, default!, default).ReturnsForAnyArgs(new byte[] { 1 });
        cifra.DecryptAsync(default!, default!, default).ReturnsForAnyArgs(TextoSensivel.Criar("texto").ParaBytes());
        CifradorDeTextoSensivel cifrador = new(cifra);
        TextoSensivelCifrado cifrado = await cifrador.CifrarAsync(TextoSensivel.Criar("texto"), CancellationToken.None);
        await cifrador.DecifrarAsync(cifrado, CancellationToken.None);
        await cifra.Received(1).EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Arg.Any<byte[]>(), CancellationToken.None);
        await cifra.Received(1).DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Arg.Any<byte[]>(), CancellationToken.None);
    }
}
