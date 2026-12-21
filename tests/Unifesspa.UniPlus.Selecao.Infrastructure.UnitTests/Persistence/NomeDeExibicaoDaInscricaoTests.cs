namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class NomeDeExibicaoDaInscricaoTests
{
    [Fact]
    public async Task LerAsync_NomesEmTextoECifradosNaMesmaConsulta_AssociaAsInscricoes()
    {
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        RespostaDaInscricaoRecord[] linhas = new[] { Texto(primeira, ConjuntoBasicoDaInscricao.Nome, "  Maria Teste Silva  "), Cifrada(segunda, ConjuntoBasicoDaInscricao.Nome, "Pessoa Teste Silva") };
        Dictionary<Guid, string> nomes = await LerAsync(linhas, primeira, segunda);
        nomes.Should().Contain(primeira, "Maria Teste Silva").And.Contain(segunda, "Pessoa Teste Silva");
    }

    [Fact]
    public async Task LerAsync_VariasInscricoesCifradas_AssociaCadaNome()
    {
        Guid primeira = Guid.NewGuid();
        Guid segunda = Guid.NewGuid();
        Guid terceira = Guid.NewGuid();
        RespostaDaInscricaoRecord[] linhas = new[] { Cifrada(primeira, ConjuntoBasicoDaInscricao.Nome, "Maria Teste Silva"),
            Cifrada(segunda, ConjuntoBasicoDaInscricao.Nome, "Pessoa Teste Silva"),
            Cifrada(terceira, ConjuntoBasicoDaInscricao.Nome, "Joao Teste Silva") };
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(5));
        CifraComConclusaoInvertida cifra = new();
        NomeDeExibicaoDaInscricao leitor = new(new ValorGravadoDaResposta(cifra, new RespostasCifradasLidas()));
        Dictionary<Guid, string> nomes = await leitor.LerAsync(new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>(linhas), [primeira, segunda, terceira], prazo.Token);
        cifra.PrimeiraTerminouDepois.Should().BeTrue();
        nomes.Should().Contain(primeira, "Maria Teste Silva").And.Contain(segunda, "Pessoa Teste Silva").And.Contain(terceira, "Joao Teste Silva");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LerAsync_PreferenciaSimESocialPreenchido_DevolveSocial(bool cifrado)
    {
        Guid inscricao = Guid.NewGuid();
        RespostaDaInscricaoRecord social = cifrado ? Cifrada(inscricao, ConjuntoBasicoDaInscricao.NomeSocial, "  Pessoa Teste Silva  ") : Texto(inscricao, ConjuntoBasicoDaInscricao.NomeSocial, "  Pessoa Teste Silva  ");
        RespostaDaInscricaoRecord[] linhas = new[] { Texto(inscricao, ConjuntoBasicoDaInscricao.Nome, "Maria Teste Silva"), social, Preferencia(inscricao, true) };
        (await LerAsync(linhas, inscricao)).Should().Contain(inscricao, "Pessoa Teste Silva");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LerAsync_PreferenciaSimESocialEmBranco_DevolveCivil(bool cifrado)
    {
        Guid inscricao = Guid.NewGuid();
        RespostaDaInscricaoRecord social = cifrado ? Cifrada(inscricao, ConjuntoBasicoDaInscricao.NomeSocial, "  ") : Texto(inscricao, ConjuntoBasicoDaInscricao.NomeSocial, "  ");
        RespostaDaInscricaoRecord[] linhas = new[] { Texto(inscricao, ConjuntoBasicoDaInscricao.Nome, "Maria Teste Silva"), social, Preferencia(inscricao, true) };
        (await LerAsync(linhas, inscricao)).Should().Contain(inscricao, "Maria Teste Silva");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LerAsync_PreferenciaNaoOuAusente_DevolveCivil(bool ausente)
    {
        Guid inscricao = Guid.NewGuid();
        List<RespostaDaInscricaoRecord> linhas = [Texto(inscricao, ConjuntoBasicoDaInscricao.Nome, "Maria Teste Silva"), Texto(inscricao, ConjuntoBasicoDaInscricao.NomeSocial, "Pessoa Teste Silva")];
        if (!ausente) linhas.Add(Preferencia(inscricao, false));
        (await LerAsync(linhas, inscricao)).Should().Contain(inscricao, "Maria Teste Silva");
    }

    [Fact]
    public async Task LerAsync_PreferenciaCifrada_DevolveSocial()
    {
        Guid inscricao = Guid.NewGuid();
        RespostaDaInscricaoRecord[] linhas = new[] { Texto(inscricao, ConjuntoBasicoDaInscricao.NomeSocial, "Pessoa Teste Silva"), Cifrada(inscricao, ConjuntoBasicoDaInscricao.DesejaNomeSocial, true) };
        (await LerAsync(linhas, inscricao)).Should().Contain(inscricao, "Pessoa Teste Silva");
    }

    [Fact]
    public async Task LerAsync_SemNome_OmiteInscricao()
    {
        Guid inscricao = Guid.NewGuid();
        (await LerAsync([Preferencia(inscricao, true)], inscricao)).Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_RespostasDeOutraOrigemOcorrenciaOuRecurso_Ignora()
    {
        Guid inscricao = Guid.NewGuid();
        RespostaDaInscricaoRecord derivada = Texto(inscricao, ConjuntoBasicoDaInscricao.Nome, "Derivada");
        derivada.Origem = OrigemDaResposta.Calculada;
        RespostaDaInscricaoRecord ocorrencia = Texto(inscricao, ConjuntoBasicoDaInscricao.Nome, "Ocorrência");
        ocorrencia.OcorrenciaId = Guid.NewGuid();
        RespostaDaInscricaoRecord recurso = Texto(inscricao, ConjuntoBasicoDaInscricao.Nome, "Recurso");
        recurso.RecursoId = Guid.NewGuid();
        (await LerAsync([derivada, ocorrencia, recurso], inscricao)).Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_CifraIlegivel_FalhaSemConteudo()
    {
        Guid inscricao = Guid.NewGuid();
        RespostaDaInscricaoRecord linha = Cifrada(inscricao, ConjuntoBasicoDaInscricao.Nome, "Pessoa Teste Silva");
        linha.ValorCifrado = Encoding.UTF8.GetBytes("conteudo-invalido");
        Func<Task> leitura = () => LerAsync([linha], inscricao);
        InvalidOperationException erro = (await leitura.Should().ThrowAsync<InvalidOperationException>()).Which;
        erro.Message.Should().NotContain("conteudo-invalido");
    }

    [Fact]
    public async Task LerAsync_FalhaDaDecifracao_PropagaErroSemConteudo()
    {
        Guid inscricao = Guid.NewGuid();
        RespostaDaInscricaoRecord linha = Cifrada(inscricao, ConjuntoBasicoDaInscricao.Nome, "Maria Teste Silva");
        linha.ValorCifrado = Encoding.UTF8.GetBytes("conteudo-cifrado");
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<byte[]>(new InvalidOperationException("Falha na decifração.")));
        NomeDeExibicaoDaInscricao leitor = new(new ValorGravadoDaResposta(cifra, new RespostasCifradasLidas()));
        Func<Task> leitura = () => leitor.LerAsync(new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>([linha]), [inscricao], CancellationToken.None);
        InvalidOperationException erro = (await leitura.Should().ThrowAsync<InvalidOperationException>()).Which;
        erro.Message.Should().NotContain("conteudo-cifrado").And.NotContain("Maria Teste Silva");
    }

    private static async Task<Dictionary<Guid, string>> LerAsync(IEnumerable<RespostaDaInscricaoRecord> linhas, params Guid[] ids)
    {
        NomeDeExibicaoDaInscricao leitor = new(new ValorGravadoDaResposta(new CifraQueDevolveOConteudo(), new RespostasCifradasLidas()));
        return await leitor.LerAsync(new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>(linhas), ids, CancellationToken.None);
    }

    private static RespostaDaInscricaoRecord Texto(Guid inscricao, string codigo, string texto) => new()
    {
        InscricaoId = inscricao,
        DadoCodigo = codigo,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = texto,
    };

    private static RespostaDaInscricaoRecord Preferencia(Guid inscricao, bool valor) => new()
    {
        InscricaoId = inscricao,
        DadoCodigo = ConjuntoBasicoDaInscricao.DesejaNomeSocial,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.SimOuNao,
        ValorSimOuNao = valor,
    };

    private static RespostaDaInscricaoRecord Cifrada<T>(Guid inscricao, string codigo, T valor) => new()
    {
        InscricaoId = inscricao,
        DadoCodigo = codigo,
        Origem = OrigemDaResposta.Informada,
        ValorCifrado = JsonSerializer.SerializeToUtf8Bytes(valor),
    };

    private sealed class CifraQueDevolveOConteudo : IUniPlusEncryptionService
    {
        public Task<byte[]> EncryptAsync(string keyName, byte[] plaintext, CancellationToken cancellationToken = default) => Task.FromResult(plaintext);
        public Task<byte[]> DecryptAsync(string keyName, byte[] ciphertext, CancellationToken cancellationToken = default)
        {
            keyName.Should().Be(SelecaoEncryptionKeys.IdentificadoresAesGcm);
            return Task.FromResult(ciphertext);
        }
    }
    private sealed class CifraComConclusaoInvertida : IUniPlusEncryptionService
    {
        private readonly TaskCompletionSource _segundaConcluida = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool PrimeiraTerminouDepois { get; private set; }

        public Task<byte[]> EncryptAsync(string keyName, byte[] plaintext, CancellationToken cancellationToken = default) => Task.FromResult(plaintext);

        public async Task<byte[]> DecryptAsync(string keyName, byte[] ciphertext, CancellationToken cancellationToken = default)
        {
            keyName.Should().Be(SelecaoEncryptionKeys.IdentificadoresAesGcm);
            string conteudo = Encoding.UTF8.GetString(ciphertext);
            if (conteudo.Contains("Maria Teste", StringComparison.Ordinal))
            {
                await _segundaConcluida.Task.WaitAsync(cancellationToken);
                PrimeiraTerminouDepois = true;
            }
            else if (conteudo.Contains("Pessoa Teste", StringComparison.Ordinal))
            {
                _segundaConcluida.SetResult();
            }
            return ciphertext;
        }
    }

}
