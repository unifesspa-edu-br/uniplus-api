namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

public sealed class CifradorDaVotacaoTests : IDisposable
{
    private readonly ServiceProvider _provedor = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32])).BuildServiceProvider();

    private CifradorDoParecer Cifrador => new(
        _provedor.GetRequiredService<IUniPlusEncryptionService>(), _provedor.GetRequiredService<IUniPlusBlindIndexService>());

    public void Dispose() => _provedor.Dispose();

    private static ConteudoDaVotacao ComResultado(SentidoDoMotivo sentido, FormaDoResultado forma) =>
        new(Guid.CreateVersion7(), new(new(sentido, 3, 2), forma));

    [Theory]
    [InlineData(SentidoDoMotivo.Favoravel, FormaDoResultado.Unanimidade)]
    [InlineData(SentidoDoMotivo.Desfavoravel, FormaDoResultado.VotoDeDesempate)]
    [InlineData(SentidoDoMotivo.Desfavoravel, FormaDoResultado.RegraSemUnanimidade)]
    public async Task Votacao_CifradaEDecifrada_VoltaIgual(SentidoDoMotivo sentido, FormaDoResultado forma)
    {
        ConteudoDaVotacao conteudo = ComResultado(sentido, forma);
        CifradorDoParecer cifrador = Cifrador;

        (await cifrador.DecifrarVotacaoAsync(
                conteudo.VotacaoId, await cifrador.CifrarAsync(conteudo, CancellationToken.None), CancellationToken.None))
            .Should().Be(conteudo);
    }

    [Fact]
    public async Task Votacao_SemMaioria_TemOMesmoTamanhoDaQueTemResultado()
    {
        ConteudoDaVotacao semMaioria = new(Guid.CreateVersion7(), null);
        CifradorDoParecer cifrador = Cifrador;

        byte[] sem = (await cifrador.CifrarAsync(semMaioria, CancellationToken.None)).ParaBytes();
        byte[] com = (await cifrador.CifrarAsync(
            ComResultado(SentidoDoMotivo.Desfavoravel, FormaDoResultado.Maioria), CancellationToken.None)).ParaBytes();

        sem.Should().HaveCount(com.Length);
        (await cifrador.DecifrarVotacaoAsync(
                semMaioria.VotacaoId, await cifrador.CifrarAsync(semMaioria, CancellationToken.None), CancellationToken.None))
            .Should().Be(semMaioria);
    }

    [Fact]
    public async Task Votacao_DeOutroRegistro_NaoDecifra()
    {
        CifradorDoParecer cifrador = Cifrador;
        TextoSensivelCifrado cifrado = await cifrador.CifrarAsync(new ConteudoDaVotacao(Guid.CreateVersion7(), null), CancellationToken.None);

        Func<Task> decifrar = () => cifrador.DecifrarVotacaoAsync(Guid.CreateVersion7(), cifrado, CancellationToken.None);

        await decifrar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Theory]
    [InlineData(9, 1)]
    [InlineData(1, 9)]
    public void Resultado_ComCodigoQueNaoExiste_NaoELido(int sentido, int forma) =>
        FluentActions.Invoking(() => new ResultadoGravado(sentido, forma, 1, 0).Ler()).Should().Throw<InvalidOperationException>();
}
