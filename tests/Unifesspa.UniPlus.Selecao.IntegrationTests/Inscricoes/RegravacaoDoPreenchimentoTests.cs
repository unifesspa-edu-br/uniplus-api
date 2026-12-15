namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RegravacaoDoPreenchimentoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "Reler e regravar sem mudança conserva o preenchimento de cada linha")]
    public async Task Regravar_SemMudanca_ConservaPreenchimentoDasLinhas()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        inscricao.Salvar(PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("NOME_SOCIAL", "Ariel")), Familia("pessoa-1"), [AceiteDoTermoDeVeracidade()]), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);
        List<(Guid, Guid)> antes = await LinhasAsync(inscricao.Id);
        await RegravarAsync(inscricao.Id);
        (await LinhasAsync(inscricao.Id)).Should().BeEquivalentTo(antes);
        antes.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Enviar_FormularioSomenteDeDocumentos_GravaPreenchimentoEnviado()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await _cenario.GravarAsync(inscricao);
        Guid preenchimentoId = await AcrescentarFormularioDeDocumentosAsync(inscricao);
        int revisaoOriginal = inscricao.Revisao;
        Submeter(inscricao);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        await _cenario.Repositorio(db).AtualizarAsync(inscricao, [FormularioDeTeste.CodigoDaInscricao, "DOCUMENTOS"], DateTimeOffset.UnixEpoch, revisaoOriginal);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        PreenchimentoDoFormularioRecord gravado = await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == preenchimentoId);
        gravado.Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        gravado.EnviadoPor.Should().Be(inscricao.Titular.ContaId);
        gravado.EnviadoEm.Should().NotBeNull();
    }

    private static void Submeter(Inscricao inscricao) =>
        inscricao.Submeter("00000123", PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null),
            Respostas(), SemGrupos(), []), Admitidas, new ApuracaoDoEnvio(FormularioDeTeste.AvaliacaoSemOcultos,
            Respostas(), DefinicoesDosDerivados, [], null), PrecondicaoDe(inscricao), DateTimeOffset.UnixEpoch).IsSuccess.Should().BeTrue();

    private async Task<Guid> AcrescentarFormularioDeDocumentosAsync(Inscricao inscricao)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Guid id = Guid.CreateVersion7();
        db.PreenchimentosDoFormulario.Add(FormularioDeDocumentos(inscricao, id));
        DocumentoExigido exigencia = ExigenciaDeDocumento();
        db.ApresentacoesDeDocumento.Add(ApresentacaoDeDocumento.Criar(inscricao.Id, id, exigencia, null, null).Value!);
        await db.SaveChangesAsync();
        return id;
    }

    private static PreenchimentoDoFormularioRecord FormularioDeDocumentos(Inscricao inscricao, Guid id) => new()
    {
        Id = id,
        InscricaoId = inscricao.Id,
        FormularioCodigo = "DOCUMENTOS",
        FaseChave = "FASE",
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        VersaoConfiguracaoId = inscricao.Formulario.VersaoFormularioId,
        CreatedAt = DateTimeOffset.UnixEpoch,
        UpdatedAt = DateTimeOffset.UnixEpoch,
    };

    private static DocumentoExigido ExigenciaDeDocumento() => DocumentoExigido.Criar(
        ChaveLocal.Criar("exigencia_laudo").Value!,
        new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(Guid.CreateVersion7(), null, FormulariosDoProcessoDeTeste.Codigo("DOCUMENTOS")),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(false, null, []),
            RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!), null)).Value!;

    private Task<List<(Guid, Guid)>> LinhasAsync(Guid id) => _cenario.ConsultarAsync("""
        SELECT id, preenchimento_id FROM selecao.respostas_da_inscricao WHERE inscricao_id = @id
        UNION ALL SELECT id, preenchimento_id FROM selecao.enderecos_da_inscricao WHERE inscricao_id = @id
        UNION ALL SELECT id, preenchimento_id FROM selecao.grupos_da_inscricao WHERE inscricao_id = @id
        UNION ALL SELECT id, preenchimento_id FROM selecao.aceites_da_inscricao WHERE inscricao_id = @id
        UNION ALL SELECT id, preenchimento_id FROM selecao.apresentacoes_de_documento WHERE inscricao_id = @id
        """, id, static linha => (linha.GetGuid(0), linha.GetGuid(1)));

    private async Task RegravarAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoRepository repositorio = _cenario.Repositorio(db);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(id))!;
        await repositorio.AtualizarAsync(inscricao);
        await db.SaveChangesAsync();
    }
}
