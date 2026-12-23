namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>O preenchimento de uma convocação que nasce do envio de um arquivo, e o documento que passa de uma a outra.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class PreenchimentoDaConvocacaoPorArquivoTests(InscricaoDbFixture fixture)
{
    private const string Habilitacao = "HABILITACAO";
    private const string Fase = "fase_habilitacao";
    private const string Dado = "TELEFONE_DA_HABILITACAO";

    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);
    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2026, 2, 5, 12, 0, 0, TimeSpan.Zero));

    [Fact(DisplayName = "O preenchimento criado sem respostas leva a versão, a fase e a modalidade da chamada, e o pedido seguinte o reaproveita")]
    public async Task ObterOuCriar_DuasVezes_CriaUmSoRegistroComOsDadosDaChamada()
    {
        Inscricao inscricao = await GravarInscricaoAsync();
        ConvocacaoDoPreenchimento convocacao = NovaConvocacao();

        Guid criado = await ObterOuCriarAsync(inscricao.Id, convocacao);
        Guid obtido = await ObterOuCriarAsync(inscricao.Id, convocacao);

        obtido.Should().Be(criado);
        ConferirRegistro((await DeConvocacoesAsync(inscricao.Id)).Should().ContainSingle().Which, criado, convocacao);
    }

    [Fact(DisplayName = "O rascunho salvo depois de criado o preenchimento é guardado nele, sem criar outro")]
    public async Task GravarRascunho_PreenchimentoJaCriado_UsaOMesmo()
    {
        Inscricao inscricao = await GravarInscricaoAsync();
        ConvocacaoDoPreenchimento convocacao = NovaConvocacao();
        Guid criado = await ObterOuCriarAsync(inscricao.Id, convocacao);

        await GravarRascunhoAsync(inscricao, convocacao);

        (await DeConvocacoesAsync(inscricao.Id)).Should().ContainSingle().Which.Id.Should().Be(criado);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (await db.RespostasDaInscricao.AsNoTracking().SingleAsync(r => r.InscricaoId == inscricao.Id && r.DadoCodigo == Dado))
            .PreenchimentoId.Should().Be(criado);
    }

    [Fact(DisplayName = "O documento enviado numa convocação passa ao preenchimento da seguinte, com o arquivo, sem criar outro")]
    public async Task PassarAoPreenchimento_OutraConvocacao_MantemODocumentoEOArquivo()
    {
        Inscricao inscricao = await GravarInscricaoAsync();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().Construir();
        (Guid documentoId, Guid arquivoId) = await GravarDocumentoAsync(inscricao.Id, exigencia);

        Guid segundo = await ReceberNaConvocacaoAsync(inscricao.Id, exigencia.Id, NovaConvocacao());

        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (await db.ApresentacoesDeDocumento.AsNoTracking().Where(a => a.InscricaoId == inscricao.Id).ToListAsync())
            .Should().ContainSingle().Which.Should().BeEquivalentTo(new { Id = documentoId, PreenchimentoId = segundo });
        (await db.ArquivosDaApresentacao.AsNoTracking().SingleAsync(a => a.Id == arquivoId)).ApresentacaoId.Should().Be(documentoId);
    }

    private void ConferirRegistro(PreenchimentoDoFormularioRecord registro, Guid id, ConvocacaoDoPreenchimento convocacao) =>
        registro.Should().BeEquivalentTo(new
        {
            Id = id,
            FormularioCodigo = Habilitacao,
            FaseChave = Fase,
            convocacao.VersaoConfiguracaoId,
            ConvocacaoId = (Guid?)convocacao.Id,
            ModalidadeCodigo = "LB_EP",
            ModalidadeNome = "Modalidade LB_EP",
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
            CreatedAt = _relogio.GetUtcNow(),
        });

    private static ConvocacaoDoPreenchimento NovaConvocacao() =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), Fase, new("LB_EP", "Modalidade LB_EP"));

    private async Task<Inscricao> GravarInscricaoAsync()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await _cenario.GravarAsync(inscricao);
        return inscricao;
    }

    private PreenchimentoDaConvocacaoRepository Repositorio(UniPlusDbContext db)
    {
        ValorGravadoDaResposta valores = new(_cenario.Encryption, new RespostasCifradasLidas());
        return new(db, valores, new DocumentoDaInscricaoRepository(db),
            new HistoricoDasRespostasNoEnvio(new HistoricoDaInscricaoRepository(db), valores), _relogio);
    }

    private async Task<Guid> ObterOuCriarAsync(Guid inscricaoId, ConvocacaoDoPreenchimento convocacao)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Guid id = await Repositorio(db).ObterOuCriarAsync(inscricaoId, convocacao, Habilitacao, CancellationToken.None);
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<List<PreenchimentoDoFormularioRecord>> DeConvocacoesAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        return await db.PreenchimentosDoFormulario.AsNoTracking()
            .Where(p => p.InscricaoId == inscricaoId && p.ConvocacaoId != null).ToListAsync();
    }

    private async Task GravarRascunhoAsync(Inscricao inscricao, ConvocacaoDoPreenchimento convocacao)
    {
        PreenchimentoDoCandidato respondido = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas((Dado, "94999990000")), SemGrupos(), []);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        await Repositorio(db).GravarRascunhoAsync(
            PreenchimentoDaConvocacao.Abrir(inscricao, convocacao, Habilitacao, respondido, [], AdmitidasNaHabilitacao()), CancellationToken.None);
        await db.SaveChangesAsync();
    }

    private static RespostasAdmitidas AdmitidasNaHabilitacao() => new(
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal) { [Dado] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false) },
        new HashSet<string>(StringComparer.Ordinal) { Dado },
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
        new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(),
        new FormulariosDasRespostas([KeyValuePair.Create(Dado, Habilitacao)], [], [KeyValuePair.Create(Habilitacao, Fase)]));

    private async Task<(Guid DocumentoId, Guid ArquivoId)> GravarDocumentoAsync(Guid inscricaoId, DocumentoExigido exigencia)
    {
        Guid primeiro = await ObterOuCriarAsync(inscricaoId, NovaConvocacao());
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricaoId, primeiro, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), inscricaoId,
            exigencia, "application/pdf", 1024, _relogio, TimeSpan.FromMinutes(15)).Value!;
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        DocumentoDaInscricaoRepository repositorio = new(db);
        await repositorio.AdicionarApresentacaoAsync(documento);
        await repositorio.AdicionarArquivoAsync(arquivo);
        await db.SaveChangesAsync();
        return (documento.Id, arquivo.Id);
    }

    // O preenchimento novo e a mudança do documento são gravados juntos, como no envio de um arquivo.
    private async Task<Guid> ReceberNaConvocacaoAsync(Guid inscricaoId, Guid exigenciaId, ConvocacaoDoPreenchimento convocacao)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ApresentacaoDeDocumento documento = (await new DocumentoDaInscricaoRepository(db)
            .ObterApresentacaoVigenteAsync(inscricaoId, exigenciaId, null, null))!;
        Guid preenchimentoId = await Repositorio(db).ObterOuCriarAsync(inscricaoId, convocacao, Habilitacao, CancellationToken.None);
        documento.PassarAoPreenchimento(preenchimentoId);
        await db.SaveChangesAsync();
        return preenchimentoId;
    }
}
