namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

public sealed class SituacaoGuardadaDaPresencaTests : IDisposable
{
    private readonly ServiceProvider _provedor = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32])).BuildServiceProvider();

    public void Dispose() => _provedor.Dispose();

    [Theory]
    [InlineData(SituacaoDaPresenca.Presente, false)]
    [InlineData(SituacaoDaPresenca.Falta, true)]
    public async Task RestaurarAsync_ConteudoValido_DevolveSituacaoEMotivo(SituacaoDaPresenca situacao, bool temMotivo)
    {
        SituacaoGuardadaDaPresenca guarda = Criar();
        Guid id = Guid.CreateVersion7();
        Guid? motivo = temMotivo ? Guid.CreateVersion7() : null;
        ConteudoCifradoDoRegistro cifrado = await guarda.GuardarAsync(id, situacao, motivo, CancellationToken.None);
        (await guarda.RestaurarAsync(id, cifrado, CancellationToken.None)).Should().Be((situacao, motivo));
    }

    [Theory]
    [InlineData(SituacaoDaPresenca.Presente, true)]
    [InlineData(SituacaoDaPresenca.Falta, false)]
    [InlineData((SituacaoDaPresenca)0, false)]
    public async Task GuardarAsync_CombinacaoInvalida_Recusa(SituacaoDaPresenca situacao, bool temMotivo)
    {
        Func<Task> guardar = () => Criar().GuardarAsync(Guid.CreateVersion7(), situacao, temMotivo ? Guid.CreateVersion7() : null, CancellationToken.None);
        await guardar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task RestaurarAsync_ConteudoDeOutroRegistro_Recusa()
    {
        SituacaoGuardadaDaPresenca guarda = Criar();
        ConteudoCifradoDoRegistro cifrado = await guarda.GuardarAsync(Guid.CreateVersion7(), SituacaoDaPresenca.Presente, null, CancellationToken.None);
        Func<Task> restaurar = () => guarda.RestaurarAsync(Guid.CreateVersion7(), cifrado, CancellationToken.None);
        await restaurar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task RestaurarAsync_ConteudoAdulterado_Recusa()
    {
        SituacaoGuardadaDaPresenca guarda = Criar();
        Guid id = Guid.CreateVersion7();
        ConteudoCifradoDoRegistro cifrado = await guarda.GuardarAsync(id, SituacaoDaPresenca.Presente, null, CancellationToken.None);
        cifrado.Hmac[0] ^= 1;
        Func<Task> restaurar = () => guarda.RestaurarAsync(id, cifrado, CancellationToken.None);
        await restaurar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task RestaurarAsync_CombinacaoInvalida_Recusa()
    {
        Guid id = Guid.CreateVersion7();
        CifraPresaAoRegistro cifra = new(_provedor.GetRequiredService<IUniPlusEncryptionService>(),
            _provedor.GetRequiredService<IUniPlusBlindIndexService>(), "presenca_na_sessao");
        ConteudoCifradoDoRegistro cifrado = await cifra.CifrarAsync(id, Encoding.UTF8.GetBytes("{\"Situacao\":2,\"MotivoId\":null}"), CancellationToken.None);
        Func<Task> restaurar = () => Criar().RestaurarAsync(id, cifrado, CancellationToken.None);
        await restaurar.Should().ThrowAsync<InvalidOperationException>();
    }

    private SituacaoGuardadaDaPresenca Criar() => new(
        _provedor.GetRequiredService<IUniPlusEncryptionService>(), _provedor.GetRequiredService<IUniPlusBlindIndexService>());
}
