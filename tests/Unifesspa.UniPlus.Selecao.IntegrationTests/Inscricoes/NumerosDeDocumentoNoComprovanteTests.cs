namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComMatrizDaLeiDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

/// <summary>
/// Os CPFs informados para a composição familiar na inscrição, gravados cifrados no comprovante e mostrados só ao dono, e o nome de cada
/// familiar no título da ficha, conforme quem lê. Pessoas fictícias.
/// </summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class NumerosDeDocumentoNoComprovanteTests
{
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private const string DadoCpf = "CPF_MEMBRO_FAMILIA";
    private const string DadoNome = "NOME_MEMBRO_FAMILIA";
    private const string NomeDaMae = "Marina Exemplo";

    private const string ComprovanteInteiro =
        "SELECT row_to_json(c)::text, c.sensiveis_cifrados FROM selecao.comprovantes_inscricao c WHERE c.inscricao_id = @id";

    private const string CopiaODadoCifradoEntreOsComprovantes = """
        UPDATE selecao.comprovantes_inscricao c
        SET sensiveis_cifrados = o.sensiveis_cifrados
        FROM selecao.comprovantes_inscricao o
        WHERE c.inscricao_id = @id AND o.inscricao_id = @id AND o.instante < c.instante
        """;

    private static readonly Cpf DaMae = PersonasDeTeste.KevinCarvalho;
    private static readonly Cpf DoIrmao = PersonasDeTeste.ErickIsaacRamos;

    private static readonly Cpf DaMaeNaCorrecao = Cpf.Criar(PersonasDeTeste.Candidatas[2].Cpf).Value!;

    private readonly InscricaoDbFixture _fixture;
    private readonly CenarioDeInscricaoPublicada _cenario;

    public NumerosDeDocumentoNoComprovanteTests(InscricaoDbFixture fixture)
    {
        _fixture = fixture;
        _cenario = new CenarioDeInscricaoPublicada(fixture);
    }

    [Fact(DisplayName = "O dono vê o CPF de cada familiar na pessoa certa, a unidade não vê nenhum e o banco não os guarda em claro")]
    public async Task Envio_ComCpfDosFamiliares_DonoVeEUnidadeNaoVe()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoQuePerguntaOCpfDaFamilia(nameof(Envio_ComCpfDosFamiliares_DonoVeEUnidadeNaoVe));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());

        await EnviarAsync(db, processo, processoId, await _cenario.IniciarComoFernandaAsync(db, processoId), DaMae);

        (Inscricao inscricao, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(processoId);
        comprovantes.Should().ContainSingle().Which.IntegridadeConfere().Should().BeTrue();
        ConferirOQueODonoVe(await LerComoDonoAsync(inscricao.Id));
        await ConferirOQueAUnidadeVeAsync(inscricao);
        await ConferirGravacaoAsync(inscricao.Id);
    }

    [Theory(DisplayName = "O dono lê o nome do familiar no título; a unidade, só quando ele não é identificador, mesmo no comprovante que o tem em claro")]
    [InlineData("PESSOAL", NomeDaMae)]
    [InlineData("IDENTIFICADOR", "Integrante 1")]
    public async Task Envio_ComNomeDoFamiliar_TituloConformeQuemLe(string classificacao, string paraAUnidade)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoQuePerguntaOCpfDaFamilia(
            $"{nameof(Envio_ComNomeDoFamiliar_TituloConformeQuemLe)} {classificacao}", NomeDoMembro(classificacao));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        await EnviarAsync(db, processo, processoId, await _cenario.IniciarComoFernandaAsync(db, processoId), DaMae, nomeDaMae: NomeDaMae);
        (Inscricao inscricao, _) = await _cenario.RelerAsync(processoId);
        await GravarComNomeEmClaroAsync(inscricao.Id);

        await ConferirTituloDaMaeAsync(inscricao, numero: 1, paraAUnidade);
        await ConferirTituloDaMaeAsync(inscricao, numero: 2, paraAUnidade);
    }

    [Fact(DisplayName = "A área cifrada com os CPFs copiada de um comprovante para outro é detectada na leitura")]
    public async Task Leitura_AreaCifradaTrocada_Acusa()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoQuePerguntaOCpfDaFamilia(nameof(Leitura_AreaCifradaTrocada_Acusa));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        await EnviarAsync(db, processo, processoId, await _cenario.IniciarComoFernandaAsync(db, processoId), DaMae);
        (Inscricao enviada, _) = await _cenario.RelerAsync(processoId);
        CenarioDeInscricaoPublicada depois = new(_fixture, new RelogioFixo(new DateTimeOffset(2026, 1, 15, 12, 5, 0, TimeSpan.Zero)));
        await using UniPlusDbContext correcao = depois.CriarDbContext();
        await EnviarAsync(correcao, processo, processoId, enviada.ETag, DaMaeNaCorrecao, depois);
        (await CopiarDadoCifradoAsync(enviada.Id)).Should().Be(1);

        Func<Task> ler = () => _cenario.RelerAsync(processoId);

        (await ler.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("não pertencem");
    }

    private static ProcessoSeletivo ProcessoQuePerguntaOCpfDaFamilia(string nome, params DadoColetado[] outrosCampos)
    {
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nome);
        GrupoColetado familia = GrupoColetadoDeTeste.Agrupando(Familia, 0)
            .ComOcorrencias(0, null)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(
            [
                Campo(DadoColetadoDeTeste.Coletando(DadoCpf, 0).ComRotulo("CPF do membro").DeTexto("CPF"), "IDENTIFICADOR"),
                Campo(DadoColetadoDeTeste.Coletando(CandidatoComoMembro.DadoParentesco, 1).ComRotulo("Parentesco").DeTexto("LIVRE"), "PESSOAL"),
                .. outrosCampos,
            ])
            .Construir();
        Result definido = processo.DefinirItens([.. processo.Campos.Where(static c => c.GrupoColetadoId is null)], grupos: [familia]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
        return processo;
    }

    private static DadoColetado NomeDoMembro(string classificacao) => DadoColetadoDeTeste.Coletando(DadoNome, 2).ComRotulo("Nome").DeTexto("LIVRE")
        .ComObrigatoriedade(Obrigatoriedade.Nunca).ComClassificacao(classificacao).Construir();

    private static DadoColetado Campo(DadoColetadoDeTeste campo, string classificacao) =>
        campo.ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao(classificacao).Construir();

    private async Task EnviarAsync(
        UniPlusDbContext db, ProcessoSeletivo processo, Guid processoId, string etag, Cpf daMae,
        CenarioDeInscricaoPublicada? cenario = null, string? nomeDaMae = null)
    {
        InscricaoRequest pedido = PedidoDeEnvio(processo, RespostasDaOrigemEDasCotas(OrigemEscolar.SomentePublica, ep: true, ppi: false, renda: false)) with
        {
            Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal)
            {
                [Familia] = [Membro("mae", daMae, "PAI_OU_MAE", nomeDaMae), Membro("irmao", DoIrmao, "IRMAO")],
            },
        };

        Result<ReciboDaInscricaoDto> envio = await (cenario ?? _cenario).EnviarAsync(db, processoId, pedido, etag, "00000106");

        envio.IsSuccess.Should().BeTrue(envio.Error?.Message ?? string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
    }

    private static OcorrenciaDeGrupoInscricaoInput Membro(string id, Cpf cpf, string parentesco, string? nome = null)
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal)
        {
            [DadoCpf] = JsonSerializer.SerializeToElement(cpf.Valor),
            [CandidatoComoMembro.DadoParentesco] = JsonSerializer.SerializeToElement(parentesco),
        };
        if (nome is not null) respostas[DadoNome] = JsonSerializer.SerializeToElement(nome);
        return new(id, respostas);
    }

    // Um comprovante posterior da mesma inscrição, com o nome do familiar gravado em claro.
    private async Task GravarComNomeEmClaroAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext gravacao = _cenario.CriarDbContext();
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(StringComparer.Ordinal)
        {
            [Familia] = [new("mae", new Dictionary<string, JsonElement> { [DadoNome] = JsonSerializer.SerializeToElement(NomeDaMae) })],
        };
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(inscricaoId, "00000106", new DateTimeOffset(2026, 1, 15, 12, 5, 0, TimeSpan.Zero),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), grupos, []),
            new Dictionary<string, JsonElement>(), [], ModalidadesDoEnvio.DoComprovante(null, null));
        await _cenario.NovoRepositorioDeComprovantes(gravacao).AdicionarComprovanteAsync(comprovante);
        await gravacao.SaveChangesAsync();
    }

    private static MontadorDoComprovante Montador(UniPlusDbContext leitura)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(leitura);
        return new(
            processos, RegistroCodecs, new PrazoDaCorrecaoDaInscricao(processos, RegistroCodecs, Fuso(), DentroDoPeriodo),
            new CancelamentoDoComprovante(Fuso()));
    }

    private async Task<ComprovanteDaInscricaoDto> LerComoDonoAsync(Guid inscricaoId, int numero = 1)
    {
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        InscricaoDoDono dono = new(RepositoriosDaInscricaoDeTeste.Consultas(leitura, _fixture), UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        Result<ComprovanteDaInscricaoDto> resultado = await ObterComprovanteDaInscricaoQueryHandler.Handle(
            new ObterComprovanteDaInscricaoQuery(inscricaoId, numero), _cenario.NovoRepositorioDeComprovantes(leitura),
            Montador(leitura), dono, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static void ConferirOQueODonoVe(ComprovanteDaInscricaoDto dto) =>
        dto.Formulario.Secoes.SelectMany(static s => s.Grupos).Single(static g => g.Codigo == Familia).Ocorrencias
            .Select(static o => (o.Id, o.Itens.Single(static i => i.Rotulo == "CPF do membro").Valor!.Value.GetString()))
            .Should().Equal(("mae", DaMae.Formatado), ("irmao", DoIrmao.Formatado));

    private async Task ConferirTituloDaMaeAsync(Inscricao inscricao, int numero, string paraAUnidade)
    {
        TituloDaMae(await LerComoDonoAsync(inscricao.Id, numero)).Should().Be(NomeDaMae);
        ComprovanteDaInscricaoDto daUnidade = await LerComoUnidadeAsync(inscricao, numero);
        TituloDaMae(daUnidade).Should().Be(paraAUnidade);
        JsonSerializer.Serialize(daUnidade).Contains(NomeDaMae, StringComparison.Ordinal).Should().Be(paraAUnidade == NomeDaMae);
    }

    private static string TituloDaMae(ComprovanteDaInscricaoDto dto) =>
        dto.Formulario.Secoes.SelectMany(static s => s.Grupos).SelectMany(static g => g.Ocorrencias).Single(static o => o.Id == "mae").Titulo;

    private async Task ConferirOQueAUnidadeVeAsync(Inscricao inscricao) =>
        JsonSerializer.Serialize(await LerComoUnidadeAsync(inscricao)).Should().NotContainAny(DaMae.Valor, DaMae.Formatado, DoIrmao.Valor, DoIrmao.Formatado);

    private async Task<ComprovanteDaInscricaoDto> LerComoUnidadeAsync(Inscricao inscricao, int numero = 1)
    {
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        ComprovanteNaPosicao posicao = (await _cenario.NovoRepositorioDeComprovantes(leitura).ObterComprovanteAsync(inscricao.Id, numero))!;
        Result<ComprovanteDaInscricaoDto> resultado = await Montador(leitura).MontarAsync(inscricao, posicao,
            VisaoDoComprovante.Unidade, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private async Task ConferirGravacaoAsync(Guid inscricaoId)
    {
        await using NpgsqlConnection conexao = new(_cenario.StringDeConexao);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(ComprovanteInteiro, conexao);
        comando.Parameters.AddWithValue("id", inscricaoId);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();

        leitor.GetString(0).Should().NotContainAny(DaMae.Valor, DaMae.Formatado, DoIrmao.Valor, DoIrmao.Formatado);
        byte[] decifrada = await _fixture.Encryption.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, leitor.GetFieldValue<byte[]>(1));
        using JsonDocument area = JsonDocument.Parse(Encoding.UTF8.GetString(decifrada));
        area.RootElement.GetProperty($"{Familia}/mae/{DadoCpf}").GetString().Should().Be(DaMae.Valor);
        area.RootElement.GetProperty($"{Familia}/irmao/{DadoCpf}").GetString().Should().Be(DoIrmao.Valor);
    }

    private async Task<int> CopiarDadoCifradoAsync(Guid inscricaoId)
    {
        await using NpgsqlConnection conexao = new(_cenario.StringDeConexao);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(CopiaODadoCifradoEntreOsComprovantes, conexao);
        comando.Parameters.AddWithValue("id", inscricaoId);
        return await comando.ExecuteNonQueryAsync();
    }
}
