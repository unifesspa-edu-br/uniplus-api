namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ComprovanteInscricaoTests
{
    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly Guid Oferta = Guid.CreateVersion7();
    private static readonly DateTimeOffset Instante = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

    public sealed record Conteudo(
        string Numero,
        DateTimeOffset Instante,
        Guid? Oferta,
        Dictionary<string, JsonElement> Respostas,
        Dictionary<string, JsonElement> Derivados,
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos,
        List<AceiteDeTermo> Aceites,
        List<ModalidadeDeConcorrencia>? Modalidades,
        List<DocumentoDoComprovante> Documentos,
        Guid? OfertaSegundaOpcao = null,
        List<ModalidadeDeConcorrencia>? ModalidadesSegundaOpcao = null);

    private static Conteudo Base() => new(
        "00000001",
        Instante,
        Oferta,
        Valores(("NOME_SOCIAL", "Ariel Drumond")),
        Valores(("UF_RESIDENCIA", "MS")),
        new(StringComparer.Ordinal)
        {
            ["COMPOSICAO_FAMILIAR"] = [new OcorrenciaDeGrupoInscricao("membro-1", Valores(("PARENTESCO_MEMBRO_FAMILIA", "MAE")))],
        },
        [new AceiteDeTermo(FormularioDeTeste.CodigoDaInscricao, "VERACIDADE", Guid.Parse("01a12693-0000-7000-8000-000000000001"), new string('a', 64))],
        [new ModalidadeDeConcorrencia("AC", "Ampla concorrência", 0), new ModalidadeDeConcorrencia("LI_EP", "Escola pública", 1)],
        [Laudo()]);

    private static DocumentoDoComprovante Laudo() => new(
        Guid.Parse("01a12693-0000-7000-8000-0000000000d1"), "LAUDO_MEDICO", "Laudo médico", true, "SATISFEITA", null,
        "Sem o documento Laudo médico, a vantagem que você pleiteia não será concedida.",
        [new ArquivoDoComprovante(new string('b', 64), 2048, "PDF")]);

    private static Dictionary<string, JsonElement> Valores(params (string Dado, string Valor)[] valores) =>
        valores.ToDictionary(static v => v.Dado, static v => JsonSerializer.SerializeToElement(v.Valor), StringComparer.Ordinal);

    private static string Hash(Conteudo c) =>
        ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, c.OfertaSegundaOpcao), c.Respostas, c.Grupos, c.Aceites),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, c.ModalidadesSegundaOpcao)).HashIntegridade;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Emitir_ListaDeEspera_GravaEConfereIntegridade(bool indicada)
    {
        Conteudo c = Base();
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null, indicada ? c.Oferta : null), c.Respostas, c.Grupos, c.Aceites);
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            preenchimento, c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));
        comprovante.OfertaCursoListaDeEsperaId.Should().Be(indicada ? c.Oferta : null);
        comprovante.IntegridadeConfere().Should().BeTrue();
        if (indicada) comprovante.HashIntegridade.Should().NotBe(Hash(c));
        else comprovante.HashIntegridade.Should().Be(Hash(c));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(1, null)]
    [InlineData(null, 1)]
    public void IntegridadeConfere_ListaDeEsperaAlterada_Acusa(int? original, int? adulterada)
    {
        Conteudo c = Base();
        Guid segunda = Guid.CreateVersion7();
        Guid? Escolha(int? ordem) => ordem == 1 ? c.Oferta : ordem == 2 ? segunda : null;
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, segunda, Escolha(original)), c.Respostas, c.Grupos, c.Aceites);
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            preenchimento, c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));
        comprovante.IntegridadeConfere().Should().BeTrue();

        using ContextoDeAdulteracao contexto = new();
        contexto.Entry(comprovante).Property(c => c.OfertaCursoListaDeEsperaId).CurrentValue = Escolha(adulterada);

        comprovante.IntegridadeConfere().Should().BeFalse();
    }

    private sealed class ContextoDeAdulteracao : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            EntityTypeBuilder<ComprovanteInscricao> comprovante = modelBuilder.Entity<ComprovanteInscricao>();
            comprovante.Ignore(c => c.Respostas);
            comprovante.Ignore(c => c.Derivados);
            comprovante.Ignore(c => c.Grupos);
            comprovante.Ignore(c => c.Aceites);
            comprovante.Ignore(c => c.Documentos);
            comprovante.Ignore(c => c.RespostasSensiveis);
            comprovante.Ignore(c => c.Modalidades);
            comprovante.Ignore(c => c.ModalidadesSegundaOpcao);
        }
    }

    [Fact(DisplayName = "O mesmo conteúdo dá o mesmo hash, em qualquer emissão")]
    public void Hash_MesmoConteudo_MesmoHash()
    {
        string primeiro = Hash(Base());

        Hash(Base()).Should().Be(primeiro);
        primeiro.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    public static TheoryData<string, Func<Conteudo, Conteudo>> MudancasNoConteudo => new()
    {
        { "número", static c => c with { Numero = "00000002" } },
        { "instante", static c => c with { Instante = c.Instante.AddSeconds(1) } },
        { "instante no microssegundo", static c => c with { Instante = c.Instante.AddMicroseconds(1) } },
        { "oferta", static c => c with { Oferta = null } },
        { "resposta", static c => c with { Respostas = Valores(("NOME_SOCIAL", "Ariel D.")) } },
        { "derivado", static c => c with { Derivados = Valores(("UF_RESIDENCIA", "PA")) } },
        { "grupo", static c => c with { Grupos = new(StringComparer.Ordinal) } },
        { "aceite", static c => c with { Aceites = [] } },
    };

    public static TheoryData<string, Func<Conteudo, Conteudo>> MudancasNosDocumentos => new()
    {
        { "situação do documento", static c => c with { Documentos = [Laudo() with { Situacao = "PENDENTE", Arquivos = [] }] } },
        { "arquivo do documento", static c => c with { Documentos = [Laudo() with { Arquivos = [new ArquivoDoComprovante(new string('c', 64), 2048, "PDF")] }] } },
        { "consequência do documento", static c => c with { Documentos = [Laudo() with { ConsequenciaDoDescumprimento = null }] } },
        { "lista de documentos", static c => c with { Documentos = [] } },
    };

    public static TheoryData<string, Func<Conteudo, Conteudo>> MudancasNasModalidades => new()
    {
        { "modalidade", static c => c with { Modalidades = [new ModalidadeDeConcorrencia("AC", "Ampla concorrência", 0)] } },
        { "nome da modalidade", static c => c with { Modalidades = [new ModalidadeDeConcorrencia("AC", "Ampla", 0), new ModalidadeDeConcorrencia("LI_EP", "Escola pública", 1)] } },
        { "seção das modalidades", static c => c with { Modalidades = null } },
        { "2ª opção", static c => c with { OfertaSegundaOpcao = Guid.Parse("01a12693-0000-7000-8000-0000000000bb") } },
        { "modalidades da 2ª opção", static c => c with { ModalidadesSegundaOpcao = [new ModalidadeDeConcorrencia("AC", "Ampla concorrência", 0)] } },
    };

    [Theory(DisplayName = "Qualquer mudança no conteúdo comprovado muda o hash")]
    [MemberData(nameof(MudancasNoConteudo))]
    [MemberData(nameof(MudancasNosDocumentos))]
    [MemberData(nameof(MudancasNasModalidades))]
    public void Hash_ConteudoDiferente_HashDiferente(string campo, Func<Conteudo, Conteudo> mudar)
    {
        ArgumentNullException.ThrowIfNull(mudar);

        Hash(mudar(Base())).Should().NotBe(Hash(Base()), $"o hash cobre {campo}");
    }

    [Fact(DisplayName = "O comprovante sem dado sensível tem o hash golden, com ou sem a lista vazia de sensíveis")]
    public void Hash_SemSensiveis_ContinuaIgual()
    {
        Conteudo c = Base() with { Oferta = Guid.Parse("01a12693-0000-7000-8000-0000000000aa") };

        ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), c.Respostas, c.Grupos, c.Aceites).ComRespostasSensiveis(new Dictionary<string, JsonElement>()),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null))
            .HashIntegridade.Should().Be(Hash(c)).And.Be("5d757a55ba2a6727c97e9f3bde0edf0e859bc5182a027cc7ad64fbaf1db6e289", "o hash do conteúdo canônico, com a lista de documentos, é estável");
    }

    [Fact]
    public void IntegridadeConfere_ComprovanteAnteriorAoNomeDaOferta_MantemCodigo()
    {
        Conteudo c = Base() with { Oferta = Guid.Parse("01a12693-0000-7000-8000-0000000000aa") };
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), c.Respostas, c.Grupos, c.Aceites),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));

        comprovante.HashIntegridade.Should().Be("5d757a55ba2a6727c97e9f3bde0edf0e859bc5182a027cc7ad64fbaf1db6e289");
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    [Fact(DisplayName = "O comprovante sem documentos tem o hash golden")]
    public void Hash_SemDocumentos_TemOHashGolden()
    {
        Conteudo c = Base() with { Oferta = Guid.Parse("01a12693-0000-7000-8000-0000000000aa"), Documentos = [] };

        Hash(c).Should().Be("5e55e13f83e5608d188352026ad21066f1c69ab8e8b2b848b86e07ea2dbaf80b");
    }

    [Fact(DisplayName = "O comprovante emitido com microssegundos no instante tem a integridade conferida")]
    public void IntegridadeConfere_InstanteComMicrossegundos_Confere()
    {
        Conteudo c = Base() with { Instante = Instante.AddMicroseconds(123456) };

        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), c.Respostas, c.Grupos, c.Aceites),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));

        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    [Fact(DisplayName = "O hash cobre os códigos dos dados sensíveis e nunca os valores")]
    public void Hash_Sensiveis_CobreOsCodigosENaoOsValores()
    {
        Conteudo c = Base();
        string Emitir(string genero) => ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), c.Respostas, c.Grupos, c.Aceites).ComRespostasSensiveis(Valores(("IDENTIDADE_GENERO", genero))),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null)).HashIntegridade;

        Emitir("PESSOA_CIS").Should().Be(Emitir("PESSOA_NAO_BINARIA"), "o valor fica fora do hash: de poucas opções, seria recuperável por tentativa");
        Emitir("PESSOA_CIS").Should().NotBe(Hash(c), "o código do dado sensível está no hash");
    }

    [Fact(DisplayName = "Apagar os dados sensíveis do comprovante emitido com eles faz a integridade acusar")]
    public void IntegridadeConfere_SensiveisApagados_Acusa()
    {
        Conteudo c = Base();
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), c.Respostas, c.Grupos, c.Aceites).ComRespostasSensiveis(Valores(("IDENTIDADE_GENERO", "PESSOA_CIS"))),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));
        comprovante.IntegridadeConfere().Should().BeTrue();

        comprovante.RestaurarSensiveis(new Dictionary<string, JsonElement>());

        comprovante.IntegridadeConfere().Should().BeFalse();
    }

    [Fact(DisplayName = "TodasAsRespostas junta as respostas comuns e as sensíveis de cifra individual")]
    public void TodasAsRespostas_JuntaComunsESensiveis()
    {
        Conteudo c = Base();
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), Valores(("APELIDO", "Nanda")), c.Grupos, c.Aceites).ComRespostasSensiveis(Valores(("IDENTIDADE_GENERO", "PESSOA_CIS"))),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));

        comprovante.TodasAsRespostas().Keys.Should().BeEquivalentTo(["APELIDO", "IDENTIDADE_GENERO"]);
    }

    [Fact(DisplayName = "As respostas da unidade incluem as comuns e apenas as de cifra individual da área cifrada")]
    public void RespostasDaUnidade_ComIdentificadorECifraIndividual_ExcluiIdentificador()
    {
        Conteudo c = Base();
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), Valores(("APELIDO", "Pessoa fictícia")), c.Grupos, c.Aceites),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));
        comprovante.RestaurarSensiveis(Valores(("CPF", "identificador fictício"), ("IDENTIDADE_GENERO", "PESSOA_CIS"), ("ORIENTACAO_SEXUAL", "BISSEXUAL")));

        IReadOnlyDictionary<string, JsonElement> respostas = comprovante.RespostasDaUnidade();
        respostas.Keys.Should().BeEquivalentTo(["APELIDO", "IDENTIDADE_GENERO", "ORIENTACAO_SEXUAL"]);
        respostas["APELIDO"].GetString().Should().Be("Pessoa fictícia");
        respostas["IDENTIDADE_GENERO"].GetString().Should().Be("PESSOA_CIS");
        respostas["ORIENTACAO_SEXUAL"].GetString().Should().Be("BISSEXUAL");
    }

    [Fact(DisplayName = "A posição vale só no último comprovante, e os vizinhos faltam nas pontas")]
    public void ComprovanteNaPosicao_ValeEVizinhos()
    {
        Conteudo c = Base();
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(Inscricao, c.Numero, c.Instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(c.Oferta, null), c.Respostas, c.Grupos, c.Aceites),
            c.Derivados, c.Documentos, ModalidadesDoEnvio.DoComprovante(c.Modalidades, null));

        ComprovanteNaPosicao primeiro = new(comprovante, 1, 3);
        ComprovanteNaPosicao ultimo = new(comprovante, 3, 3);
        ComprovanteNaPosicao unico = new(comprovante, 1, 1);

        (primeiro.Vale, primeiro.NumeroAnterior, primeiro.NumeroSeguinte).Should().Be((false, (int?)null, (int?)2));
        (ultimo.Vale, ultimo.NumeroAnterior, ultimo.NumeroSeguinte).Should().Be((true, (int?)2, (int?)null));
        (unico.Vale, unico.NumeroAnterior, unico.NumeroSeguinte).Should().Be((true, (int?)null, (int?)null));
    }
}
