namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As respostas já cifradas no banco continuam legíveis: o nome da chave e o conteúdo cifrado são os mesmos com que elas foram gravadas.
/// Os nomes das chaves estão escritos aqui por extenso de propósito, para que mudar a constante do produto reprove o teste. A cifra é a
/// AES-GCM local, que prende o conteúdo ao nome da chave: decifrar com outro nome falha.
/// </summary>
public sealed class CifraJaGravadaDaRespostaTests : IDisposable
{
    private const string ChaveDosIdentificadores = "uniplus-selecao-identificadores-aesgcm";
    private const string ChaveDosSensiveis = "uniplus-selecao-sensiveis-aesgcm";

    private readonly ServiceProvider _servicos = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UniPlus:Encryption:Provider"] = "local",
            ["UniPlus:Encryption:LocalKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        }).Build()).BuildServiceProvider();

    private IUniPlusEncryptionService Cifra => _servicos.GetRequiredService<IUniPlusEncryptionService>();

    private ValorGravadoDaResposta Valores => new(Cifra, new RespostasCifradasLidas());

    public static TheoryData<string, string> ChavePorDado => new()
    {
        { "CPF", ChaveDosIdentificadores },
        { "RG_NUMERO", ChaveDosIdentificadores },
        { "CIN_NUMERO", ChaveDosIdentificadores },
        { "RG_NUMERO_MEMBRO", ChaveDosIdentificadores },
        { "IDENTIDADE_GENERO", ChaveDosSensiveis },
        { "ORIENTACAO_SEXUAL", ChaveDosSensiveis },
    };

    [Theory(DisplayName = "A resposta já cifrada no banco é lida")]
    [MemberData(nameof(ChavePorDado))]
    public async Task LerAsync_RespostaJaCifrada_DevolveOValor(string dado, string chave)
    {
        RespostaDaInscricaoRecord linha = Linha(dado, await Cifra.EncryptAsync(chave, "\"valor ficticio\""u8.ToArray()));

        (await Valores.LerAsync(linha, CancellationToken.None)).GetString().Should().Be("valor ficticio");
    }

    [Theory(DisplayName = "A resposta gravada agora usa a mesma chave e o mesmo conteúdo das que já estão no banco")]
    [MemberData(nameof(ChavePorDado))]
    public async Task GravarAsync_RespostaCifrada_UsaAChaveEOConteudoDeSempre(string dado, string chave)
    {
        RespostaDaInscricaoRecord linha = Linha(dado, null);
        DefinicaoDaResposta definicao = new(TipoDoValorDeResposta.Texto, false, true);

        await Valores.GravarAsync(linha, JsonSerializer.SerializeToElement("valor ficticio"), definicao, null, CancellationToken.None);

        Encoding.UTF8.GetString(await Cifra.DecryptAsync(chave, linha.ValorCifrado!)).Should().Be("\"valor ficticio\"");
        string outraChave = chave == ChaveDosSensiveis ? ChaveDosIdentificadores : ChaveDosSensiveis;
        Func<Task> comOutraChave = () => Cifra.DecryptAsync(outraChave, linha.ValorCifrado!);
        await comOutraChave.Should().ThrowAsync<EncryptionFailureException>();
    }

    [Fact(DisplayName = "O CPF já cifrado de cada inscrição é lido em lote")]
    public async Task LerCpf_RespostasJaCifradas_DevolveOCpfDeCadaInscricao()
    {
        string[] cpfs = [PersonasDeTeste.KevinCarvalho.Valor, PersonasDeTeste.FernandaDrumond.Valor];
        List<RespostaDaInscricaoRecord> linhas = [];
        foreach (string cpf in cpfs) linhas.Add(Linha("CPF", await Cifra.EncryptAsync(ChaveDosIdentificadores, Encoding.UTF8.GetBytes($"\"{cpf}\""))));

        Dictionary<Guid, string> lidos = await CpfDaInscricao.LerAsync(new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>(linhas), Valores, CancellationToken.None);

        linhas.Select(linha => lidos[linha.InscricaoId]).Should().Equal(cpfs);
    }

    public void Dispose() => _servicos.Dispose();

    private static RespostaDaInscricaoRecord Linha(string dado, byte[]? cifrado) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = Guid.NewGuid(),
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorCifrado = cifrado,
    };
}
