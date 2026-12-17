namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TurmasDeIngresso;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso.ApoioDaPersistenciaDeOfertaCurso;

/// <summary>A gravação das turmas de ingresso: ida e volta, restrições do banco, trava da oferta e exclusão física.</summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class TurmaDeIngressoPersistenceTests
{
    private readonly ConfiguracaoDbFixture _fixture;
    private readonly ApoioDaPersistenciaDeOfertaCurso _apoio;

    public TurmaDeIngressoPersistenceTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
        _apoio = new ApoioDaPersistenciaDeOfertaCurso(fixture);
    }

    private static DeclaracaoDaTurmaDeIngresso Turma(int numero = 1, string nome = "Entrada do 1º semestre", int periodo = 2, int vagas = 15) =>
        new(numero, nome, 2027, periodo, vagas, "2876732");

    private async Task<Guid> GravarOfertaAsync(int? vagasAnuais = 30, string? identificadorDoCurso = "2876500")
    {
        (Guid cursoId, Guid localId) = await _apoio.SemearCursoELocalAsync();
        OfertaCurso oferta = OfertaCurso.Criar(
            cursoId, localId, NovaUnidade(),
            new DeclaracaoDaOfertaDeCurso(
                $"OFERTA_{Guid.CreateVersion7():N}".ToUpperInvariant(), "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO"],
                IdentificadorDoCursoNoSistemaAcademico: identificadorDoCurso, VagasAnuaisAutorizadas: vagasAnuais)).Value!;
        await _apoio.GravarAsync(oferta);

        return oferta.Id;
    }

    private async Task CadastrarAsync(Guid ofertaId, DeclaracaoDaTurmaDeIngresso declaracao)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        OfertaCurso oferta = (await new OfertaCursoRepository(ctx).ObterComTurmasParaAlterarAsync(ofertaId, CancellationToken.None))!;
        oferta.CadastrarTurmaDeIngresso(declaracao).IsSuccess.Should().BeTrue();
        await ctx.SaveChangesAsync();
    }

    [Fact(DisplayName = "A turma faz ida e volta com os seis campos, o identificador do curso da oferta e a auditoria carimbada")]
    public async Task Cadastrar_Persiste_ComIdaEVolta()
    {
        Guid ofertaId = await GravarOfertaAsync();
        await CadastrarAsync(ofertaId, Turma());

        await using UniPlusDbContext leitura = _fixture.CreateDbContext(userId: null);
        TurmaDeIngresso turma = await leitura.TurmasDeIngresso.SingleAsync(t => t.OfertaCursoId == ofertaId);

        (turma.Numero, turma.Nome, turma.AnoDeIngresso, turma.PeriodoDeIngresso, turma.TotalDeVagas, turma.IdentificadorDoCurriculoNoSistemaAcademico)
            .Should().Be((1, "Entrada do 1º semestre", 2027, 2, 15, "2876732"));
        (turma.CreatedBy, turma.CreatedAt == default).Should().Be((AdminA, false));
        (await leitura.OfertasCurso.SingleAsync(o => o.Id == ofertaId)).IdentificadorDoCursoNoSistemaAcademico.Should().Be("2876500");
    }

    [Fact(DisplayName = "A trava devolve a oferta com as turmas já gravadas, e a oferta excluída ou inexistente vem nula")]
    public async Task ObterComTurmas_DevolveTurmasENuloParaOfertaExcluida()
    {
        Guid ofertaId = await GravarOfertaAsync();
        await CadastrarAsync(ofertaId, Turma());
        await CadastrarAsync(ofertaId, Turma(2, "Entrada do 2º semestre", 4));

        await using (UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA))
        {
            OfertaCurso? oferta = await new OfertaCursoRepository(ctx).ObterComTurmasParaAlterarAsync(ofertaId, CancellationToken.None);
            oferta!.TurmasDeIngresso.Should().HaveCount(2);
        }

        await _apoio.RemoverAsync(ofertaId);
        await ConferirOfertaExcluidaSemTurmasAsync(ofertaId);
    }

    private async Task ConferirOfertaExcluidaSemTurmasAsync(Guid ofertaId)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        OfertaCursoRepository repositorio = new(ctx);

        (await repositorio.ObterComTurmasParaAlterarAsync(ofertaId, CancellationToken.None)).Should().BeNull();
        (await repositorio.ObterComTurmasParaAlterarAsync(Guid.CreateVersion7(), CancellationToken.None)).Should().BeNull();
        (await repositorio.ListarTurmasDeIngressoAsync(ofertaId, CancellationToken.None)).Should().BeEmpty("a oferta excluída esconde as turmas");
    }

    [Fact(DisplayName = "A leitura lista as turmas por ano e número e só acha a turma pela oferta a que pertence")]
    public async Task Leitura_OrdenaPorAnoENumero_ENaoCruzaOfertas()
    {
        Guid ofertaId = await GravarOfertaAsync(null);
        Guid outraId = await GravarOfertaAsync(null);
        await CadastrarAsync(ofertaId, Turma(2, "Entrada do 2º semestre", 4));
        await CadastrarAsync(ofertaId, Turma() with { AnoDeIngresso = 2028 });
        await CadastrarAsync(ofertaId, Turma());

        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        OfertaCursoRepository repositorio = new(ctx);
        IReadOnlyList<TurmaDeIngresso> lista = await repositorio.ListarTurmasDeIngressoAsync(ofertaId, CancellationToken.None);

        lista.Select(static t => (t.AnoDeIngresso, t.Numero)).Should().Equal((2027, 1), (2027, 2), (2028, 1));
        (await repositorio.ObterTurmaDeIngressoAsync(ofertaId, lista[0].Id, CancellationToken.None)).Should().NotBeNull();
        (await repositorio.ObterTurmaDeIngressoAsync(outraId, lista[0].Id, CancellationToken.None)).Should().BeNull();
    }

    [Fact(DisplayName = "A exclusão apaga a linha do banco e libera o número e o nome para uma nova turma")]
    public async Task Excluir_ApagaFisicamente_ELiberaNumeroENome()
    {
        Guid ofertaId = await GravarOfertaAsync();
        await CadastrarAsync(ofertaId, Turma());

        await ExcluirATurmaAsync(ofertaId);

        await using (UniPlusDbContext leitura = _fixture.CreateDbContext(userId: null))
        {
            (await leitura.TurmasDeIngresso.CountAsync(t => t.OfertaCursoId == ofertaId)).Should().Be(0);
        }

        await CadastrarAsync(ofertaId, Turma());
    }

    private async Task ExcluirATurmaAsync(Guid ofertaId)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        OfertaCursoRepository repositorio = new(ctx);
        OfertaCurso oferta = (await repositorio.ObterComTurmasParaAlterarAsync(ofertaId, CancellationToken.None))!;
        TurmaDeIngresso turma = oferta.TurmasDeIngresso.Single();
        oferta.ExcluirTurmaDeIngresso(turma.Id).IsSuccess.Should().BeTrue();
        repositorio.RemoverTurmaDeIngresso(turma);
        await ctx.SaveChangesAsync();
    }

    [Fact(DisplayName = "A alteração grava os campos novos e carimba quem alterou, sem criar linha")]
    public async Task Alterar_AtualizaALinha()
    {
        Guid ofertaId = await GravarOfertaAsync();
        await CadastrarAsync(ofertaId, Turma());

        await using (UniPlusDbContext ctx = _fixture.CreateDbContext(AdminB))
        {
            OfertaCurso oferta = (await new OfertaCursoRepository(ctx).ObterComTurmasParaAlterarAsync(ofertaId, CancellationToken.None))!;
            oferta.AlterarTurmaDeIngresso(oferta.TurmasDeIngresso.Single().Id, Turma(vagas: 20) with { IdentificadorDoCurriculoNoSistemaAcademico = "2999999" })
                .IsSuccess.Should().BeTrue();
            await ctx.SaveChangesAsync();
        }

        await using UniPlusDbContext leitura = _fixture.CreateDbContext(userId: null);
        TurmaDeIngresso turma = await leitura.TurmasDeIngresso.SingleAsync(t => t.OfertaCursoId == ofertaId);
        (turma.TotalDeVagas, turma.IdentificadorDoCurriculoNoSistemaAcademico, turma.UpdatedBy).Should().Be((20, "2999999", AdminB));
    }

    [Fact(DisplayName = "O índice único recusa o mesmo número no mesmo ano quando duas gravações passam fora da trava")]
    public async Task Indice_NumeroRepetidoNoAno_RecusaComONomeDaRestricao()
    {
        Guid ofertaId = await GravarOfertaAsync();
        Func<Task> primeira = await PrepararGravacaoSemTravaAsync(ofertaId, Turma());
        Func<Task> segunda = await PrepararGravacaoSemTravaAsync(ofertaId, Turma(nome: "Outro nome", periodo: 4));

        await primeira();
        DbUpdateException falha = (await FluentActions.Awaiting(segunda).Should().ThrowAsync<DbUpdateException>()).Which;

        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(falha).Should().Be(RestricoesDoBanco.TurmaDeIngressoNumeroNoAno);
    }

    [Theory(DisplayName = "O índice único recusa o mesmo nome no mesmo ano e período sem diferenciar maiúsculas e acentos")]
    [InlineData("ENTRADA DO 1º SEMESTRE")]
    [InlineData("entrada do 1º semestre")]
    [InlineData("Èntrada do 1º semèstre")]
    public async Task Indice_NomeRepetidoNoPeriodo_RecusaComONomeDaRestricao(string nome)
    {
        Guid ofertaId = await GravarOfertaAsync();
        Func<Task> primeira = await PrepararGravacaoSemTravaAsync(ofertaId, Turma());
        Func<Task> segunda = await PrepararGravacaoSemTravaAsync(ofertaId, Turma(numero: 2, nome: nome));

        await primeira();
        DbUpdateException falha = (await FluentActions.Awaiting(segunda).Should().ThrowAsync<DbUpdateException>()).Which;

        ConstraintVioladaNaGravacao.NomeDaConstraintViolada(falha).Should().Be(RestricoesDoBanco.TurmaDeIngressoNomeNoPeriodo);
    }

    // Duas gravações montadas sobre a mesma leitura (sem as turmas uma da outra): só o índice as distingue.
    private async Task<Func<Task>> PrepararGravacaoSemTravaAsync(Guid ofertaId, DeclaracaoDaTurmaDeIngresso declaracao)
    {
        UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        OfertaCurso oferta = await ctx.OfertasCurso.Include(o => o.TurmasDeIngresso).SingleAsync(o => o.Id == ofertaId);
        oferta.CadastrarTurmaDeIngresso(declaracao).IsSuccess.Should().BeTrue();

        return async () =>
        {
            await using (ctx)
            {
                await ctx.SaveChangesAsync();
            }
        };
    }

    [Theory(DisplayName = "As restrições de conferência do banco recusam gravação crua fora dos limites")]
    [InlineData("numero", 0, "ck_turmas_de_ingresso_numero")]
    [InlineData("numero", 100, "ck_turmas_de_ingresso_numero")]
    [InlineData("ano_de_ingresso", 1999, "ck_turmas_de_ingresso_ano_de_ingresso")]
    [InlineData("ano_de_ingresso", 2101, "ck_turmas_de_ingresso_ano_de_ingresso")]
    [InlineData("periodo_de_ingresso", 0, "ck_turmas_de_ingresso_periodo_de_ingresso")]
    [InlineData("periodo_de_ingresso", 5, "ck_turmas_de_ingresso_periodo_de_ingresso")]
    [InlineData("total_de_vagas", 0, "ck_turmas_de_ingresso_total_de_vagas")]
    [InlineData("nome", " sem aparar", "ck_turmas_de_ingresso_nome")]
    [InlineData("nome", "", "ck_turmas_de_ingresso_nome")]
    [InlineData("identificador_do_curriculo_no_sistema_academico", "2876732 ", "ck_turmas_de_ingresso_curriculo")]
    [InlineData("identificador_do_curriculo_no_sistema_academico", "", "ck_turmas_de_ingresso_curriculo")]
    public async Task Check_GravacaoCruaForaDoLimite_Recusa(string coluna, object valor, string restricao)
    {
        Guid ofertaId = await GravarOfertaAsync();
        Dictionary<string, object> colunas = ColunasValidasDaTurma();
        colunas[coluna] = valor;

        PostgresException violacao = (await FluentActions.Awaiting(() => InserirCruaAsync(ofertaId, colunas)).Should().ThrowAsync<PostgresException>()).Which;

        violacao.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        violacao.ConstraintName.Should().Be(restricao);
    }

    private static Dictionary<string, object> ColunasValidasDaTurma() => new()
    {
        ["numero"] = 1,
        ["nome"] = "Turma crua",
        ["ano_de_ingresso"] = 2027,
        ["periodo_de_ingresso"] = 2,
        ["total_de_vagas"] = 10,
        ["identificador_do_curriculo_no_sistema_academico"] = "2876732",
    };

    private async Task InserirCruaAsync(Guid ofertaId, Dictionary<string, object> c)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        await ctx.Database.ExecuteSqlRawAsync(
            "INSERT INTO configuracao.turmas_de_ingresso (id, oferta_curso_id, numero, nome, ano_de_ingresso, periodo_de_ingresso, total_de_vagas, "
            + "identificador_do_curriculo_no_sistema_academico, created_at) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, now())",
            [Guid.CreateVersion7(), ofertaId, c["numero"], c["nome"], c["ano_de_ingresso"], c["periodo_de_ingresso"], c["total_de_vagas"], c["identificador_do_curriculo_no_sistema_academico"]]);
    }

    [Fact(DisplayName = "A tabela e todas as colunas da turma, inclusive a gerada, têm descrição no banco")]
    public async Task Banco_TabelaEColunasTemDescricao()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        string? tabela = await ctx.Database
            .SqlQuery<string?>($"SELECT obj_description('configuracao.turmas_de_ingresso'::regclass, 'pg_class') AS \"Value\"")
            .SingleAsync();
        List<string> semDescricao = await ctx.Database
            .SqlQuery<string>($"SELECT attname::text AS \"Value\" FROM pg_attribute WHERE attrelid = 'configuracao.turmas_de_ingresso'::regclass AND attnum > 0 AND NOT attisdropped AND col_description(attrelid, attnum) IS NULL")
            .ToListAsync();

        tabela.Should().NotBeNullOrWhiteSpace();
        semDescricao.Should().BeEmpty();
    }
}
