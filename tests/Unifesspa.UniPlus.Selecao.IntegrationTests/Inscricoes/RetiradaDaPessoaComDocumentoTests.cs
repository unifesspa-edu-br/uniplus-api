namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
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
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(documento.Id, inscricaoId, exigencia, "application/pdf", 1024, Relogio, TimeSpan.FromMinutes(15)).Value!;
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
        InscricaoRepository repositorio = new(db, fixture.Encryption, new CalculadorDoIndiceCegoDoCpf(fixture.BlindIndex), Relogio, _cenario.Comprovantes(db), new DocumentoDaInscricaoRepository(db));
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
