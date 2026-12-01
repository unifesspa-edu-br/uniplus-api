namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class InicioComFormulariosTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Iniciar_DoisFormularios_GravaUmRascunhoPorFormulario()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (_, InscricaoDto inscricao) = await IniciarAsync(db);
        List<PreenchimentoDoFormularioRecord> linhas = await PreenchimentosAsync(db, inscricao.Id);

        linhas.Select(p => p.FormularioCodigo).Should().BeEquivalentTo("INSCRICAO", "COMPLEMENTO");
        linhas.Should().OnlyContain(p => p.Situacao == SituacaoDoPreenchimento.Rascunho);
    }

    [Fact]
    public async Task Iniciar_ComFormularioDoCpf_LigaRespostaAoProdutor()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (_, InscricaoDto inscricao) = await IniciarAsync(db);
        List<PreenchimentoDoFormularioRecord> linhas = await PreenchimentosAsync(db, inscricao.Id);
        RespostaDaInscricaoRecord cpf = await RespostaDoCpfAsync(db, inscricao.Id);

        cpf.PreenchimentoId.Should().Be(linhas.Single(p => p.FormularioCodigo == "INSCRICAO").Id);
    }

    [Fact]
    public async Task Salvar_InscricaoIniciada_NaoDuplicaPreenchimentos()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid processoId, InscricaoDto inscricao) = await IniciarAsync(db);
        List<PreenchimentoDoFormularioRecord> antes = await PreenchimentosAsync(db, inscricao.Id);
        Result<InscricaoDto> resultado = await _cenario.SalvarAsync(db, processoId, new InscricaoRequest(null, null, null, null), inscricao.ETag);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        (await PreenchimentosAsync(db, inscricao.Id)).Select(p => p.Id).Should().BeEquivalentTo(antes.Select(p => p.Id));
    }

    [Fact]
    public async Task Reler_PeloCpf_PreservaFormularioProdutor()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid processoId, _) = await IniciarAsync(db);
        Inscricao inscricao = (await _cenario.RelerAsync(processoId)).Inscricao;

        inscricao.Formulario.FormulariosDasRespostas.FormularioDoDado("CPF").Should().Be("INSCRICAO");
    }

    private Task<(Guid, InscricaoDto)> IniciarAsync(UniPlusDbContext db) =>
        _cenario.PublicarEIniciarAsync(db, ProcessosDeInscricaoDeTeste.ProcessoComFormulariosObrigatorios(
            "Inscrição com complemento", ("COMPLEMENTO", "CAMPO_EXTRA")), PersonasDeTeste.FernandaDrumond);

    private static Task<List<PreenchimentoDoFormularioRecord>> PreenchimentosAsync(UniPlusDbContext db, Guid id) =>
        db.Set<PreenchimentoDoFormularioRecord>().AsNoTracking().Where(p => p.InscricaoId == id).ToListAsync();

    private static Task<RespostaDaInscricaoRecord> RespostaDoCpfAsync(UniPlusDbContext db, Guid id) =>
        db.Set<RespostaDaInscricaoRecord>().AsNoTracking().SingleAsync(r => r.InscricaoId == id && r.DadoCodigo == "CPF");
}
