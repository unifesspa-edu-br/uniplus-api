namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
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
