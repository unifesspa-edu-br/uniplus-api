namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

/// <summary>As duas etapas da leitura dos nomes: ler o que está gravado, sem decifrar, e decifrar depois, sem o banco.</summary>
public sealed class NomesGravadosDaInscricaoTests
{
    private static readonly Guid Inscricao = Guid.CreateVersion7();

    [Fact(DisplayName = "O dado não cifrado sai em texto JSON, e o cifrado, em Base64 da cifra gravada")]
    public async Task LerGravados_TextoSimENaoECifra_SaemComoEstaoGravados()
    {
        byte[] cifra = [1, 2, 3, 250];

        IReadOnlyList<NomeGravado> lidos = await LerGravadosAsync(Texto("Joao"), Preferencia(true), Cifrada(ConjuntoBasicoDaInscricao.NomeSocial, cifra));

        lidos.Should().BeEquivalentTo<NomeGravado>(
        [
            new(Inscricao, ConjuntoBasicoDaInscricao.Nome, "\"Joao\"", Cifrado: false),
            new(Inscricao, ConjuntoBasicoDaInscricao.DesejaNomeSocial, "true", Cifrado: false),
            new(Inscricao, ConjuntoBasicoDaInscricao.NomeSocial, Convert.ToBase64String(cifra), Cifrado: true),
        ]);
    }

    [Fact(DisplayName = "Duas leituras do mesmo registro dão o mesmo valor gravado")]
    public async Task LerGravados_DuasVezes_MesmoValor()
    {
        RespostaDaInscricaoRecord[] linhas = [Texto("Márcia Teste"), Cifrada(ConjuntoBasicoDaInscricao.NomeSocial, [7, 8, 9])];

        IReadOnlyList<NomeGravado> primeira = await LerGravadosAsync(linhas);

        primeira.Should().HaveCount(2).And.Contain(static lido => lido.Cifrado).And.Equal(await LerGravadosAsync(linhas));
    }

    [Theory(DisplayName = "As inscrições são lidas em grupos de até mil, cada uma uma vez só, e nenhuma se perde")]
    [InlineData(0, 0)]
    [InlineData(1000, 1)]
    [InlineData(1001, 2)]
    public async Task LerGravados_MuitasInscricoes_LeEmGrupos(int quantidade, int consultas)
    {
        RespostaDaInscricaoRecord[] linhas = [.. Enumerable.Range(0, quantidade).Select(static _ => Texto("Joao"))];
        foreach (RespostaDaInscricaoRecord linha in linhas) linha.InscricaoId = Guid.CreateVersion7();
        Guid[] ids = [.. linhas.Select(static linha => linha.InscricaoId)];
        UniPlusDbContext contexto = ContextoCom(linhas);

        IReadOnlyList<NomeGravado> lidos = await new NomesDasInscricoes(contexto, new ValorGravadoDaResposta(Substitute.For<IUniPlusEncryptionService>(), new())).LerGravadosAsync([.. ids, .. ids]);

        lidos.Select(static lido => lido.InscricaoId).Should().BeEquivalentTo(ids);
        contexto.Received(consultas).Set<RespostaDaInscricaoRecord>();
    }

    [Fact(DisplayName = "«Joao» não cifrado, que também é Base64 válido, é lido sem tentar decifrar")]
    public async Task Decifrar_NaoCifradoQueEhBase64Valido_NaoDecifra()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();

        IReadOnlyDictionary<Guid, string> nomes = await Decifrador(cifra).DecifrarAsync(await LerGravadosAsync(Texto("Joao")));

        nomes.Should().Equal(new Dictionary<Guid, string> { [Inscricao] = "Joao" });
        cifra.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O cifrado volta com a cifra gravada e a chave dos identificadores")]
    public async Task Decifrar_Cifrado_UsaACifraGravada()
    {
        byte[] gravada = [1, 2, 3];
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(SelecaoEncryptionKeys.IdentificadoresAesGcm, Arg.Is<byte[]>(static valor => valor.SequenceEqual(new byte[] { 1, 2, 3 })), Arg.Any<CancellationToken>())
            .Returns(JsonSerializer.SerializeToUtf8Bytes("Maria Teste Silva"));

        IReadOnlyDictionary<Guid, string> nomes = await Decifrador(cifra).DecifrarAsync(await LerGravadosAsync(Cifrada(ConjuntoBasicoDaInscricao.Nome, gravada)));

        nomes.Should().Equal(new Dictionary<Guid, string> { [Inscricao] = "Maria Teste Silva" });
    }

