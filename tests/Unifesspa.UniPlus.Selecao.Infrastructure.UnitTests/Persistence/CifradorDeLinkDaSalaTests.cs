namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

public sealed class CifradorDeLinkDaSalaTests
{
    private static readonly LinkDaSala Link = LinkDaSala.Ler("https://salas.example.org/entrevista?senha=teste")!;

    [Fact]
    public async Task CifrarEDecifrar_LinkValido_RestauraOLink()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddUniPlusEncryption(configure: opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32]));
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        CifradorDeLinkDaSala cifrador = new(provedor.GetRequiredService<IUniPlusEncryptionService>());

        LinkDaSalaCifrado cifrado = await cifrador.CifrarAsync(Link, CancellationToken.None);

        cifrado.ParaBytes().Should().NotEqual(Link.ParaBytes());
        (await cifrador.DecifrarAsync(cifrado, CancellationToken.None)).ParaBytes().Should().Equal(Link.ParaBytes());
    }

    [Fact]
    public async Task CifrarEDecifrar_LinkValido_UsaAChaveDosSensiveis()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.EncryptAsync(default!, default!, default).ReturnsForAnyArgs(new byte[] { 1 });
        cifra.DecryptAsync(default!, default!, default).ReturnsForAnyArgs(Link.ParaBytes());
        CifradorDeLinkDaSala cifrador = new(cifra);

        await cifrador.DecifrarAsync(await cifrador.CifrarAsync(Link, CancellationToken.None), CancellationToken.None);

        await cifra.Received(1).EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Arg.Any<byte[]>(), CancellationToken.None);
        await cifra.Received(1).DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Arg.Any<byte[]>(), CancellationToken.None);
    }
}
