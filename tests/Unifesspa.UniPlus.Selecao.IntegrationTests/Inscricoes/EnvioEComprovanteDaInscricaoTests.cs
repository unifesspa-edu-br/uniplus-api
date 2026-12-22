namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComMatrizDaLeiDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

/// <summary>O envio da inscrição sobre a versão publicada, as modalidades gravadas e o comprovante emitido, relido e montado para exibir, inclusive o da correção.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class EnvioEComprovanteDaInscricaoTests
{
    private readonly CenarioDeInscricaoPublicada _cenario;
    private readonly InscricaoDbFixture _fixture;

    public EnvioEComprovanteDaInscricaoTests(InscricaoDbFixture fixture)
    {
        _fixture = fixture;
        _cenario = new CenarioDeInscricaoPublicada(fixture);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Envio_ComNomeSocialNoLogin_GravaEExibeConformeAEscolha(bool usaNomeSocial)
    {
        const string nomeSocial = "Ariel Drumond";
        _cenario.NomeSocialDoLogin = nomeSocial;
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nameof(Envio_ComNomeSocialNoLogin_GravaEExibeConformeAEscolha));
        ClassificarIdentificadores(processo);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        Result<ReciboDaInscricaoDto> envio = await EnviarComNomeSocialAsync(db, processo, processoId, etag, usaNomeSocial);
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message ?? string.Join("; ", envio.Errors.Select(static e => e.Error.Message)));
        (Inscricao inscricao, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(processoId);
        comprovantes.Should().ContainSingle().Which.IntegridadeConfere().Should().BeTrue();
        await ConferirGravacaoAsync(inscricao.Id, usaNomeSocial, nomeSocial);
        ConferirTitular(await LerComoTitularAsync(inscricao.Id), usaNomeSocial, nomeSocial);
        await ConferirUnidadeAsync(inscricao, nomeSocial);
    }

    private Task<Result<ReciboDaInscricaoDto>> EnviarComNomeSocialAsync(UniPlusDbContext db, ProcessoSeletivo processo, Guid processoId, string etag, bool usaNomeSocial)
    {
        Dictionary<string, JsonElement> respostas = RespostasDaOrigemEDasCotas(OrigemEscolar.SomentePublica, ep: true, ppi: false, renda: false);
        respostas["DESEJA_NOME_SOCIAL"] = JsonSerializer.SerializeToElement(usaNomeSocial);
        respostas["NOME_SOCIAL"] = JsonSerializer.SerializeToElement(_cenario.NomeSocialDoLogin);
        if (_cenario.NomeCivilDoLogin is { } nome)
        {
            respostas["NOME"] = JsonSerializer.SerializeToElement(nome);
        }
        return _cenario.EnviarAsync(db, processoId, PedidoDeEnvio(processo, respostas), etag, "00000105");
    }

    [Fact]
    public async Task Reenvio_ComNomeCivilAlterado_UnidadeNaoRecebeOsNomes()
    {
        _cenario.NomeSocialDoLogin = "Ariel Drumond";
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nameof(Reenvio_ComNomeCivilAlterado_UnidadeNaoRecebeOsNomes));
        ClassificarIdentificadores(processo);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        (await EnviarComNomeSocialAsync(db, processo, processoId, etag, true)).IsSuccess.Should().BeTrue();
        (Inscricao enviada, _) = await _cenario.RelerAsync(processoId);
        _cenario.NomeCivilDoLogin = "Fernanda Drumond Silva";
        (await EnviarComNomeSocialAsync(db, processo, processoId, enviada.ETag, true)).IsSuccess.Should().BeTrue();
        (Inscricao corrigida, _) = await _cenario.RelerAsync(processoId);
        await ConferirUnidadeAsync(corrigida, _cenario.NomeSocialDoLogin, 1);
        await ConferirUnidadeAsync(corrigida, _cenario.NomeSocialDoLogin, 2);
    }

    private static void ConferirTitular(ComprovanteDaInscricaoDto dto, bool usaNomeSocial, string nomeSocial)
    {
        dto.Candidato.NomeCivil.Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        dto.Candidato.UsaNomeSocial.Should().Be(usaNomeSocial);
        dto.Candidato.NomeSocial.Should().Be(usaNomeSocial ? nomeSocial : null);
        dto.Formulario.Secoes.SelectMany(static secao => secao.Itens)
            .Should().Contain(item => item.Valor.HasValue && item.Valor.Value.ValueKind == JsonValueKind.String && item.Valor.Value.GetString() == "1234567");
        dto.Candidato.NomeCivil.Should().NotBe("Não informado");
        dto.Candidato.NomeSocial.Should().NotBe("Não informado");
    }

    private static void ClassificarIdentificadores(ProcessoSeletivo processo)
    {
        string[] codigos = ["NOME", "NOME_SOCIAL", "RG_NUMERO"];
        DadoColetado[] itens = processo.Campos.Where(c => c.GrupoColetadoId is null && (codigos.Contains(c.DadoCodigo, StringComparer.Ordinal) || !ConjuntoBasicoDaInscricao.Dados.Contains(c.DadoCodigo)))
            .Select(c => codigos.Contains(c.DadoCodigo, StringComparer.Ordinal) ? DadoColetadoDeTeste.Como(c).ComClassificacao("IDENTIFICADOR").Construir() : c).ToArray();
        Result resultado = processo.DefinirItens(itens, grupos: processo.GruposColetados);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message ?? string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
    }

    private async Task ConferirGravacaoAsync(Guid inscricaoId, bool usaNomeSocial, string nomeSocial)
    {
        await using NpgsqlConnection conexao = new(_cenario.StringDeConexao);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(CenarioDaInscricaoGravada.ComprovanteCru, conexao);
        comando.Parameters.AddWithValue("id", inscricaoId);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        string respostas = leitor.GetString(0);
        string cifradas = Encoding.UTF8.GetString(await _fixture.Encryption.DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, leitor.GetFieldValue<byte[]>(1)));
        respostas.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(nomeSocial).And.NotContain("1234567");
        ConferirDadosDecifrados(cifradas, usaNomeSocial);
    }

    private static void ConferirDadosDecifrados(string cifradas, bool usaNomeSocial)
    {
        using JsonDocument envelope = JsonDocument.Parse(cifradas);
        JsonElement dados = envelope.RootElement;
        dados.GetProperty("NOME").GetString().Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        dados.GetProperty("RG_NUMERO").GetString().Should().Be("1234567");
        dados.TryGetProperty("NOME_SOCIAL", out _).Should().Be(usaNomeSocial);
        if (usaNomeSocial)
        {
            dados.GetProperty("NOME_SOCIAL").GetString().Should().Be("Ariel Drumond");
        }
        dados.TryGetProperty("CPF", out _).Should().BeFalse();
        dados.TryGetProperty("CIN_NUMERO", out _).Should().BeFalse();
    }

    private async Task ConferirUnidadeAsync(Inscricao inscricao, string nomeSocial, int numero = 1)
    {
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        ComprovanteNaPosicao posicao = (await _cenario.NovoRepositorioDeComprovantes(leitura).ObterComprovanteAsync(inscricao.Id, numero))!;
        Result<ComprovanteDaInscricaoDto> resultado = await Montador(leitura).MontarAsync(inscricao, posicao, VisaoDoComprovante.Unidade, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        string json = JsonSerializer.Serialize(resultado.Value);
        json.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(nomeSocial).And.NotContain("1234567");
        json.Should().NotContain("Fernanda Drumond Silva");
        resultado.Value!.Formulario.Secoes.SelectMany(static secao => secao.Itens)
            .Count(static item => item.Valor.HasValue && item.Valor.Value.GetRawText().Contains("PREFIRO_NAO_INFORMAR", StringComparison.Ordinal)).Should().Be(2);
        posicao.Comprovante.RespostasSensiveis.Keys.Should().Contain(["IDENTIDADE_GENERO", "ORIENTACAO_SEXUAL"]);
    }

    private async Task<ComprovanteDaInscricaoDto> LerComoTitularAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        InscricaoDoDono dono = new(RepositoriosDaInscricaoDeTeste.Consultas(leitura, _fixture), UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        Result<ComprovanteDaInscricaoDto> resultado = await ObterComprovanteDaInscricaoQueryHandler.Handle(
            new ObterComprovanteDaInscricaoQuery(inscricaoId, 1), _cenario.NovoRepositorioDeComprovantes(leitura), Montador(leitura), dono, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    [Fact(DisplayName = "O envio sobre a versão publicada grava as modalidades em que o candidato concorre e o comprovante relido as traz com o nome congelado")]
    public async Task Envio_SobreAVersaoPublicada_GravaAsModalidadesEComprova()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nameof(Envio_SobreAVersaoPublicada_GravaAsModalidadesEComprova));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);

        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(
            db, processoId, PedidoDeEnvio(processo, RespostasDaOrigemEDasCotas(OrigemEscolar.SomentePublica, ep: true, ppi: true, renda: true)),
            etag, "00000101");

        envio.IsSuccess.Should().BeTrue(envio.Error?.Message ?? string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        (Inscricao enviada, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(processoId);
        await ConferirModalidadesGravadasAsync(enviada.Id);
        ComprovanteInscricao comprovante = comprovantes.Should().ContainSingle().Subject;
        ConferirModalidadesDoComprovante(comprovante);
    }

    [Fact(DisplayName = "O envio sobre a versão publicada sem nenhuma modalidade aplicável é recusado, sem comprovante, e a inscrição continua em rascunho")]
    public async Task Envio_SemModalidade_RecusaEMantemORascunho()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoQueDerivaAModalidade(nameof(Envio_SemModalidade_RecusaEMantemORascunho));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);

        Result<ReciboDaInscricaoDto> envio = await EnviarSemModalidadeAsync(db, processo, processoId, etag);

        envio.Errors.Should().ContainSingle().Which.Field.Should().Be("CONCORRER_PCD");
        envio.Errors[0].Error.Code.Should().Be(InscricaoErrorCodes.NenhumaModalidade);
        (Inscricao inscricao, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(processoId);
        inscricao.Estado.Situacao.Should().Be(SituacaoInscricao.Rascunho);
        comprovantes.Should().BeEmpty();
    }

    [Fact(DisplayName = "O comprovante lido do banco sai montado com a versão fixada, o CPF mascarado e completo ao dono, a posição e o prazo da correção aberto")]
    public async Task ComprovanteGravado_SaiMontadoParaExibir()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nameof(ComprovanteGravado_SaiMontadoParaExibir));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        (Result<ReciboDaInscricaoDto> primeiro, _) = await EnviarECorrigirAsync(db, processo, processoId, etag, "00000104");

        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        (ComprovanteDaInscricaoDto antigo, ComprovanteDaInscricaoDto atual) = await MontarComprovantesAsync(leitura, primeiro.Value!.InscricaoId);

        ConferirComprovantesMontados(antigo, atual, processoId);
    }

    [Fact(DisplayName = "A correção que troca as modalidades emite um comprovante novo, com hash próprio, e o anterior fica como estava")]
    public async Task Correcao_QueTrocaAsModalidades_EmiteComprovanteNovo()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComAMatrizNormativa(nameof(Correcao_QueTrocaAsModalidades_EmiteComprovanteNovo));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, OpcoesDaOrigemEscolar());
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        (Result<ReciboDaInscricaoDto> primeiro, Result<ReciboDaInscricaoDto> correcao) = await EnviarECorrigirAsync(db, processo, processoId, etag, "00000103");
        (Inscricao corrigida, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(processoId);
        comprovantes.Should().HaveCount(2);
        (primeiro.Value!.NumeroDoComprovante, correcao.Value!.NumeroDoComprovante).Should().Be((1, 2), "o recibo diz a posição do comprovante emitido");
        ConferirCorrecaoDosComprovantes(comprovantes);
        (await _cenario.LinhasDaModalidadeAsync(corrigida.Id)).Select(static l => l.Codigo).Should().Equal("AC");
    }
    private async Task ConferirModalidadesGravadasAsync(Guid inscricaoId)
    {
        (await _cenario.LinhasDaModalidadeAsync(inscricaoId)).Should().Equal(
            (0, "CALCULADA", "AC"), (1, "CALCULADA", "LB_EP"), (2, "CALCULADA", "LB_PPI"),
            (3, "CALCULADA", "LI_EP"), (4, "CALCULADA", "LI_PPI"));
    }

    private static void ConferirModalidadesDoComprovante(ComprovanteInscricao comprovante)
    {
        comprovante.Modalidades!.Select(static m => (m.Codigo, m.Nome)).Should().Equal(
            ("AC", "Ampla concorrência"), ("LB_EP", "Modalidade LB_EP"), ("LB_PPI", "Modalidade LB_PPI"),
            ("LI_EP", "Modalidade LI_EP"), ("LI_PPI", "Modalidade LI_PPI"));
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    private Task<Result<ReciboDaInscricaoDto>> EnviarSemModalidadeAsync(UniPlusDbContext db, ProcessoSeletivo processo, Guid processoId, string etag)
    {
        return _cenario.EnviarAsync(
            db, processoId,
            PedidoDeEnvio(processo, new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["CONCORRER_PCD"] = JsonSerializer.SerializeToElement(false) }),
            etag, "00000102");
    }

    private async Task<(Result<ReciboDaInscricaoDto> Primeiro, Result<ReciboDaInscricaoDto> Correcao)> EnviarECorrigirAsync(UniPlusDbContext db, ProcessoSeletivo processo, Guid processoId, string etag, string numero)
    {
        Result<ReciboDaInscricaoDto> primeiro = await _cenario.EnviarAsync(
            db, processoId, PedidoDeEnvio(processo, RespostasDaOrigemEDasCotas(OrigemEscolar.SomentePublica, ep: true, ppi: false, renda: false)),
            etag, numero);
        primeiro.IsSuccess.Should().BeTrue(primeiro.Error?.Message);
        (Inscricao enviada, _) = await _cenario.RelerAsync(processoId);
        Result<ReciboDaInscricaoDto> correcao = await _cenario.EnviarAsync(
            db, processoId, PedidoDeEnvio(processo, RespostasDaOrigemEDasCotas(OrigemEscolar.SomentePublica, ep: false, ppi: false, renda: false)),
            enviada.ETag, numero);
        correcao.IsSuccess.Should().BeTrue(correcao.Error?.Message);
        return (primeiro, correcao);
    }

    private static MontadorDoComprovante Montador(UniPlusDbContext leitura)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(leitura);
        return new(
            processos, RegistroCodecs, new PrazoDaCorrecaoDaInscricao(processos, RegistroCodecs, Fuso(), DentroDoPeriodo),
            new CancelamentoDoComprovante(Fuso()));
    }

    private static void ConferirComprovantesMontados(ComprovanteDaInscricaoDto antigo, ComprovanteDaInscricaoDto atual, Guid processoId)
    {
        (antigo.Inscricao.Numero, antigo.Inscricao.Total, antigo.Inscricao.Vale, antigo.Inscricao.NumeroSeguinte).Should().Be((1, 2, false, (int?)2));
        (atual.Inscricao.Numero, atual.Inscricao.Vale, atual.Inscricao.NumeroAnterior, atual.Inscricao.NumeroSeguinte).Should().Be((2, true, (int?)1, (int?)null));
        antigo.Inscricao.PrazoDaCorrecao.Should().BeNull("o comprovante substituído não mostra prazo");
        atual.Inscricao.PrazoDaCorrecao!.Aberto.Should().BeTrue("a inscrição enviada, dentro do período, pode ser corrigida");
        atual.Candidato.CpfMascarado.Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
        atual.Processo.ProcessoSeletivoId.Should().Be(processoId);
        atual.Processo.NomeDoProcesso.Should().NotBeNullOrWhiteSpace();
        atual.Inscricao.Envio.NumeroInscricao.Should().Be("00000104");
        (antigo.Candidato.CpfCompleto, atual.Candidato.CpfCompleto).Should().Be((PersonasDeTeste.FernandaDrumond.Valor, PersonasDeTeste.FernandaDrumond.Valor));
        ComprovanteDaInscricaoDto semOCampoDoDono = atual with { Candidato = atual.Candidato with { CpfCompleto = null } };
        System.Text.Json.JsonSerializer.Serialize(semOCampoDoDono).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor, "o CPF completo só sai no campo próprio do dono");
    }

    private static void ConferirCorrecaoDosComprovantes(IReadOnlyList<ComprovanteInscricao> comprovantes)
    {
        ComprovanteInscricao anterior = comprovantes[0];
        ComprovanteInscricao novo = comprovantes[1];
        anterior.Modalidades!.Select(static m => m.Codigo).Should().Equal("AC", "LI_EP");
        anterior.IntegridadeConfere().Should().BeTrue();
        novo.Modalidades!.Select(static m => m.Codigo).Should().Equal("AC");
        novo.HashIntegridade.Should().NotBe(anterior.HashIntegridade);
        novo.IntegridadeConfere().Should().BeTrue();
    }

    private async Task<(ComprovanteDaInscricaoDto Antigo, ComprovanteDaInscricaoDto Atual)> MontarComprovantesAsync(UniPlusDbContext leitura, Guid inscricaoId)
    {
        InscricaoRepository repositorio = _cenario.NovoRepositorioDeInscricao(leitura);
        MontadorDoComprovante montador = Montador(leitura);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(inscricaoId))!;

        ComprovanteDaInscricaoDto antigo = (await montador.MontarAsync(inscricao, (await _cenario.NovoRepositorioDeComprovantes(leitura).ObterComprovanteAsync(inscricao.Id, 1))!, VisaoDoComprovante.Titular, CancellationToken.None)).Value!;
        ComprovanteDaInscricaoDto atual = (await montador.MontarAsync(inscricao, (await _cenario.NovoRepositorioDeComprovantes(leitura).ObterComprovanteAsync(inscricao.Id, 2))!, VisaoDoComprovante.Titular, CancellationToken.None)).Value!;

        return (antigo, atual);
    }
}