    [Theory(DisplayName = "O nome social sai quando preferido e, sem a preferência, sai o civil")]
    [InlineData(true, "Pessoa Teste Silva")]
    [InlineData(false, "Maria Teste Silva")]
    public async Task Decifrar_NomeSocial_SegueAPreferencia(bool prefereNomeSocial, string esperado)
    {
        RespostaDaInscricaoRecord social = Texto("Pessoa Teste Silva");
        social.DadoCodigo = ConjuntoBasicoDaInscricao.NomeSocial;

        IReadOnlyDictionary<Guid, string> nomes = await Decifrador(Substitute.For<IUniPlusEncryptionService>())
            .DecifrarAsync(await LerGravadosAsync(Texto("Maria Teste Silva"), social, Preferencia(prefereNomeSocial)));

        nomes.Should().Equal(new Dictionary<Guid, string> { [Inscricao] = esperado });
    }

    [Fact(DisplayName = "A inscrição que só tem a preferência, sem nenhum nome, fica fora do resultado")]
    public async Task Decifrar_SemNome_FicaFora() =>
        (await Decifrador(Substitute.For<IUniPlusEncryptionService>()).DecifrarAsync(await LerGravadosAsync(Preferencia(true)))).Should().BeEmpty();

    [Theory(DisplayName = "O valor gravado que não se lê falha sem aparecer na mensagem")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Decifrar_ValorIlegivel_FalhaSemOValor(bool cifrado)
    {
        NomeGravado ilegivel = new(Inscricao, ConjuntoBasicoDaInscricao.Nome, "Maria Teste", cifrado);

        Func<Task> decifragem = () => Decifrador(Substitute.For<IUniPlusEncryptionService>()).DecifrarAsync([ilegivel]);

        (await decifragem.Should().ThrowAsync<Exception>()).Which.ToString().Should().NotContain("Maria");
    }

    private static Task<IReadOnlyList<NomeGravado>> LerGravadosAsync(params RespostaDaInscricaoRecord[] linhas) =>
        NomeDeExibicaoDaInscricao.LerGravadosAsync(new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>(linhas), [Inscricao], CancellationToken.None);

    private static UniPlusDbContext ContextoCom(RespostaDaInscricaoRecord[] linhas)
    {
        IQueryable<RespostaDaInscricaoRecord> consulta = new ConsultaAssincronaDeTeste<RespostaDaInscricaoRecord>(linhas);
        DbSet<RespostaDaInscricaoRecord> tabela = Substitute.For<DbSet<RespostaDaInscricaoRecord>, IQueryable<RespostaDaInscricaoRecord>>();
        ((IQueryable<RespostaDaInscricaoRecord>)tabela).Provider.Returns(consulta.Provider);
        ((IQueryable<RespostaDaInscricaoRecord>)tabela).Expression.Returns(consulta.Expression);
        UniPlusDbContext contexto = Substitute.For<UniPlusDbContext>(new DbContextOptionsBuilder<UniPlusDbContext>().Options);
        contexto.Set<RespostaDaInscricaoRecord>().Returns(tabela);
        contexto.ClearReceivedCalls();
        return contexto;
    }

    // Sem contexto: a decifragem não pode depender do banco.
    private static NomesDasInscricoes Decifrador(IUniPlusEncryptionService cifra) => new(null!, new ValorGravadoDaResposta(cifra, new RespostasCifradasLidas()));

    private static RespostaDaInscricaoRecord Texto(string nome) => new()
    {
        InscricaoId = Inscricao,
        DadoCodigo = ConjuntoBasicoDaInscricao.Nome,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = nome,
    };

    private static RespostaDaInscricaoRecord Preferencia(bool valor) => new()
    {
        InscricaoId = Inscricao,
        DadoCodigo = ConjuntoBasicoDaInscricao.DesejaNomeSocial,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.SimOuNao,
        ValorSimOuNao = valor,
    };

    private static RespostaDaInscricaoRecord Cifrada(string codigo, byte[] cifra) => new()
    {
        InscricaoId = Inscricao,
        DadoCodigo = codigo,
        Origem = OrigemDaResposta.Informada,
        ValorCifrado = cifra,
    };
}
