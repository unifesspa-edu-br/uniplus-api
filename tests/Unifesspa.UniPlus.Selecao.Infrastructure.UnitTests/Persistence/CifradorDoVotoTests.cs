namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

public sealed class CifradorDoVotoTests : IDisposable
{
    private readonly ServiceProvider _provedor = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32])).BuildServiceProvider();

    private CifradorDoParecer Cifrador => new(
        _provedor.GetRequiredService<IUniPlusEncryptionService>(), _provedor.GetRequiredService<IUniPlusBlindIndexService>());

    public void Dispose() => _provedor.Dispose();

    private static VotoEmClaro Voto(SentidoDoMotivo sentido, string observacao)
    {
        Guid votoId = Guid.CreateVersion7();
        return new(
            new(votoId, sentido, observacao),
            new(votoId, EscolhaDaListaId: null, [new("assinatura", RespostaDaConferencia.NaoSeAplica)]),
            [Guid.CreateVersion7()]);
    }

    [Theory]
    [InlineData(SentidoDoMotivo.Favoravel, "Documento ilegível.\nFalta a página 2.")]
    [InlineData(SentidoDoMotivo.Desfavoravel, "Documento aceito.")]
    public async Task Voto_CifradoEDecifrado_VoltaIgual(SentidoDoMotivo sentido, string observacao)
    {
        VotoEmClaro voto = Voto(sentido, observacao);
        CifradorDoParecer cifrador = Cifrador;

        VotoPreparado preparado = await cifrador.CifrarAsync(voto, CancellationToken.None);

        preparado.EmClaro.Should().BeSameAs(voto);
        (await cifrador.DecifrarVotoAsync(voto.Conteudo.VotoId, preparado.ConteudoCifrado, CancellationToken.None))
            .Should().Be(voto.Conteudo);
        (await cifrador.DecifrarMarcacoesAsync(voto.Conteudo.VotoId, preparado.MarcacoesCifradas, CancellationToken.None))
            .Marcacoes.Should().Equal(voto.Marcacoes.Marcacoes);
    }

    // O maior texto aceito tem 2.000 caracteres, e "€" ocupa três bytes em UTF-8.
    [Theory]
    [InlineData(SentidoDoMotivo.Desfavoravel, 1)]
    [InlineData(SentidoDoMotivo.Favoravel, 2000)]
    [InlineData(SentidoDoMotivo.Desfavoravel, 2000)]
    public async Task Voto_Cifrado_TemOMesmoTamanhoEmQualquerSentidoEComQualquerObservacao(SentidoDoMotivo sentido, int caracteres)
    {
        VotoEmClaro voto = Voto(sentido, new string('€', caracteres));
        CifradorDoParecer cifrador = Cifrador;

        VotoPreparado menor = await cifrador.CifrarAsync(Voto(SentidoDoMotivo.Favoravel, "a"), CancellationToken.None);
        VotoPreparado preparado = await cifrador.CifrarAsync(voto, CancellationToken.None);

        preparado.ConteudoCifrado.ParaBytes().Should().HaveCount(menor.ConteudoCifrado.ParaBytes().Length);
        (await cifrador.DecifrarVotoAsync(voto.Conteudo.VotoId, preparado.ConteudoCifrado, CancellationToken.None))
            .Should().Be(voto.Conteudo);
    }

    [Fact]
    public async Task Voto_DeOutroRegistro_NaoDecifra()
    {
        CifradorDoParecer cifrador = Cifrador;
        VotoPreparado preparado = await cifrador.CifrarAsync(Voto(SentidoDoMotivo.Favoravel, "a"), CancellationToken.None);

        Func<Task> decifrar = () => cifrador.DecifrarVotoAsync(Guid.CreateVersion7(), preparado.ConteudoCifrado, CancellationToken.None);

        await decifrar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Voto_SemObservacaoNoConteudo_NaoDecifra()
    {
        VotoEmClaro voto = Voto(SentidoDoMotivo.Favoravel, string.Empty);
        CifradorDoParecer cifrador = Cifrador;
        VotoPreparado preparado = await cifrador.CifrarAsync(voto, CancellationToken.None);

        Func<Task> decifrar = () =>
            cifrador.DecifrarVotoAsync(voto.Conteudo.VotoId, preparado.ConteudoCifrado, CancellationToken.None);

        await decifrar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Voto_ComACifraFora_NaoDevolveConteudoAlgum()
    {
        IUniPlusEncryptionService foraDoAr = Substitute.For<IUniPlusEncryptionService>();
        foraDoAr.EncryptAsync(default!, default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("serviço de chaves fora"));
        CifradorDoParecer cifrador = new(foraDoAr, Substitute.For<IUniPlusBlindIndexService>());

        Func<Task> cifrar = () => cifrador.CifrarAsync(Voto(SentidoDoMotivo.Favoravel, "a"), CancellationToken.None);

        await cifrar.Should().ThrowAsync<InvalidOperationException>();
    }
}
