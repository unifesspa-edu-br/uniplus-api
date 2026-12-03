namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RetiradaDaPessoaComDocumentoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Theory(DisplayName = "Reenviar inscrição sem familiar conserva somente arquivo apresentado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reenviar_FamiliarComDocumentoVerificadoRetirado_Aceita(bool apresentado)
    {
        CenarioDeInscricaoPublicada cenario = new(fixture);
        ProcessoSeletivo processo = ProcessoComDocumento();
        await using UniPlusDbContext db = cenario.CriarDbContext();
        (InscricaoDto inscricao, InscricaoRequest pedido, string etag) = await IniciarAsync(cenario, db, processo);
        (ApresentacaoDeDocumento documento, ArquivoDaApresentacao arquivo) = await GravarDocumentoAsync(db, inscricao.Id, processo);
        Result<ReciboDaInscricaoDto> primeiro = await cenario.EnviarAsync(db, processo.Id, pedido, etag, "00000711", documentos: new DocumentoDaInscricaoRepository(db));
        primeiro.IsSuccess.Should().BeTrue(primeiro.Error?.Message);
        if (apresentado) await MarcarApresentadoAsync(db, arquivo.Id);
        await ReenviarSemFamiliarAsync(cenario, processo, pedido);
        await ConferirArquivoAsync(cenario, documento, arquivo, apresentado);
    }

    private static ProcessoSeletivo ProcessoComDocumento()
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(Reenviar_FamiliarComDocumentoVerificadoRetirado_Aceita));
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
            Guid.CreateVersion7(), "DOCUMENTO_FAMILIAR", "Documento familiar", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(processo.CronogramaFases.Single().Id, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)).Construir();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0, grupoDoFormularioParaRepeticao: "COMPOSICAO_FAMILIAR").Value!]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static async Task<(InscricaoDto, InscricaoRequest, string)> IniciarAsync(CenarioDeInscricaoPublicada cenario, UniPlusDbContext db, ProcessoSeletivo processo)
    {
        (_, InscricaoDto inscricao) = await cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, new Dictionary<string, JsonElement>());
        Result<InscricaoDto> rascunho = await cenario.SalvarAsync(db, processo.Id, pedido, inscricao.ETag);
        rascunho.IsSuccess.Should().BeTrue(rascunho.Error?.Message);
        return (inscricao, pedido, rascunho.Value!.ETag);
    }

    private static async Task<(ApresentacaoDeDocumento, ArquivoDaApresentacao)> GravarDocumentoAsync(UniPlusDbContext db, Guid inscricaoId, ProcessoSeletivo processo)
    {
        DocumentoExigido exigencia = processo.DocumentosExigidos.Single();
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricaoId).Select(p => p.Id).SingleAsync();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimento, exigencia, "COMPOSICAO_FAMILIAR", "membro-1").Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), inscricaoId, exigencia, "application/pdf", 1024, CenarioDeInscricaoPublicada.DentroDoPeriodo, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", CenarioDeInscricaoPublicada.DentroDoPeriodo).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        db.ApresentacoesDeDocumento.Add(documento);
        db.ArquivosDaApresentacao.Add(arquivo);
        await db.SaveChangesAsync();
        return (documento, arquivo);
    }

    private static async Task MarcarApresentadoAsync(UniPlusDbContext db, Guid arquivoId) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.arquivos_da_apresentacao SET apresentado_em = {DateTimeOffset.UnixEpoch} WHERE id = {arquivoId}");

    private static async Task ReenviarSemFamiliarAsync(CenarioDeInscricaoPublicada cenario, ProcessoSeletivo processo, InscricaoRequest pedido)
    {
        (Inscricao enviada, _) = await cenario.RelerAsync(processo.Id);
        InscricaoRequest semFamiliar = pedido with { Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal) { ["COMPOSICAO_FAMILIAR"] = [] } };
        await using UniPlusDbContext db = cenario.CriarDbContext();
        Result<ReciboDaInscricaoDto> resultado = await cenario.EnviarAsync(db, processo.Id, semFamiliar, enviada.ETag, "00000711", documentos: new DocumentoDaInscricaoRepository(db));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private static async Task ConferirArquivoAsync(CenarioDeInscricaoPublicada cenario, ApresentacaoDeDocumento documento, ArquivoDaApresentacao arquivo, bool apresentado)
    {
        await using UniPlusDbContext db = cenario.CriarDbContext();
        (await db.ApresentacoesDeDocumento.AnyAsync(d => d.Id == documento.Id)).Should().BeFalse();
        ArquivoDaApresentacao? salvo = await db.ArquivosDaApresentacao.SingleOrDefaultAsync(a => a.Id == arquivo.Id);
        (await db.ArquivosAApagar.AnyAsync(a => a.ObjectKey == arquivo.ChaveDefinitivaPrevista)).Should().Be(!apresentado);
        if (!apresentado) { salvo.Should().BeNull(); return; }
        salvo.Should().NotBeNull();
        salvo!.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Retirado);
        salvo.ApresentacaoId.Should().BeNull();
        salvo.ExigenciaId.Should().Be(documento.ExigenciaId);
        salvo.RecursoId.Should().Be(documento.RecursoId);
        salvo.GrupoCodigo.Should().Be(documento.GrupoCodigo);
        salvo.MembroId.Should().Be(documento.MembroId);
    }

    [Fact(DisplayName = "Retirar pessoa do rascunho apaga seu documento e agenda a limpeza do arquivo")]
    public async Task Salvar_SemPessoa_ApagaDocumentoEAgendaArquivo()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        SalvarFamilia(inscricao, Familia("pessoa-1"));
        await _cenario.GravarAsync(inscricao);
        (Guid documento, Guid arquivo, string chave) = await GravarDocumentoAsync(inscricao.Id);
        await RetirarPessoaAsync(inscricao.Id);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (await db.OcorrenciasDeGrupoDaInscricao.AnyAsync(p => p.InscricaoId == inscricao.Id)).Should().BeFalse();
        (await db.ApresentacoesDeDocumento.AnyAsync(d => d.Id == documento)).Should().BeFalse();
        (await db.ArquivosDaApresentacao.AnyAsync(a => a.Id == arquivo)).Should().BeFalse();
        (await db.ArquivosAApagar.AnyAsync(a => a.ObjectKey == chave)).Should().BeTrue();
    }

    private static void SalvarFamilia(Inscricao inscricao, Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> familia) =>
        inscricao.Salvar(PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(), familia, []), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();

    private async Task<(Guid, Guid, string)> GravarDocumentoAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricaoId).Select(p => p.Id).SingleAsync();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
            Guid.CreateVersion7(), "LAUDO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal)).Construir();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimento, exigencia, "COMPOSICAO_FAMILIAR", "pessoa-1").Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), inscricaoId, exigencia, "application/pdf", 1024, Relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", Relogio).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        db.ApresentacoesDeDocumento.Add(documento);
        db.ArquivosDaApresentacao.Add(arquivo);
        await db.SaveChangesAsync();
        return (documento.Id, arquivo.Id, arquivo.ChaveDefinitivaPrevista);
    }

    private async Task RetirarPessoaAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoRepository repositorio = new(db, fixture.Encryption, new CalculadorDoIndiceCegoDoCpf(fixture.BlindIndex), Relogio, _cenario.Comprovantes(db), new DocumentoDaInscricaoRepository(db), new RespostasCifradasLidas());
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(id))!;
        SalvarFamilia(inscricao, Familia());
        await repositorio.AtualizarAsync(inscricao);
        await db.SaveChangesAsync();
    }

    private static readonly TimeProvider Relogio = new RelogioDaRetirada();

    private sealed class RelogioDaRetirada : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }
}
