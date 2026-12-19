namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class TabelasDoConflitoDoRetornoDoInepTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task Salvar_DuasPrimeirasDecisoes_RecusaSegunda()
    {
        Cenario cenario = await CriarCenarioAsync();
        await SalvarEntidadeAsync(Decidir(cenario, cenario.Avaliacao, null));
        await ConferirViolacaoAsync(Decidir(cenario, cenario.Avaliacao, null), "23505", "ux_decisoes_do_conflito_do_inep_primeira");
    }

    [Fact]
    public async Task Salvar_DuasSubstituicoesDaMesmaDecisao_RecusaSegunda()
    {
        Cenario cenario = await CriarCenarioAsync();
        DecisaoDoConflitoDoInep anterior = Decidir(cenario, cenario.Avaliacao, null);
        await SalvarEntidadeAsync(anterior);
        await SalvarEntidadeAsync(Decidir(cenario, cenario.Avaliacao, anterior.Id));
        await ConferirViolacaoAsync(Decidir(cenario, cenario.Avaliacao, anterior.Id), "23505", "ux_decisoes_do_conflito_do_inep_substitui");
    }

    [Fact]
    public async Task Salvar_SubstituicaoDeOutroCurso_RecusaDecisao()
    {
        Cenario cenario = await CriarCenarioAsync();
        DecisaoDoConflitoDoInep anterior = Decidir(cenario, cenario.Avaliacao, null);
        await SalvarEntidadeAsync(anterior);
        await ConferirViolacaoAsync(Decidir(cenario, cenario.OutraAvaliacao, anterior.Id), "23503", "fk_decisoes_do_conflito_do_inep_anterior");
    }

    [Fact]
    public async Task Salvar_LinhasComMesmoNumero_RecusaSegunda()
    {
        Cenario cenario = await CriarCenarioAsync();
        LinhaDoConflitoDoRetorno duplicada = LinhaDoConflitoDoRetorno.Criar(cenario.Linha.OcorrenciaId, LinhasEmConflito(cenario.Linha.NumeroDaLinha)[0]);
        await ConferirViolacaoAsync(duplicada, "23505", "ux_linhas_do_conflito_do_retorno_ocorrencia_numero");
    }

    [Fact]
    public async Task Salvar_NotasDaMesmaArea_RecusaSegunda()
    {
        Cenario cenario = await CriarCenarioAsync();
        NotaDaLinhaDoConflito duplicada = NotaDaLinhaDoConflito.Criar(cenario.Linha.Id, Areas()[0]);
        await ConferirViolacaoAsync(duplicada, "23505", "ux_notas_da_linha_do_conflito_linha_area");
    }

    [Fact]
    public async Task Salvar_AvaliacoesDaMesmaLinhaECurso_RecusaSegunda()
    {
        Cenario cenario = await CriarCenarioAsync();
        AvaliacaoDoConflito duplicada = Avaliar(cenario.Linha, cenario.Inscricao, cenario.Avaliacao.OfertaCursoId);
        await ConferirViolacaoAsync(duplicada, "23505", "uq_avaliacoes_do_conflito_linha_curso");
    }

    private async Task<Cenario> CriarCenarioAsync()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        LoteDeNotasDoEnem lote = NovoLote(escopo, new([], [], [new(inscricao, LinhasEmConflito(2, 3))]), Hash, DateTimeOffset.UtcNow);
        await SalvarAsync(fixture, lote);
        LinhaDoConflitoDoRetorno linha = lote.Ocorrencias.Single().LinhasDoConflito.First();
        AvaliacaoDoConflito avaliacao = Avaliar(linha, inscricao, Guid.CreateVersion7());
        AvaliacaoDoConflito outra = Avaliar(linha, inscricao, Guid.CreateVersion7());
        await SalvarEntidadeAsync(avaliacao);
        await SalvarEntidadeAsync(outra);
        return new(escopo, inscricao, linha, avaliacao, outra);
    }

    private static AvaliacaoDoConflito Avaliar(LinhaDoConflitoDoRetorno linha, Guid inscricao, Guid curso) =>
        AvaliacaoDoConflito.Criar(linha.Id, linha.OcorrenciaId, new(inscricao, linha.NumeroDaLinha, curso, "GERAL", new(600m, 1m)));

    private static DecisaoDoConflitoDoInep Decidir(Cenario cenario, AvaliacaoDoConflito avaliacao, Guid? anterior) =>
        DecisaoDoConflitoDoInep.Registrar(avaliacao, cenario.Escopo.VersaoId, Guid.CreateVersion7(),
            TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", null, DateTimeOffset.UtcNow), anterior).Value ?? throw new InvalidOperationException("Decisão inválida.");

    private async Task SalvarEntidadeAsync(object entidade)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(entidade);
        await contexto.SaveChangesAsync();
    }

    private async Task ConferirViolacaoAsync(object entidade, string estado, string restricao)
    {
        Func<Task> salvar = () => SalvarEntidadeAsync(entidade);
        DbUpdateException erro = (await salvar.Should().ThrowAsync<DbUpdateException>()).Which;
        PostgresException postgres = erro.InnerException.Should().BeOfType<PostgresException>().Subject;
        postgres.SqlState.Should().Be(estado);
        postgres.ConstraintName.Should().Be(restricao);
    }

    private sealed record Cenario(Escopo Escopo, Guid Inscricao, LinhaDoConflitoDoRetorno Linha,
        AvaliacaoDoConflito Avaliacao, AvaliacaoDoConflito OutraAvaliacao);
}
