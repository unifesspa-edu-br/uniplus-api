namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// O conteúdo cifrado só é lido no registro que o gravou: o de outro registro e o de outro tipo de registro são recusados.
/// </summary>
public sealed class CifraPresaAoRegistroTests : IDisposable
{
    private static readonly byte[] Conteudo = Encoding.UTF8.GetBytes("conteúdo fictício");
    private static readonly byte[] RespostasEmJson = Encoding.UTF8.GetBytes("""{"IDENTIDADE_GENERO":"PESSOA_CIS"}""");

    private readonly ServiceProvider _provedor = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32])).BuildServiceProvider();

    private IUniPlusEncryptionService Cifra => _provedor.GetRequiredService<IUniPlusEncryptionService>();
    private IUniPlusBlindIndexService Indice => _provedor.GetRequiredService<IUniPlusBlindIndexService>();

    public void Dispose() => _provedor.Dispose();

    [Fact(DisplayName = "O conteúdo cifrado volta igual no mesmo registro")]
    public async Task Decifrar_MesmoRegistro_DevolveOConteudo()
    {
        CifraPresaAoRegistro cifra = new(Cifra, Indice, "recurso");
        Guid registro = Guid.CreateVersion7();

        ConteudoCifradoDoRegistro gravado = await cifra.CifrarAsync(registro, Conteudo, CancellationToken.None);

        gravado.Cifrado.Should().NotEqual(Conteudo);
        (await cifra.DecifrarAsync(registro, gravado, CancellationToken.None)).Should().Equal(Conteudo);
    }

    [Theory(DisplayName = "O conteúdo de outro registro, ou de outro tipo de registro com o mesmo identificador, é recusado")]
    [InlineData("recurso", false)]
    [InlineData("comprovante", true)]
    public async Task Decifrar_OutroRegistro_Recusa(string tipoDeQuemLe, bool mesmoIdentificador)
    {
        Guid registro = Guid.CreateVersion7();
        ConteudoCifradoDoRegistro gravado = await new CifraPresaAoRegistro(Cifra, Indice, "recurso")
            .CifrarAsync(registro, Conteudo, CancellationToken.None);

        Func<Task> ler = () => new CifraPresaAoRegistro(Cifra, Indice, tipoDeQuemLe)
            .DecifrarAsync(mesmoIdentificador ? registro : Guid.CreateVersion7(), gravado, CancellationToken.None);

        (await ler.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("o vínculo não confere");
    }

    [Fact(DisplayName = "O comprovante gravado com o vínculo já existente no banco continua legível")]
    public async Task RestaurarAsync_ComprovanteJaGravado_ContinuaLegivel()
    {
        ComprovanteInscricao comprovante = ComprovanteComSensivel();
        comprovante.GuardarSensiveisCifrados(
            await Cifra.EncryptAsync("uniplus-selecao-sensiveis-aesgcm", RespostasEmJson), await VinculoNoBancoAsync(comprovante.Id));

        await new SensiveisDoComprovante(Cifra, Indice).RestaurarAsync(comprovante, CancellationToken.None);

        comprovante.RespostasSensiveis["IDENTIDADE_GENERO"].GetString().Should().Be("PESSOA_CIS");
    }

    [Fact(DisplayName = "O comprovante novo é gravado com o mesmo vínculo e a mesma chave dos que já estão no banco")]
    public async Task GuardarAsync_ComprovanteNovo_MantemOVinculoEAChave()
    {
        ComprovanteInscricao comprovante = ComprovanteComSensivel();

        await new SensiveisDoComprovante(Cifra, Indice).GuardarAsync(comprovante, CancellationToken.None);

        comprovante.SensiveisHmac.Should().Equal(await VinculoNoBancoAsync(comprovante.Id));
        (await Cifra.DecryptAsync("uniplus-selecao-sensiveis-aesgcm", comprovante.SensiveisCifrados!)).Should().Equal(RespostasEmJson);
    }

    /// <summary>O vínculo dos comprovantes já gravados, escrito por extenso: não pode mudar com o código.</summary>
    private Task<byte[]> VinculoNoBancoAsync(Guid comprovanteId) => Indice.ComputarAsync(
        "uniplus-selecao-sensiveis-hmac", (byte[])[.. Encoding.UTF8.GetBytes($"comprovante:{comprovanteId:D}:"), .. RespostasEmJson]);

    private static ComprovanteInscricao ComprovanteComSensivel() => ComprovanteInscricao.Emitir(
        Guid.CreateVersion7(), "000001", new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), [])
            .ComRespostasSensiveis(new Dictionary<string, JsonElement> { ["IDENTIDADE_GENERO"] = JsonSerializer.SerializeToElement("PESSOA_CIS") }),
        new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(null, null));
}
