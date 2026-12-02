namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CorrecaoPendenteRepositoryTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task Descartar_CorrecaoComArquivo_ApagaDependentesEAgendaLimpeza()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        await PrepararPreenchimentosAsync(contexto, inscricao.Id);
        CorrecaoPendenteRepository correcoes = new(contexto, cenario.Encryption, TimeProvider.System);
        await GravarAlteracaoAsync(contexto, correcoes, inscricao.Id, Formulario(inscricao, "inicial"), "alterada");
        ArquivoDaApresentacao arquivo = await CriarArquivoDaCorrecaoAsync(contexto, inscricao.Id);
        await DescartarEPreservarEnviadoAsync(cenario, contexto, correcoes, inscricao, arquivo);
    }

    private static async Task DescartarEPreservarEnviadoAsync(CenarioDaInscricaoGravada cenario, UniPlusDbContext contexto,
        CorrecaoPendenteRepository correcoes, Inscricao inscricao, ArquivoDaApresentacao arquivo)
    {
        List<PreenchimentoDoFormularioRecord> enviados = await EnviadosAsync(contexto, inscricao.Id);
        string conteudo = await RespostasEnviadasAsync(contexto, inscricao.Id);
        int historicos = await contexto.Set<HistoricoDaResposta>().CountAsync(h => h.InscricaoId == inscricao.Id);
        DescarteDaCorrecaoPendente descarte = new(cenario.Repositorio(contexto), correcoes, new DocumentoDaInscricaoRepository(contexto), TimeProvider.System);
        (await descarte.DescartarAsync(inscricao, CancellationToken.None)).IsSuccess.Should().BeTrue();
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        await ConferirDescarteAsync(contexto, inscricao.Id, arquivo);
        (await EnviadosAsync(contexto, inscricao.Id)).Should().BeEquivalentTo(enviados);
        (await RespostasEnviadasAsync(contexto, inscricao.Id)).Should().Be(conteudo);
        (await contexto.Set<HistoricoDaResposta>().CountAsync(h => h.InscricaoId == inscricao.Id)).Should().Be(historicos);
    }

    private static async Task<ArquivoDaApresentacao> CriarArquivoDaCorrecaoAsync(UniPlusDbContext contexto, Guid inscricaoId)
    {
        Guid correcaoId = await contexto.CorrecoesPendentes.Where(c => c.InscricaoId == inscricaoId).Select(c => c.Id).SingleAsync();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().Criar().Value!;
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcaoId, exigencia, null);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id),
            inscricaoId, exigencia, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", TimeProvider.System);
        contexto.ApresentacoesDaCorrecaoPendente.Add(documento);
        contexto.ArquivosDaApresentacao.Add(arquivo);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return arquivo;
    }

    private static async Task ConferirDescarteAsync(UniPlusDbContext contexto, Guid inscricaoId, ArquivoDaApresentacao arquivo)
    {
        (await contexto.CorrecoesPendentes.AnyAsync(c => c.InscricaoId == inscricaoId)).Should().BeFalse();
        (await contexto.ApresentacoesDaCorrecaoPendente.AnyAsync(d => d.Id == arquivo.ApresentacaoDaCorrecaoPendenteId)).Should().BeFalse();
        (await contexto.ArquivosDaApresentacao.AnyAsync(a => a.Id == arquivo.Id)).Should().BeFalse();
        (await contexto.ArquivosAApagar.AnyAsync(a => a.ObjectKey == arquivo.ChaveDefinitivaPrevista)).Should().BeTrue();
        (await contexto.Set<HistoricoDoDocumento>().AnyAsync(h => h.InscricaoId == inscricaoId)).Should().BeFalse();
    }

    [Fact]
    public async Task DocumentosDaCorrecao_Gravados_ConsultaPorExigenciaPessoaEInscricao()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        await PrepararPreenchimentosAsync(contexto, inscricao.Id);
        CorrecaoPendenteRepository correcoes = new(contexto, cenario.Encryption, TimeProvider.System);
        await GravarAlteracaoAsync(contexto, correcoes, inscricao.Id, Formulario(inscricao, "inicial"), "alterada");
        await ConferirDocumentosAsync(contexto, inscricao.Id);
    }

    private static async Task ConferirDocumentosAsync(UniPlusDbContext contexto, Guid inscricaoId)
    {
        Guid correcaoId = await contexto.CorrecoesPendentes.Where(c => c.InscricaoId == inscricaoId).Select(c => c.Id).SingleAsync();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().Criar().Value!;
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcaoId, exigencia, "pessoa-1");
        DocumentoDaInscricaoRepository repositorio = new(contexto);
        await repositorio.AdicionarDocumentoDaCorrecaoAsync(documento);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        (await repositorio.ObterDocumentoDaCorrecaoAsync(correcaoId, exigencia.Id, "pessoa-1"))!.Id.Should().Be(documento.Id);
        (await repositorio.ObterDocumentoDaCorrecaoAsync(correcaoId, exigencia.Id, "outra-pessoa")).Should().BeNull();
        (await repositorio.ListarDocumentosDaCorrecaoAsync(inscricaoId)).Select(d => d.Id).Should().ContainSingle().Which.Should().Be(documento.Id);
        (await repositorio.ListarDocumentosDaCorrecaoAsync(Guid.NewGuid())).Should().BeEmpty();
    }

    [Fact]
    public async Task GravarAsync_DoisFormulariosEnviados_GravaSomenteAlteradoEPreservaEnviados()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        await PrepararPreenchimentosAsync(contexto, inscricao.Id);
        List<PreenchimentoDoFormularioRecord> enviados = await EnviadosAsync(contexto, inscricao.Id);
        string respostasEnviadas = await RespostasEnviadasAsync(contexto, inscricao.Id);
        CorrecaoPendenteRepository repositorio = new(contexto, cenario.Encryption, TimeProvider.System);
        await ConferirGravacaoAsync(contexto, repositorio, inscricao, enviados);
        (await RespostasEnviadasAsync(contexto, inscricao.Id)).Should().Be(respostasEnviadas);
        (await EnviadosAsync(contexto, inscricao.Id)).Should().BeEquivalentTo(enviados);
    }

    [Fact]
    public async Task Gravar_RetiradaEmCorrecao_PersisteIdentificadorNoConteudo()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        await PrepararPreenchimentosAsync(contexto, inscricao.Id);
        CorrecaoPendenteRepository repositorio = new(contexto, cenario.Encryption, TimeProvider.System);
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(inscricao.Id);
        Guid arquivoId = Guid.NewGuid();
        correcoes.MarcarRetirada("OUTRO", arquivoId, Formulario(inscricao, "inicial"));
        await repositorio.GravarAsync(correcoes);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        (await repositorio.ObterDaInscricaoAsync(inscricao.Id)).Todas.Single().ArquivosRetirados.Should().ContainSingle().Which.Should().Be(arquivoId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemoverArquivo_DocumentoDaCorrecaoSemOutrosArquivos_ApagaDocumento(bool vencido)
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        await PrepararPreenchimentosAsync(contexto, inscricao.Id);
        CorrecaoPendenteRepository correcoes = new(contexto, cenario.Encryption, TimeProvider.System);
        await GravarAlteracaoAsync(contexto, correcoes, inscricao.Id, Formulario(inscricao, "inicial"), "alterada");
        await ConferirRemocaoDoDocumentoAsync(contexto, inscricao.Id, vencido);
    }

    private static async Task ConferirRemocaoDoDocumentoAsync(UniPlusDbContext contexto, Guid inscricaoId, bool vencido)
    {
        Guid correcaoId = await contexto.CorrecoesPendentes.Where(c => c.InscricaoId == inscricaoId).Select(c => c.Id).SingleAsync();
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().Criar().Value!;
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcaoId, exigencia, null);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id),
            inscricaoId, exigencia, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        contexto.ApresentacoesDaCorrecaoPendente.Add(documento);
        contexto.ArquivosDaApresentacao.Add(arquivo);
        await contexto.SaveChangesAsync();
        DocumentoDaInscricaoRepository repositorio = new(contexto);
        if (vencido) await repositorio.RemoverSePendenteVencidoAsync(arquivo.Id, arquivo.ExpiraEm, static _ => Task.CompletedTask);
        else { await repositorio.RemoverArquivoAsync(arquivo); await contexto.SaveChangesAsync(); }
        (await contexto.ApresentacoesDaCorrecaoPendente.AsNoTracking().AnyAsync(d => d.Id == documento.Id)).Should().BeFalse();
    }

    private static async Task ConferirGravacaoAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, Inscricao inscricao, List<PreenchimentoDoFormularioRecord> enviados)
    {
        FormularioDaInscricao original = Formulario(inscricao, "inicial");
        await GravarAlteracaoAsync(contexto, repositorio, inscricao.Id, original, "primeira");
        CorrecaoPendenteRecord primeira = await contexto.CorrecoesPendentes.AsNoTracking().SingleAsync(x => x.InscricaoId == inscricao.Id);
        primeira.PreenchimentoId.Should().Be(enviados.Single(x => x.FormularioCodigo == "OUTRO").Id);
        await GravarAlteracaoAsync(contexto, repositorio, inscricao.Id, original, "segunda");
        CorrecaoPendenteRecord segunda = await contexto.CorrecoesPendentes.AsNoTracking().SingleAsync(x => x.InscricaoId == inscricao.Id);
        segunda.Id.Should().Be(primeira.Id);
        (await repositorio.ObterDaInscricaoAsync(segunda.InscricaoId)).Todas.Single().Formulario.Preenchimento.Respostas["B"].GetString().Should().Be("segunda");
        await VerificarUnicidadeERemocaoAsync(contexto, repositorio, segunda);
    }

    private static async Task PrepararPreenchimentosAsync(UniPlusDbContext contexto, Guid inscricaoId)
    {
        PreenchimentoDoFormularioRecord primeiro = await contexto.PreenchimentosDoFormulario.SingleAsync(p => p.InscricaoId == inscricaoId);
        primeiro.FormularioCodigo = "PRIMEIRO";
        primeiro.Situacao = SituacaoDoPreenchimento.Enviado;
        primeiro.EnviadoEm = primeiro.CreatedAt;
        contexto.PreenchimentosDoFormulario.Add(OutroPreenchimento(primeiro, inscricaoId));
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
    }

    private static PreenchimentoDoFormularioRecord OutroPreenchimento(PreenchimentoDoFormularioRecord primeiro, Guid inscricaoId) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        FormularioCodigo = "OUTRO",
        FaseChave = primeiro.FaseChave,
        VersaoConfiguracaoId = primeiro.VersaoConfiguracaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = primeiro.EnviadoEm,
        CreatedAt = primeiro.CreatedAt
    };

    private static Task<List<PreenchimentoDoFormularioRecord>> EnviadosAsync(UniPlusDbContext contexto, Guid id) =>
        contexto.PreenchimentosDoFormulario.AsNoTracking().Where(p => p.InscricaoId == id).ToListAsync();

    private static async Task<string> RespostasEnviadasAsync(UniPlusDbContext contexto, Guid id)
    {
        List<RespostaDaInscricaoRecord> respostas = await contexto.RespostasDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        List<EnderecoDaInscricaoRecord> enderecos = await contexto.EnderecosDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        List<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias = await contexto.OcorrenciasDeGrupoDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        List<AceiteDaInscricaoRecord> aceites = await contexto.AceitesDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        return JsonSerializer.Serialize(new { respostas, enderecos, ocorrencias, aceites });
    }

    private static FormularioDaInscricao Formulario(Inscricao inscricao, string valor)
    {
        Dictionary<string, JsonElement> respostas = new(inscricao.Formulario.Preenchimento.Respostas) { ["B"] = JsonSerializer.SerializeToElement(valor) };
        FormulariosDasRespostas mapa = new(new Dictionary<string, string> { ["CPF"] = "PRIMEIRO", ["B"] = "OUTRO" },
            new Dictionary<string, string>(), new Dictionary<string, string> { ["PRIMEIRO"] = "FASE", ["OUTRO"] = "FASE" });
        return FormularioDaInscricao.Reidratar(inscricao.Formulario.VersaoFormularioId, inscricao.Formulario.Preenchimento.ComRespostas(respostas),
            inscricao.Formulario.Derivados, inscricao.Formulario.DefinicoesDasRespostas, mapa);
    }

    private static async Task GravarAlteracaoAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, Guid id, FormularioDaInscricao original, string valor)
    {
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(id);
        Dictionary<string, JsonElement> respostas = new(original.Preenchimento.Respostas) { ["B"] = JsonSerializer.SerializeToElement(valor) };
        FormularioDaInscricao editado = FormularioDaInscricao.Reidratar(original.VersaoFormularioId, original.Preenchimento.ComRespostas(respostas),
            original.Derivados, original.DefinicoesDasRespostas, original.FormulariosDasRespostas);
        correcoes.Distribuir(editado, original);
        await repositorio.GravarAsync(correcoes);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
    }

    private static async Task VerificarUnicidadeERemocaoAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, CorrecaoPendenteRecord existente)
    {
        contexto.CorrecoesPendentes.Add(Duplicar(existente));
        Func<Task> gravar = async () => await contexto.SaveChangesAsync();
        DbUpdateException erro = (await gravar.Should().ThrowAsync<DbUpdateException>()).Which;
        erro.InnerException.Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        contexto.ChangeTracker.Clear();
        CorrecaoPendente correcao = (await repositorio.ObterDaInscricaoAsync(existente.InscricaoId)).Todas.Single();
        await repositorio.RemoverAsync(correcao);
        await contexto.SaveChangesAsync();
        (await repositorio.ObterDaInscricaoAsync(existente.InscricaoId)).Todas.Should().BeEmpty();
    }

    private static CorrecaoPendenteRecord Duplicar(CorrecaoPendenteRecord existente) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = existente.InscricaoId,
        PreenchimentoId = existente.PreenchimentoId,
        ConteudoCifrado = existente.ConteudoCifrado,
        CreatedAt = existente.CreatedAt
    };
}
